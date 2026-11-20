using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

public sealed class RuinsAtmosphereSystem : ModSystem
{
    private const string FilterKey = "Luxcinder:RuinsAtmosphere";
    private static bool _registered;
    private static float _strength;
    private static Rectangle _focus;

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
        Rectangle focus = _focus;
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            if (!RuinsRestorationWorldSystem.TryGetSite(id, out RuinsSiteState site)) continue;
            float corruption = RuinsCorruptionEffect.CorruptionAmount(site);
            if (corruption <= 0) continue;
            Rectangle bounds = RuinsBuildingShared.GetWorldBounds(site.TopLeft, RuinsBuildingShared.GetInfo(id));
            Vector2 closest = Vector2.Clamp(Main.LocalPlayer.Center, new Vector2(bounds.Left, bounds.Top), new Vector2(bounds.Right, bounds.Bottom));
            float distance = Vector2.Distance(Main.LocalPlayer.Center, closest);
            float influence = MathHelper.SmoothStep(0, 1, MathHelper.Clamp((800 - distance) / 620, 0, 1)) * corruption;
            Rectangle encounterFocus = bounds;
            influence *= RuinsEncounterStateSystem.Atmosphere(id, site.TopLeft, ref encounterFocus);
            if (influence > target) { target = influence; focus = encounterFocus; }
        }
        // Keep the last focus while fading away, rather than snapping to the screen center.
        if (target > 0) _focus = focus;
        _strength = MathHelper.Lerp(_strength, target, target > _strength ? 0.018f : 0.045f);
        if (_strength < 0.002f && target == 0) { Reset(); return; }
        if (!Filters.Scene[FilterKey].IsActive()) Filters.Scene.Activate(FilterKey, _focus.Center.ToVector2());
        Filters.Scene[FilterKey].GetShader().UseIntensity(_strength);
    }

    public override void OnWorldUnload() => Reset();
    public override void OnModUnload() { Reset(); _registered = false; }

    private static void Reset()
    {
        _strength = 0;
        _focus = Rectangle.Empty;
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
            Vector2 topLeft = Vector2.Transform(RuinsCoordinates.WorldToScreen(new Vector2(_focus.Left, _focus.Top), Main.screenPosition), transform);
            Vector2 bottomRight = Vector2.Transform(RuinsCoordinates.WorldToScreen(new Vector2(_focus.Right, _focus.Bottom), Main.screenPosition), transform);
            Shader.Parameters["uFocus"].SetValue(new Vector4(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y));
            Shader.Parameters["uViewSize"].SetValue(new Vector2(Main.screenWidth, Main.screenHeight));
            base.Apply();
        }
    }
}
