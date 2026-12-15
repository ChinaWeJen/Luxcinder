#nullable enable
using System;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Configs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

// All arrival light, atmosphere and aperture passes share one GPU distance field.
// The exterior is composed before world drawing, inside the caller's captured
// device state, so the tile batch never needs to change effects or targets.
internal sealed class PortalTearRenderer : IDisposable
{
    private const int ExteriorPaddingX = 160;
    private const int ExteriorPaddingY = 96;
    // The exterior passes are the portal's dominant GPU cost. Their output is
    // almost entirely soft glow, so supersampling was paying a quadratic price
    // for very little: it is now reserved for the Cinematic quality preset.
    private const float ExteriorRefreshMaxTickLag = 2f;
    private const int GlowPaddingX = 320;
    private const int GlowPaddingY = 280;
    // Matches the drawing's shallow left-facing yaw and the baked field metric.
    private static readonly Vector2 PortalView = new(0.88294759f, 0.46947156f); // cos/sin(28 degrees).
    private const int RevealPadding = 32;
    private RenderTarget2D? _revealTarget;
    private readonly Vector4[] _drops = new Vector4[PortalLiquidAperture.LobeCount];
    private int _width, _height;
    private float _reveal, _nightFactor, _preparedRevealTick = float.NaN;
    private RenderTarget2D? _exteriorTarget, _planeTarget;
    private RenderTarget2D? _exteriorHighTarget;
    private RenderTarget2D? _glowTarget;
    private Asset<Effect>? _effect;
    private Asset<Texture2D>? _volumeNoise, _space, _boundary, _surface, _architecture;
    private static readonly (Vector4[] Sources, Vector4[] Colors) StoneData = CreateStoneData();
    private float _effectTime;
    private Vector4 _membrane;
    private Vector4 _collapseWave;
    private bool _pointIntro;
    private bool _hasPreparedExterior;
    private float _preparedExteriorTick = -1f;
    private float _exteriorContentTick = -1f;
    private int _exteriorRefreshFrame;

    // Nine full-canvas passes per frame is what dropped the frame rate while the
    // portal opens. The mist/debris field is low frequency, so recomposing it on
    // an interval halves the load with at most one frame of lag. Quality scales
    // that interval the same way the nightmare atmosphere system does.
    private static int RefreshInterval(VfxQuality quality) => quality == VfxQuality.Low ? 3 : 2;

    private static int Supersampling(VfxQuality quality) => quality == VfxQuality.Cinematic ? 2 : 1;

    private static VfxQuality CurrentQuality()
    {
        try { return ModContent.GetInstance<LuxcinderVfxConfig>().Quality; }
        catch { return VfxQuality.High; }
    }

    // Call with no batch active, before clearing/drawing the interior target.
    internal void Prepare(SpriteBatch batch, GraphicsDevice device, int width, int height, float tick,
        float? effectTime = null, float nightFactor = 0f, bool pointIntro = false, Vector4 membrane = default,
        Vector4? collapseWave = null)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        _effectTime = effectTime ?? Math.Max(tick, 0f) / 60f;
        _pointIntro = pointIntro;
        _membrane = membrane;
        _collapseWave = collapseWave ?? new Vector4(0f, 0f, -1f, 0f);
        // These small, cached resources are consumed in this call. AsyncLoad's
        // default texture is not the real field and must never be size-checked.
        _effect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/AncientPortalTear", AssetRequestMode.ImmediateLoad);
        _volumeNoise ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalVolumeNoise", AssetRequestMode.ImmediateLoad);
        _space ??= ModContent.Request<Texture2D>("Luxcinder/Content/Tiles/Building/AncientDeepLightPortal/SpaceRift", AssetRequestMode.ImmediateLoad);
        _boundary ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalBoundaryField", AssetRequestMode.ImmediateLoad);
        _surface ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalSurfaceField", AssetRequestMode.ImmediateLoad);
        _architecture ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalArchitectureAlbedo", AssetRequestMode.ImmediateLoad);
        int fieldWidth = width + ExteriorPaddingX * 2, fieldHeight = height + ExteriorPaddingY * 2;
        if (_boundary.Value.Width != fieldWidth || _boundary.Value.Height != fieldHeight ||
            _surface.Value.Width != fieldWidth || _surface.Value.Height != fieldHeight ||
            _architecture.Value.Width != fieldWidth || _architecture.Value.Height != fieldHeight)
            throw new InvalidOperationException($"Portal surface data does not match the aperture: expected {fieldWidth}x{fieldHeight}; " +
                $"boundary {_boundary.Value.Width}x{_boundary.Value.Height}, surface {_surface.Value.Width}x{_surface.Value.Height}, " +
                $"architecture {_architecture.Value.Width}x{_architecture.Value.Height}. Regenerate with Tools/Art/GeneratePortalSurface.py.");
        _width = width;
        _height = height;
        _reveal = tick < 0f ? 1f : PortalTearTimeline.Reveal(tick);
        _nightFactor = Math.Clamp(nightFactor, 0f, 1f);
        int revealScale = Supersampling(CurrentQuality());
        int revealWidth = (width + RevealPadding * 2) * revealScale;
        int revealHeight = (height + RevealPadding * 2) * revealScale;
        if (_revealTarget == null || _revealTarget.IsDisposed ||
            !ReferenceEquals(_revealTarget.GraphicsDevice, device) ||
            _revealTarget.Width != revealWidth || _revealTarget.Height != revealHeight)
        {
            _revealTarget?.Dispose();
            _revealTarget = new RenderTarget2D(device, revealWidth, revealHeight,
                false, SurfaceFormat.Single, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            _preparedRevealTick = float.NaN;
        }
        float fieldTick = tick < 0f || tick >= PortalTearTimeline.FillEnd
            ? PortalTearTimeline.FillEnd : Math.Max(PortalTearTimeline.PunctureStart, tick);
        if (_preparedRevealTick == fieldTick) return;
        float planeWidth = width / PortalView.X;
        ReadOnlySpan<PortalLiquidLobe> lobes = PortalLiquidAperture.Lobes;
        for (int i = 0; i < lobes.Length; i++)
            _drops[i] = new Vector4(lobes[i].X * planeWidth, lobes[i].Y * height,
                lobes[i].Radius(fieldTick, planeWidth), planeWidth * 0.035f);
        RenderTargetBinding[] targets = device.GetRenderTargets();
        Viewport viewport = device.Viewport;
        bool begun = false;
        try
        {
            Effect effect = ConfigureEffect(device, fieldTick, "PortalRevealField");
            device.Textures[1] = null;
            device.SetRenderTarget(_revealTarget);
            effect.Parameters["MatrixTransform"].SetValue(Matrix.CreateOrthographicOffCenter(
                0, width + RevealPadding * 2, height + RevealPadding * 2, 0, 0, 1));
            effect.Parameters["uPadding"].SetValue(new Vector2(RevealPadding));
            effect.Parameters["uDrops"].SetValue(_drops);
            batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
            begun = true;
            batch.Draw(TextureAssets.MagicPixel.Value,
                new Rectangle(0, 0, width + RevealPadding * 2, height + RevealPadding * 2), Color.White);
            batch.End();
            begun = false;
            _preparedRevealTick = fieldTick;
        }
        finally
        {
            if (begun) batch.End();
            device.SetRenderTargets(targets);
            device.Viewport = viewport;
        }
    }

    internal Effect? DepthEffect(GraphicsDevice device, float tick,
        Vector2 textureCenter, Vector2 textureSize)
    {
        if (tick >= 0f && tick < PortalTearTimeline.PunctureStart) return null;
        Effect effect = ConfigureEffect(device, tick, "PortalDepth");
        effect.Parameters["uTextureCenter"].SetValue(textureCenter);
        effect.Parameters["uTextureSize"].SetValue(textureSize);
        return effect;
    }

    internal void DrawDepth(SpriteBatch batch)
        => batch.Draw(_space!.Value, new Rectangle(0, 0, _width, _height), Color.White);

    internal Effect ClipEffect(GraphicsDevice device, float tick)
        => ConfigureEffect(device, tick, "PortalClip");

    internal Effect CollapseClipEffect(GraphicsDevice device, float tick)
        => ConfigureEffect(device, tick, "PortalCollapseClip");

    internal Effect DebrisEffect(GraphicsDevice device, float tick)
        => ConfigureEffect(device, tick, "PortalDebrisInside");

    internal Effect StonefallEffect(GraphicsDevice device, float tick)
        => ConfigureEffect(device, tick, "PortalStonefall");

    internal Effect CharacterEffect(GraphicsDevice device, float tick, Vector2 position, float glow, float radius)
    {
        Effect effect = ConfigureEffect(device, tick, "PortalCharacterLight");
        effect.Parameters["uCharacter"].SetValue(new Vector4(position, glow, radius));
        return effect;
    }

    internal Effect? RimEffect(GraphicsDevice device, float tick, bool exterior = false)
    {
        float reveal = PortalTearTimeline.Reveal(tick);
        if (reveal <= 0f || reveal >= 1f) return null;
        Effect effect = ConfigureEffect(device, tick, "PortalRim", exterior);
        effect.Parameters["uRimStrength"].SetValue(1f - PortalTearTimeline.Ease((reveal - 0.74f) / 0.26f));
        return effect;
    }

    internal void Clip(SpriteBatch batch) => DrawApertureQuad(batch);
    internal void DrawRim(SpriteBatch batch) => DrawApertureQuad(batch);
    internal void DrawCharacterLight(SpriteBatch batch) => DrawApertureQuad(batch);
    internal void DrawDebris(SpriteBatch batch) => DrawApertureQuad(batch);
    internal void DrawStonefall(SpriteBatch batch) => DrawApertureQuad(batch);
    private void DrawApertureQuad(SpriteBatch batch)
        => batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, _width, _height), Color.White);

    private Effect ConfigureEffect(GraphicsDevice device, float tick, string technique, bool exterior = false)
    {
        Effect effect = _effect!.Value;
        effect.CurrentTechnique = effect.Techniques[technique];
        int canvasWidth = _width + (exterior ? ExteriorPaddingX * 2 : 0);
        int canvasHeight = _height + (exterior ? ExteriorPaddingY * 2 : 0);
        effect.Parameters["MatrixTransform"].SetValue(
            Matrix.CreateOrthographicOffCenter(0, canvasWidth, canvasHeight, 0, 0, 1));
        effect.Parameters["uSize"].SetValue(new Vector2(_width, _height));
        effect.Parameters["uRevealLayout"].SetValue(new Vector4(RevealPadding, RevealPadding,
            _width + RevealPadding * 2, _height + RevealPadding * 2));
        effect.Parameters["uPadding"].SetValue(exterior ? new Vector2(ExteriorPaddingX, ExteriorPaddingY) : Vector2.Zero);
        effect.Parameters["uFieldLayout"].SetValue(new Vector4(ExteriorPaddingX, ExteriorPaddingY,
            _boundary!.Value.Width, _boundary.Value.Height));
        effect.Parameters["uView"].SetValue(PortalView);
        effect.Parameters["uTime"].SetValue(_effectTime);
        effect.Parameters["uRebound"].SetValue(_membrane);
        effect.Parameters["uCollapseWave"].SetValue(_collapseWave);
        effect.Parameters["uTick"].SetValue(tick);
        Vector4 join = new(1f, 1f, 1f, 0f);
        if (_pointIntro && tick >= 0f && tick < PortalActivationTimeline.CrossIntroEndTick)
        {
            join = new Vector4(PortalActivationTimeline.CrossJoinProgress(tick),
                PortalActivationTimeline.CrossGrowthProgress(tick),
                .20f + .80f * PortalActivationTimeline.Ease(tick / 10f), 1f);
        }
        effect.Parameters["uCrossJoin"].SetValue(join);
        effect.Parameters["uCrossSource"].SetValue(new Vector4(
            0f, 0f, 0f, PortalActivationTimeline.CrossSourceWidth));
        effect.Parameters["uReveal"].SetValue(_reveal);
        effect.Parameters["uNightFactor"].SetValue(_nightFactor);
        var beats = PortalTearTimeline.LightBeats(tick);
        effect.Parameters["uLightBeats"].SetValue(new Vector4(beats.Cut, beats.Fusion, beats.Opened, beats.Ejection));
        if (technique == "PortalStonefall")
        {
            effect.Parameters["uStoneSources"].SetValue(StoneData.Sources);
            effect.Parameters["uStoneColors"].SetValue(StoneData.Colors);
        }
        effect.Parameters["uFormation"].SetValue(PortalTearTimeline.Formation(tick));
        effect.Parameters["uSteady"].SetValue(PortalTearTimeline.SteadyStrength(tick));
        effect.Parameters["uEdgeState"].SetValue(tick < 0f ? new Vector2(1f, 0f) : new Vector2(
            PortalTearTimeline.EdgeSoftness(tick), PortalTearTimeline.AxisStrength(tick)));
        effect.Parameters["uStageA"].SetValue(new Vector4(PortalTearTimeline.NeedleStart, PortalTearTimeline.CrossStart,
            PortalTearTimeline.PunctureStart, PortalTearTimeline.TearBurst));
        effect.Parameters["uStageB"].SetValue(new Vector4(PortalTearTimeline.SpreadStart, PortalTearTimeline.FillEnd,
            PortalTearTimeline.Ejection, PortalTearTimeline.CharacterPreview));
        device.Textures[1] = _revealTarget;
        device.Textures[2] = _volumeNoise!.Value;
        device.Textures[4] = _boundary!.Value;
        device.Textures[5] = _surface!.Value;
        device.Textures[6] = _architecture!.Value;
        device.SamplerStates[1] = SamplerState.LinearClamp;
        device.SamplerStates[2] = SamplerState.LinearWrap;
        device.SamplerStates[4] = SamplerState.LinearClamp;
        device.SamplerStates[5] = SamplerState.LinearClamp;
        device.SamplerStates[6] = SamplerState.LinearClamp;
        return effect;
    }

    private static (Vector4[] Sources, Vector4[] Colors) CreateStoneData()
    {
        var data = new Vector4[PortalStoneSources.Count];
        var colors = new Vector4[PortalStoneSources.Count];
        for (int i = 0; i < data.Length; i++)
        {
            PortalStoneSource source = PortalStoneSources.All[i];
            data[i] = new Vector4(source.X, source.Y, source.NormalX, source.NormalY);
            colors[i] = new Vector4(source.Red, source.Green, source.Blue, 1f);
        }
        return (data, colors);
    }

    // The caller owns target/state restoration and must have ended its batch.
    // Only this local surface is supersampled; no full-screen capture is used.
    internal void ComposeExterior(SpriteBatch batch, GraphicsDevice device, float tick)
    {
        if (tick >= 0f && tick < PortalTearTimeline.NeedleStart && !_pointIntro)
        {
            _hasPreparedExterior = false;
            return;
        }

        int width = _width + ExteriorPaddingX * 2;
        int height = _height + ExteriorPaddingY * 2;
        int supersampling = Supersampling(CurrentQuality());
        int refreshInterval = RefreshInterval(CurrentQuality());

        // Reuse the previous composition while the field has barely moved. The
        // reported tick is kept current so the world draw still matches; only the
        // pixels are one frame behind, which the mist/debris field cannot show.
        if (_hasPreparedExterior &&
            _exteriorTarget is { IsDisposed: false } &&
            _planeTarget is { IsDisposed: false } &&
            _glowTarget is { IsDisposed: false } &&
            MathF.Abs(tick - _exteriorContentTick) <= ExteriorRefreshMaxTickLag &&
            ++_exteriorRefreshFrame % refreshInterval != 0)
        {
            _preparedExteriorTick = tick;
            return;
        }
        _exteriorRefreshFrame = 0;
        _hasPreparedExterior = false;

        if (_exteriorHighTarget == null || _exteriorHighTarget.IsDisposed ||
            !ReferenceEquals(_exteriorHighTarget.GraphicsDevice, device) ||
            _exteriorHighTarget.Width != width * supersampling || _exteriorHighTarget.Height != height * supersampling)
        {
            _exteriorHighTarget?.Dispose();
            _exteriorHighTarget = new RenderTarget2D(device, width * supersampling, height * supersampling,
                false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }
        if (_exteriorTarget == null || _exteriorTarget.IsDisposed ||
            !ReferenceEquals(_exteriorTarget.GraphicsDevice, device) || _exteriorTarget.Width != width || _exteriorTarget.Height != height)
        {
            _exteriorTarget?.Dispose();
            _exteriorTarget = new RenderTarget2D(device, width, height,
                false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }
        if (_planeTarget == null || _planeTarget.IsDisposed ||
            !ReferenceEquals(_planeTarget.GraphicsDevice, device) || _planeTarget.Width != width || _planeTarget.Height != height)
        {
            _planeTarget?.Dispose();
            _planeTarget = new RenderTarget2D(device, width, height,
                false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }
        ComposeLayer(batch, device, tick, _planeTarget, PlaneTechniques, width, height);
        ComposeLayer(batch, device, tick, _exteriorTarget,
            tick < 0f ? ExteriorIdleTechniques : ExteriorTechniques, width, height);
        ComposeGlow(batch, device, tick);
        _exteriorContentTick = tick;
        _preparedExteriorTick = tick;
        _hasPreparedExterior = true;
    }

    private void ComposeGlow(SpriteBatch batch, GraphicsDevice device, float tick)
    {
        int width = _width + GlowPaddingX * 2, height = _height + GlowPaddingY * 2;
        // Low-frequency glow needs space, not supersampling. This separate
        // half-size local target keeps the expensive detail targets unchanged.
        if (_glowTarget == null || _glowTarget.IsDisposed ||
            !ReferenceEquals(_glowTarget.GraphicsDevice, device) ||
            _glowTarget.Width != (width + 1) / 2 || _glowTarget.Height != (height + 1) / 2)
        {
            _glowTarget?.Dispose();
            _glowTarget = new RenderTarget2D(device, (width + 1) / 2, (height + 1) / 2,
                false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }
        device.SetRenderTarget(_glowTarget);
        device.Clear(Color.Transparent);
        Effect effect = ConfigureEffect(device, tick, "PortalNightGlow", exterior: true);
        effect.Parameters["MatrixTransform"].SetValue(Matrix.CreateOrthographicOffCenter(0, width, height, 0, 0, 1));
        effect.Parameters["uPadding"].SetValue(new Vector2(GlowPaddingX, GlowPaddingY));
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
        try { batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, width, height), Color.White); }
        finally { batch.End(); }
    }

    private void ComposeLayer(SpriteBatch batch, GraphicsDevice device, float tick,
        RenderTarget2D target, string[] techniques, int width, int height)
    {
        device.SetRenderTarget(_exteriorHighTarget);
        device.Clear(Color.Transparent);
        bool begun = false;
        try
        {
            foreach (string technique in techniques)
            {
                Effect? effect = technique == "PortalRim"
                    ? RimEffect(device, tick, exterior: true)
                    : ConfigureEffect(device, tick, technique, exterior: true);
                if (effect == null) continue;
                batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
                begun = true;
                batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, width, height), Color.White);
                batch.End();
                begun = false;
            }
            // Resolve here with linear filtering: the world's tile batch may
            // use PointClamp and must not decide how the supersamples combine.
            device.SetRenderTarget(target);
            device.Clear(Color.Transparent);
            batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            begun = true;
            batch.Draw(_exteriorHighTarget, new Rectangle(0, 0, width, height), Color.White);
            batch.End();
            begun = false;
        }
        finally
        {
            if (begun) batch.End();
        }
    }

    // The cut, liquid lip and inner membrane stay behind the arch. The atlas
    // supplies the stone sidewalls; falling grit is composed before the character.
    // External plasma, thin escaped mist and airborne sparks can cross its face.
    private static readonly string[] PlaneTechniques =
        { "PortalAtmosphere", "PortalBoundary", "PortalRim", "PortalEnergy" };
    private static readonly string[] ExteriorTechniques =
        { "PortalArchitecture", "PortalAtmosphereOutside", "PortalBoundaryOutside", "PortalSparks", "PortalDebrisOutside" };
    // Sparks are driven by the arrival beats only: with tick < 0 Activity() and
    // both flash impulses evaluate to zero, so the pass shades the whole canvas
    // just to return 0. Skipping it is free.
    private static readonly string[] ExteriorIdleTechniques =
        { "PortalArchitecture", "PortalAtmosphereOutside", "PortalBoundaryOutside", "PortalDebrisOutside" };

    internal void DrawPlane(SpriteBatch batch, Rectangle bounds, float tick)
    {
        if (_hasPreparedExterior && _preparedExteriorTick == tick && _glowTarget is { IsDisposed: false })
            batch.Draw(_glowTarget, new Rectangle(bounds.X - GlowPaddingX, bounds.Y - GlowPaddingY,
                bounds.Width + GlowPaddingX * 2, bounds.Height + GlowPaddingY * 2), Color.White);
        DrawLayer(batch, _planeTarget, bounds, tick);
    }

    internal void DrawExterior(SpriteBatch batch, Rectangle bounds, float tick)
        => DrawLayer(batch, _exteriorTarget, bounds, tick);

    private void DrawLayer(SpriteBatch batch, RenderTarget2D? target, Rectangle bounds, float tick)
    {
        if (!_hasPreparedExterior || _preparedExteriorTick != tick || target == null || target.IsDisposed) return;
        batch.Draw(target, new Rectangle(bounds.X - ExteriorPaddingX, bounds.Y - ExteriorPaddingY,
            bounds.Width + ExteriorPaddingX * 2, bounds.Height + ExteriorPaddingY * 2), Color.White);
    }

    public void Dispose()
    {
        _revealTarget?.Dispose();
        _exteriorTarget?.Dispose();
        _planeTarget?.Dispose();
        _exteriorHighTarget?.Dispose();
        _glowTarget?.Dispose();
        _revealTarget = null;
        _preparedRevealTick = float.NaN;
        _exteriorTarget = null;
        _planeTarget = null;
        _exteriorHighTarget = null;
        _glowTarget = null;
        _preparedExteriorTick = -1f;
        _exteriorContentTick = -1f;
        _exteriorRefreshFrame = 0;
        _hasPreparedExterior = false;
    }
}
