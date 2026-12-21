using Luxcinder.Content.World.WholeBuildings;
using ReLogic.Content;
using SubworldLibrary;

namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusVoyage
{
    private const string PassageBuoyTexture = "Luxcinder/Assets/Textures/OlympusDarkSea/PassageBuoy";
    private readonly PassageBuoy _westBuoy = new();
    private readonly PassageBuoy _eastBuoy = new();
    private Asset<Texture2D> _buoyTexture;
    private Asset<Texture2D> _buoyLens;
    private Asset<Texture2D> _buoyGlow;

    // 航路信标属于系泊漂浮物体。锚点来自航道，姿态由漂浮体系统更新。
    internal void UpdatePassageBuoys()
    {
        Player player = Main.LocalPlayer;
        if (Main.gameMenu || !player.active)
        {
            ClearPassageBuoys();
            return;
        }

        if (OlympusDarkSea.VoyageActive)
            UpdateSeaBuoy(_westBuoy, SeaWestGateX, OlympusDarkSea.WaterY, player);
        else if (SubworldSystem.Current is OlympusMountainIsland)
            UpdateSeaBuoy(_westBuoy, MountainWestGateX, OlympusIsland.SeaLevel, player);
        else
            UpdateMainlandBuoy(player);

        if (OlympusVoyageSea.Active)
            UpdateSeaBuoy(_eastBuoy, OlympusVoyageSea.EastGateTileX * 16f, OlympusDarkSea.WaterY, player);
        else if (OlympusIsland.Connected)
            UpdateSeaBuoy(_eastBuoy, OlympusIsland.HarborApproachX, OlympusIsland.SeaLevel, player);
        else
            _eastBuoy.Clear();

        float night = OlympusDarkSea.NightAmount();
        _westBuoy.AddLight(night);
        _eastBuoy.AddLight(night);
    }

    private void UpdateMainlandBuoy(Player player)
    {
        float x = OlympusMainlandSea.GateX;
        if (!OlympusMainlandSea.NearGate(player) || !WithinBuoyRange(player, x) ||
            (Main.netMode == NetmodeID.SinglePlayer ? IsLegacyRoute() : PassagePrepared && !_preparedContinuous) ||
            !OlympusMainlandSea.TryGetGateSurface(player, out float waterline))
        {
            _westBuoy.Clear();
            return;
        }

        _westBuoy.Update(new Vector2(x, waterline), Main.netMode == NetmodeID.MultiplayerClient && !PassagePrepared);
    }

    private static void UpdateSeaBuoy(PassageBuoy buoy, float x, int waterTileY, Player player)
    {
        float waterline = waterTileY * 16f;
        if (WithinBuoyRange(player, x) && OlympusDarkSeaWaterDepth.OpenWater(x, waterline + 16f, waterTileY: waterTileY))
            buoy.Update(new Vector2(x, OlympusDarkSea.At(x) ? OlympusDarkSeaWaterDepth.SurfaceWorldY : waterline), false);
        else
            buoy.Clear();
    }

    private static bool WithinBuoyRange(Player player, float x) => Math.Abs(player.Center.X - x) <= Main.screenWidth + 128f;

    private void ClearPassageBuoys()
    {
        _westBuoy.Clear();
        _eastBuoy.Clear();
    }

    private void DrawPassageBuoys(SpriteBatch batch)
    {
        if (!_westBuoy.Active && !_eastBuoy.Active) return;

        _buoyTexture ??= Request<Texture2D>(PassageBuoyTexture, AssetRequestMode.ImmediateLoad);
        _buoyLens ??= Request<Texture2D>(PassageBuoyTexture + "_Lens", AssetRequestMode.ImmediateLoad);
        _buoyGlow ??= Request<Texture2D>(PassageBuoyTexture + "_Glow", AssetRequestMode.ImmediateLoad);
        float night = OlympusDarkSea.NightAmount();
        Color tint = Color.Lerp(Color.White, new Color(150, 166, 185), night);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            _westBuoy.Draw(batch, _buoyTexture.Value, _buoyLens.Value, tint, night);
            _eastBuoy.Draw(batch, _buoyTexture.Value, _buoyLens.Value, tint, night);
        }
        finally { batch.End(); }

        if (!_westBuoy.IsLit && !_eastBuoy.IsLit) return;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            _westBuoy.DrawGlow(batch, _buoyGlow.Value);
            _eastBuoy.DrawGlow(batch, _buoyGlow.Value);
        }
        finally { batch.End(); }
    }

    private sealed class PassageBuoy
    {
        private const float HullSpan = 32f;
        private const float LightRadius = 142f;
        private static readonly Vector2 SpriteWaterline = new(18f, 42f);
        private static readonly Vector2 LensOffset = new Vector2(17f, 18f) - SpriteWaterline;
        private static readonly Color Ready = new(161, 235, 205);
        private static readonly Color Waiting = new(232, 167, 90);
        private readonly FloatingBodyWaveMotion _motion = new(1.48f, .70f, 1.30f, .72f);
        private BuildingPose _pose;
        private Color _lamp;
        private float _intensity;
        private float _stability = 1f;
        private bool _waiting;
        internal bool Active { get; private set; }
        internal bool IsLit => Active && _intensity > 0f;
        private Vector2 LampWorld => _pose.ToWorld(_pose.Pivot + LensOffset);

        internal void Update(Vector2 anchor, bool waiting)
        {
            Vector3 target = FloatingBodyWaveMotion.WaveTarget(anchor.X, HullSpan, OlympusStormSea.Phases, LiftAt);
            // Moorings follow the wave surface through a bounded excursion, including during sea incidents.
            target.X = Math.Clamp(target.X * .5f, -2f, 2f);
            target.Y = Math.Clamp(target.Y, -6f, 5f);
            target.Z = Math.Clamp(target.Z * 2f, -.14f, .14f);
            if (!Active || _pose.Pivot.X != anchor.X)
                _motion.Reset(new BuildingPose(anchor, new Vector2(target.X, target.Y), target.Z));

            _pose = _motion.Advance(anchor, target);
            _waiting = waiting;
            _lamp = waiting ? Waiting : Ready;
            Active = true;
        }

        internal void Clear() => Active = false;

        internal void AddLight(float night)
        {
            if (!Active) return;

            (_intensity, _stability) = OlympusSeaSurfaceLighting.BrightnessAt(_pose.Pivot.X, night,
                minimum: _waiting ? .43f : 0f, phaseOffset: 2.4f);
            Vector3 tint = _waiting ? Vector3.One : new Vector3(.48f, 1.43f, 3.60f);
            OlympusSeaSurfaceLighting.Add(LampWorld, _intensity * .85f, LightRadius, tint, _pose.Pivot.Y);
        }

        private static float LiftAt(float x, Vector3 phases) =>
            (OlympusDarkSea.At(x) ? OlympusStormSea.RenderedLiftAt(x, phases) : 0f) + MathF.Sin(x * .028f + phases.Z);

        internal void Draw(SpriteBatch batch, Texture2D hull, Texture2D lens, Color tint, float night)
        {
            if (!Active) return;
            Vector2 position = _pose.Pivot + _pose.Offset - Main.screenPosition;
            batch.Draw(hull, position, null, tint, _pose.Angle, SpriteWaterline, 1.0f, SpriteEffects.None, 0f);
            Color glass = Color.Lerp(new Color(35, 43, 46), Color.Lerp(_lamp, Color.White, night * .2f), _stability);
            batch.Draw(lens, position, null, glass,
                _pose.Angle, SpriteWaterline, 1.0f, SpriteEffects.None, 0f);
        }

        internal void DrawGlow(SpriteBatch batch, Texture2D glow)
        {
            if (!IsLit) return;

            Vector2 center = new(glow.Width * .5f, glow.Height * .5f);
            batch.Draw(glow, LampWorld - Main.screenPosition, glow.Bounds,
                OlympusSeaSurfaceLighting.GlowColor(_intensity, _lamp), _pose.Angle, center, 1.0f, SpriteEffects.None, 0f);
        }
    }
}
