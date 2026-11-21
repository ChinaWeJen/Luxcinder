using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.Graphics;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

public sealed class RuinsAtmosphereSystem : ModSystem
{
    private const string FilterKey = "Luxcinder:RuinsAtmosphere";
    private const float BuildingZoomFraction = 0.18f;
    private const float BuildingCameraBias = 0.16f;
    private static bool _registered;
    private static float _strength;
    private static float _zoomStrength;
    private static Vector2 _buildingCenter;

    public override void PostSetupContent()
    {
        if (Main.dedServ) return;
        Filters.Scene[FilterKey] = new Filter(new AtmosphereData(), EffectPriority.High);
        _registered = true;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || !_registered) return;
        if (Main.gameMenu || Main.LocalPlayer.dead || !Main.LocalPlayer.active)
        { Reset(); return; }
        float target = 0;
        float zoomTarget = 0;
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            if (!RuinsRestorationWorldSystem.TryGetSite(id, out RuinsSiteState site)) continue;
            float corruption = RuinsCorruptionEffect.CorruptionAmount(site);
            if (corruption <= 0) continue;
            Rectangle bounds = RuinsBuildingShared.GetWorldBounds(site.TopLeft, RuinsBuildingShared.GetInfo(id));
            Vector2 closest = Vector2.Clamp(Main.LocalPlayer.Center, new Vector2(bounds.Left, bounds.Top), new Vector2(bounds.Right, bounds.Bottom));
            float distance = Vector2.Distance(Main.LocalPlayer.Center, closest);
            float influence = MathHelper.SmoothStep(0, 1, MathHelper.Clamp((800 - distance) / 620, 0, 1)) * corruption;
            if (influence > zoomTarget)
            {
                zoomTarget = influence;
                _buildingCenter = bounds.Center.ToVector2();
            }
            influence *= RuinsEncounterStateSystem.Atmosphere(id, site.TopLeft);
            target = Math.Max(target, influence);
        }
        _strength = MathHelper.Lerp(_strength, target, target > _strength ? 0.018f : 0.045f);
        _zoomStrength = MathHelper.Lerp(_zoomStrength, zoomTarget, 0.04f);
        if (_strength < 0.002f && target == 0)
        {
            if (Filters.Scene[FilterKey].IsActive()) Filters.Scene.Deactivate(FilterKey);
            return;
        }
        if (!Filters.Scene[FilterKey].IsActive()) Filters.Scene.Activate(FilterKey, Main.LocalPlayer.Center);
        Filters.Scene[FilterKey].GetShader().UseIntensity(_strength);
    }

    public override void OnWorldUnload() => Reset();
    public override void OnModUnload() { Reset(); _registered = false; }

    private static bool CanBiasCamera() => !Main.gameMenu && Main.LocalPlayer.active && !Main.LocalPlayer.dead
        && !NPC.AnyNPCs(ModContent.NPCType<global::Luxcinder.Content.NPCs.Bosses.AquariusMirus.AquariusMirus>());

    public override void ModifyTransformMatrix(ref SpriteViewMatrix transform)
    {
        if (CanBiasCamera()) transform.Zoom *= 1 + _zoomStrength * BuildingZoomFraction;
    }

    public override void ModifyScreenPosition()
    {
        if (!CanBiasCamera()) return;
        // Vanilla sky brightness and sun visibility depend on screenPosition.Y.
        // Bias horizontally without pulling the camera across surface/space thresholds.
        Vector2 desired = new(_buildingCenter.X - Main.screenWidth * 0.5f, Main.screenPosition.Y);
        Main.screenPosition = Vector2.Lerp(Main.screenPosition, desired, _zoomStrength * BuildingCameraBias);
    }

    private static void Reset()
    {
        _strength = 0;
        _zoomStrength = 0;
        _buildingCenter = Vector2.Zero;
        if (_registered && Filters.Scene[FilterKey].IsActive())
        {
            Filters.Scene[FilterKey].GetShader().UseIntensity(0);
            Filters.Scene.Deactivate(FilterKey);
        }
    }

    private sealed class AtmosphereData : ScreenShaderData
    {
        internal AtmosphereData() : base(ModContent.Request<Effect>("Luxcinder/Assets/Shaders/RuinsAtmosphere"), "AtmospherePass") { }
        public override void Apply()
        {
            Matrix transform = Main.GameViewMatrix.TransformationMatrix;
            Vector2 player = Vector2.Transform(RuinsCoordinates.WorldToScreen(Main.LocalPlayer.Center, Main.screenPosition), transform);
            Shader.Parameters["uPlayerCenter"].SetValue(player);
            Shader.Parameters["uViewSize"].SetValue(new Vector2(Main.screenWidth, Main.screenHeight));
            base.Apply();
        }
    }
}
