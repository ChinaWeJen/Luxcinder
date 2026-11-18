#nullable enable
using System;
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
    private const int ExteriorSupersampling = 2;
    // Matches the drawing's shallow left-facing yaw and the baked field metric.
    private static readonly Vector2 PortalView = new(0.88294759f, 0.46947156f); // cos/sin(28 degrees).
    private const int RevealPadding = 32;
    private RenderTarget2D? _revealTarget;
    private readonly Vector4[] _drops = new Vector4[PortalLiquidAperture.LobeCount];
    private int _width, _height;
    private float _reveal, _preparedRevealTick = float.NaN;
    private RenderTarget2D? _exteriorTarget, _planeTarget;
    private RenderTarget2D? _exteriorHighTarget;
    private Asset<Effect>? _effect;
    private Asset<Texture2D>? _volumeNoise, _space, _boundary, _surface, _architecture;
    private float _effectTime;
    private bool _hasPreparedExterior;
    private float _preparedExteriorTick = -1f;

    // Call with no batch active, before clearing/drawing the interior target.
    internal void Prepare(SpriteBatch batch, GraphicsDevice device, int width, int height, float tick, float? effectTime = null)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        _effectTime = effectTime ?? Math.Max(tick, 0f) / 60f;
        _effect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/AncientPortalTear");
        _volumeNoise ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalVolumeNoise");
        _space ??= ModContent.Request<Texture2D>("Luxcinder/Content/Tiles/Building/AncientDeepLightPortal/SpaceRift");
        _boundary ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalBoundaryField");
        _surface ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalSurfaceField");
        _architecture ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalArchitectureAlbedo");
        int fieldWidth = width + ExteriorPaddingX * 2, fieldHeight = height + ExteriorPaddingY * 2;
        if (_boundary.Value.Width != fieldWidth || _boundary.Value.Height != fieldHeight ||
            _surface.Value.Width != fieldWidth || _surface.Value.Height != fieldHeight ||
            _architecture.Value.Width != fieldWidth || _architecture.Value.Height != fieldHeight)
            throw new InvalidOperationException("Portal surface data does not match the aperture; regenerate with Tools/Art/GeneratePortalSurface.py.");
        _width = width;
        _height = height;
        _reveal = tick < 0f ? 1f : PortalTearTimeline.Reveal(tick);
        int revealWidth = (width + RevealPadding * 2) * ExteriorSupersampling;
        int revealHeight = (height + RevealPadding * 2) * ExteriorSupersampling;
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

    internal Effect DebrisEffect(GraphicsDevice device, float tick)
        => ConfigureEffect(device, tick, "PortalDebrisInside");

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
        effect.Parameters["uTick"].SetValue(tick);
        effect.Parameters["uReveal"].SetValue(_reveal);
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

    // The caller owns target/state restoration and must have ended its batch.
    // Only this local surface is supersampled; no full-screen capture is used.
    internal void ComposeExterior(SpriteBatch batch, GraphicsDevice device, float tick)
    {
        _hasPreparedExterior = false;
        if (tick >= 0f && tick < PortalTearTimeline.NeedleStart) return;
        int width = _width + ExteriorPaddingX * 2;
        int height = _height + ExteriorPaddingY * 2;
        if (_exteriorHighTarget == null || _exteriorHighTarget.IsDisposed ||
            !ReferenceEquals(_exteriorHighTarget.GraphicsDevice, device) ||
            _exteriorHighTarget.Width != width * ExteriorSupersampling || _exteriorHighTarget.Height != height * ExteriorSupersampling)
        {
            _exteriorHighTarget?.Dispose();
            _exteriorHighTarget = new RenderTarget2D(device, width * ExteriorSupersampling, height * ExteriorSupersampling,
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
        ComposeLayer(batch, device, tick, _exteriorTarget, ExteriorTechniques, width, height);
        _preparedExteriorTick = tick;
        _hasPreparedExterior = true;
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

    // Plane light and recesses sit behind the entire building, including vines,
    // the crest and detached foreground blocks. Only emerged matter is in front.
    private static readonly string[] PlaneTechniques =
        { "PortalAtmosphere", "PortalBoundary", "PortalRim", "PortalEnergy", "PortalSparks", "PortalRecess" };
    private static readonly string[] ExteriorTechniques = { "PortalArchitecture", "PortalDebrisOutside" };

    internal void DrawPlane(SpriteBatch batch, Rectangle bounds, float tick)
        => DrawLayer(batch, _planeTarget, bounds, tick);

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
        _revealTarget = null;
        _preparedRevealTick = float.NaN;
        _exteriorTarget = null;
        _planeTarget = null;
        _exteriorHighTarget = null;
        _preparedExteriorTick = -1f;
        _hasPreparedExterior = false;
    }
}
