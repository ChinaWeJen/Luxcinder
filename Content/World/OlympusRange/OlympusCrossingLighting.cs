using Microsoft.Xna.Framework;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using Terraria;
using Terraria.Graphics.Light;
using Terraria.IO;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusCrossingLighting : ModSystem
{
    private LightMode? _preferredMode;
    private Hook _modeSetter;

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
        if (!OlympusCrossing.Active || Main.gameMenu)
        {
            RestoreLighting();
            return;
        }

        if (_preferredMode.HasValue)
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
            Mod.Logger.Warn("Could not locate the lighting option label for the Olympus crossing.");
    }
}
