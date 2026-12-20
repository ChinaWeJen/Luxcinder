using Luxcinder.Assets.Register;
using Luxcinder.Content.Vehicles.Boats;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusBoatWaterDrawing : ModSystem
{
    private const int SampleCount = 128;
    private readonly Color[] _samples = new Color[SampleCount];
    private Texture2D _profile;
    private Player _mountedRider;
    private bool _mountedSurfaceReady;
    private TextureBindings? _mountedBindings;

    public override void Load()
    {
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers += RenderMountedHull;
        On_PlayerDrawHelper.SetShaderForData += ApplyMountedMaterial;
    }

    public override void Unload()
    {
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers -= RenderMountedHull;
        On_PlayerDrawHelper.SetShaderForData -= ApplyMountedMaterial;
        Main.QueueMainThreadAction(() =>
        {
            _profile?.Dispose();
            _profile = null;
        });
    }

    private void RenderMountedHull(On_PlayerDrawLayers.orig_DrawPlayer_RenderAllLayers orig, ref PlayerDrawSet info)
    {
        if (Main.gameMenu || info.shadow != 0f || !info.drawPlayer.GetModPlayer<BoatDriver>().Mounted)
        {
            orig(ref info);
            return;
        }

        _mountedRider = info.drawPlayer;
        _mountedSurfaceReady = false;
        try { orig(ref info); }
        finally
        {
            RestoreMountedBindings();
            _mountedRider = null;
        }
    }

    private void ApplyMountedMaterial(On_PlayerDrawHelper.orig_SetShaderForData orig, Player player, int cHead, ref DrawData draw)
    {
        RestoreMountedBindings();
        orig(player, cHead, ref draw);
        if (_mountedRider != player || LuxShader.OlympusFloatingBuildingMist is not Effect effect ||
            !BoatMount.Instance.IsHullLayer(draw.texture))
            return;

        GraphicsDevice device = Main.graphics.GraphicsDevice;
        if (draw.texture == BoatMount.Instance.HullTexture)
        {
            _mountedSurfaceReady = PrepareSurface(effect, device, Main.GameViewMatrix.TransformationMatrix,
                draw.position, draw.rotation, draw.scale.X, player.GetModPlayer<OlympusVoyagePlayer>().MainlandWaterline);
        }
        if (!_mountedSurfaceReady) return;

        // Terraria has already transformed the mount vertices and assigns their primary texture at submission.
        _mountedBindings = new TextureBindings(device);
        device.SamplerStates[0] = SamplerState.PointClamp;
        SetHullMaterial(effect, draw.texture, draw.rotation, draw.scale.X, (draw.effect & SpriteEffects.FlipHorizontally) != 0);
        effect.CurrentTechnique.Passes[0].Apply();
    }

    private void RestoreMountedBindings()
    {
        if (_mountedBindings is not TextureBindings bindings) return;
        bindings.Restore();
        _mountedBindings = null;
    }

    internal void DrawWorldHull(SpriteBatch batch, Vector2 deck, Color tint, float roll, int direction, float lantern,
        float? waterline = null, float scale = 1.0f)
    {
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 position = (deck - Main.screenPosition).Floor();
        Effect effect = LuxShader.OlympusFloatingBuildingMist;
        GraphicsDevice device = Main.graphics.GraphicsDevice;
        TextureBindings bindings = new(device);
        try
        {
            BoatMount boat = BoatMount.Instance;
            bool wet = effect != null && PrepareSurface(effect, device, view, position, roll, scale, waterline);
            if (wet)
                SetHullMaterial(effect, boat.HullTexture, roll, scale, direction < 0);

            batch.Begin(wet ? SpriteSortMode.Immediate : SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone, wet ? effect : null, view);
            try
            {
                boat.DrawHull(batch, position, tint, roll, direction, wet ? 0f : lantern, scale);
                if (wet && lantern > 0f)
                {
                    effect.Parameters["uFilteredBuilding"].SetValue(boat.LanternTexture);
                    boat.DrawLanternGlow(batch, position, roll, direction, lantern * (tint.A / 255f), scale);
                }
            }
            finally { batch.End(); }
        }
        finally { bindings.Restore(); }
    }

    private static void SetHullMaterial(Effect effect, Texture2D texture, float roll, float scale, bool flipped)
    {
        effect.Parameters["uBuildingTransform"].SetValue(Matrix.Identity);
        effect.Parameters["uBuildingAppearance"].SetValue(new Vector2(0f, 1f));
        OlympusWaterMaterial.SetUnderwater(effect, texture, scale * new Vector2(MathF.Cos(roll), MathF.Sin(roll)), flipped);
    }

    private bool PrepareSurface(Effect effect, GraphicsDevice device, Matrix view, Vector2 deck, float roll,
        float scale, float? waterline)
    {
        Vector2 camera = Main.screenPosition;
        bool crossing = OlympusDarkSea.At(deck.X + camera.X);
        const float nativeTolerance = OlympusMainlandSea.SurfaceTolerance;
        float reference = waterline ?? (OlympusIsland.At(deck.X + camera.X) ? OlympusIsland.SeaLevel * 16f :
            deck.Y + camera.Y + BoatMount.DeckHeightAboveWater);
        float baseY = crossing ? OlympusDarkSeaWaterDepth.SurfaceWorldY : reference + nativeTolerance;
        float range = crossing ? OlympusStormSea.MaxLift : 2f * nativeTolerance;
        float sine = Math.Abs(MathF.Sin(roll));
        float cosine = Math.Abs(MathF.Cos(roll));
        float halfWidth = scale * (BoatMount.HullHalfWidth * cosine + BoatMount.KeelBelowDeck * sine) + 2f;
        float lowest = deck.Y + camera.Y + scale * (BoatMount.HullHalfWidth * sine + BoatMount.KeelBelowDeck * cosine);
        if (lowest <= baseY - range) return false;

        float step = 2f * halfWidth / SampleCount;
        float left = deck.X - halfWidth;
        Vector3 phases = OlympusStormSea.Phases;
        bool touchesWater = false;
        for (int i = 0; i < SampleCount; i++)
        {
            float x = camera.X + left + (i + .5f) * step;
            float? surface = crossing ? CrossingSurfaceAt(x, baseY, phases) : OlympusMainlandSea.WakeSurfaceAt(x, reference);
            float lift = surface is float y ? Math.Clamp((baseY - y) / range, 0f, 1f) : 0f;
            _samples[i] = new Color(lift, 128f / 255f, surface.HasValue ? 0f : 1f);
            touchesWater |= surface is float line && lowest > line;
        }
        if (!touchesWater) return false;

        for (int i = 1; i < SampleCount - 1; i++)
        {
            if (_samples[i - 1].B != 0 || _samples[i + 1].B != 0) continue;
            float slope = (_samples[i + 1].R - _samples[i - 1].R) * (range / (255f * 2f * step));
            _samples[i].G = (byte)Math.Clamp(128 + (int)(slope * 127f), 0, 255);
        }
        if (_profile == null || _profile.IsDisposed)
            _profile = new Texture2D(device, SampleCount, 1, false, SurfaceFormat.Color);
        // An earlier hull can still have the profile bound for sampling.
        if (device.Textures[1] == _profile)
            device.Textures[1] = null;
        _profile.SetData(_samples);
        OlympusWaterMaterial.SetSurface(effect, device, view, _profile,
            new Vector4(baseY - camera.Y, left, 1f / (step * SampleCount), range),
            new Vector3(camera.X, phases.Y, phases.Z), OlympusDarkSea.NightAmount());
        return true;
    }

    private static float? CrossingSurfaceAt(float x, float baseY, Vector3 phases) =>
        OlympusDarkSeaWaterDepth.OpenWater(x, baseY, ignoreFloatingBuildings: true)
            ? baseY - OlympusStormSea.RenderedLiftAt(x, phases) : null;

    private readonly struct TextureBindings(GraphicsDevice device)
    {
        private readonly Texture _base = device.Textures[0];
        private readonly Texture _profile = device.Textures[1];
        private readonly Texture _flow = device.Textures[2];
        private readonly Texture _filtered = device.Textures[3];
        private readonly SamplerState _baseSampler = device.SamplerStates[0];
        private readonly SamplerState _profileSampler = device.SamplerStates[1];
        private readonly SamplerState _flowSampler = device.SamplerStates[2];
        private readonly SamplerState _filteredSampler = device.SamplerStates[3];

        internal void Restore()
        {
            device.Textures[0] = _base;
            device.Textures[1] = _profile;
            device.Textures[2] = _flow;
            device.Textures[3] = _filtered;
            device.SamplerStates[0] = _baseSampler;
            device.SamplerStates[1] = _profileSampler;
            device.SamplerStates[2] = _flowSampler;
            device.SamplerStates[3] = _filteredSampler;
        }
    }
}
