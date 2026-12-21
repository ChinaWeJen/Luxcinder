using Microsoft.Xna.Framework;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using Terraria;
using Terraria.DataStructures;
using Terraria.Graphics.Light;
using Terraria.IO;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaLighting : ModSystem
{
    private static readonly Color OvercastTint = new(152, 172, 193);
    private static readonly Color LightningTint = new(221, 234, 255);
    private static readonly Color MoonlessLight = new(50, 63, 84);
    private static readonly Color FullMoonLight = new(75, 92, 120);
    private LightMode? _preferredMode;
    private Hook _modeSetter;

    internal static Color NightTint(float night) =>
        Color.Lerp(Color.White, Color.Lerp(new Color(172, 190, 219), new Color(203, 218, 239),
            OlympusRangeSky.Moonlight), night);

    internal static Color AmbientTintAt(float worldX)
    {
        float coast = OlympusDarkSea.WaterBlend(worldX);
        if (coast <= 0f) return Color.White;

        float night = OlympusDarkSea.NightAmount();
        Player observer = Main.LocalPlayer;
        var rain = observer.GetModPlayer<OlympusDarkSeaWeather>().GetRainEvent();
        float storm = OlympusDarkSeaWeather.StormAt(worldX);
        float downpour = OlympusDarkSeaWeather.DownpourAt(worldX, rain.Gust);
        float spoutCover = OlympusDarkSeaWeather.SpoutCoverAt(worldX);
        float cloud = Math.Max(storm * MathHelper.Lerp(.72f, 1f, downpour), spoutCover);
        Color tint = NightTint(night).MultiplyRGB(Color.Lerp(Color.White, OvercastTint, cloud));
        float flash = OlympusDarkSeaWeather.LightningFlash(rain.Flash * storm, spoutCover);
        tint = Color.Lerp(tint, LightningTint, Math.Clamp(flash * .58f, 0f, 1f));
        return Color.Lerp(Color.White, tint, coast);
    }

    internal static void TintPlayer(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        if (Main.gameMenu || drawInfo.headOnlyRender || player.isDisplayDollOrInanimate ||
            (uint)player.whoAmI >= Main.maxPlayers || player != Main.player[player.whoAmI])
            return;

        Color tint = AmbientTintAt(player.Center.X);
        if (tint == Color.White) return;

        drawInfo.colorHair = drawInfo.colorHair.MultiplyRGBA(tint);
        drawInfo.colorEyeWhites = drawInfo.colorEyeWhites.MultiplyRGBA(tint);
        drawInfo.colorEyes = drawInfo.colorEyes.MultiplyRGBA(tint);
        drawInfo.colorHead = drawInfo.colorHead.MultiplyRGBA(tint);
        drawInfo.colorBodySkin = drawInfo.colorBodySkin.MultiplyRGBA(tint);
        drawInfo.colorLegs = drawInfo.colorLegs.MultiplyRGBA(tint);
        drawInfo.colorShirt = drawInfo.colorShirt.MultiplyRGBA(tint);
        drawInfo.colorUnderShirt = drawInfo.colorUnderShirt.MultiplyRGBA(tint);
        drawInfo.colorPants = drawInfo.colorPants.MultiplyRGBA(tint);
        drawInfo.colorShoes = drawInfo.colorShoes.MultiplyRGBA(tint);
        drawInfo.colorArmorHead = drawInfo.colorArmorHead.MultiplyRGBA(tint);
        drawInfo.colorArmorBody = drawInfo.colorArmorBody.MultiplyRGBA(tint);
        drawInfo.colorArmorLegs = drawInfo.colorArmorLegs.MultiplyRGBA(tint);
        drawInfo.colorMount = drawInfo.colorMount.MultiplyRGBA(tint);
        drawInfo.floatingTubeColor = drawInfo.floatingTubeColor.MultiplyRGBA(tint);
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (Main.gameMenu || !Main.LocalPlayer.active) return;

        float exposure = OlympusDarkSea.WaterBlend(Main.LocalPlayer.Center.X) * OlympusDarkSea.NightAmount();
        if (exposure <= 0f) return;

        // Add a little moonlit sky fill to exposed tiles before local lights spread.
        Color fill = Color.Lerp(MoonlessLight, FullMoonLight, OlympusRangeSky.Moonlight);
        var floor = new Color(Math.Max(tileColor.R, fill.R), Math.Max(tileColor.G, fill.G),
            Math.Max(tileColor.B, fill.B), tileColor.A);
        tileColor = Color.Lerp(tileColor, floor, exposure);
    }

    public override void Load()
    {
        var setter = typeof(Lighting).GetProperty(nameof(Lighting.Mode))!.SetMethod!;
        _modeSetter = new Hook(setter, SetPreferredMode);
        On_Main.Update += UpdateLighting;
        On_Lighting.NextLightMode += CyclePreferredMode;
        IL_IngameOptions.Draw += ShowPreferredMode;
        Main.Configuration.OnSave += SavePreferredMode;
    }

    public override void Unload()
    {
        On_Main.Update -= UpdateLighting;
        On_Lighting.NextLightMode -= CyclePreferredMode;
        IL_IngameOptions.Draw -= ShowPreferredMode;
        Main.Configuration.OnSave -= SavePreferredMode;
        _modeSetter?.Dispose();
        RestoreLighting();
    }

    private void UpdateLighting(On_Main.orig_Update orig, Main main, GameTime time)
    {
        RefreshLighting();
        orig(main, time);
        RefreshLighting();
    }

    private void RefreshLighting()
    {
        if (Main.gameMenu)
        {
            if (ModContent.GetInstance<OlympusVoyage>()?.CoversLoadingMenu != true)
                RestoreLighting();
            return;
        }

        Player player = Main.LocalPlayer;
        bool layeredWater = player.active && OlympusLayeredSea.Enabled &&
            (OlympusDarkSea.Local || OlympusMountainIsland.OffshoreBackdrop(player.Center.X) > 0f ||
                OlympusMainlandSea.IsEastOcean((int)(player.Center.X / 16f)));
        bool legacy = OlympusDarkSea.LegacyActive;
        if (!legacy && !layeredWater)
        {
            RestoreLighting();
            return;
        }

        if (_preferredMode.HasValue || !legacy && Lighting.NotRetro)
            return;

        LightMode preferred = Lighting.Mode;
        ApplyLighting(LightMode.Color);
        _preferredMode = preferred;
    }

    private void RestoreLighting()
    {
        if (_preferredMode is not LightMode preferred)
            return;

        _preferredMode = null;
        ApplyLighting(preferred);
    }

    private static void ApplyLighting(LightMode mode)
    {
        if (Lighting.Mode == mode)
            return;

        Lighting.Mode = mode;
        Lighting.Clear();
    }

    private void SetPreferredMode(Action<LightMode> orig, LightMode mode)
    {
        if (_preferredMode.HasValue)
            _preferredMode = mode;
        else
            orig(mode);
    }

    private void CyclePreferredMode(On_Lighting.orig_NextLightMode orig)
    {
        if (_preferredMode is LightMode preferred)
            _preferredMode = preferred == LightMode.Color ? LightMode.White : preferred + 1;
        else
            orig();
    }

    private void SavePreferredMode(Preferences preferences)
    {
        if (_preferredMode is LightMode preferred)
            preferences.Put("LightingMode", preferred);
    }

    private void ShowPreferredMode(ILContext il)
    {
        var cursor = new ILCursor(il);
        if (cursor.TryGotoNext(MoveType.After, i => i.MatchLdstr("UI.LightMode_"),
                i => i.MatchCall<Lighting>("get_Mode")))
            cursor.EmitDelegate<Func<LightMode, LightMode>>(mode => _preferredMode ?? mode);
        else
            Mod.Logger.Warn("Could not locate the lighting option label for the Dark Sea.");
    }
}
