#if !LUXCINDER_PRODUCTION
using System;
using System.Globalization;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.GameContent;
using Terraria.ID;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics.Vfx.Development;

public sealed class VfxPreviewCommand : ModCommand
{
    private static readonly VfxHandle[] Handles = new VfxHandle[128];
    public override string Command => "luxvfx";
    public override CommandType Type => CommandType.Chat;
    public override string Usage => "/luxvfx [editor|gallery|all|impact|charge|rift|beam|fork|dissolve|reassemble|layers|mask|post|stress <1..128> [large]|stop|status|reset|tune <style|quality|intensity|glow|bloom|distortion|limit|flash|refraction> <value>]";
    public override string Description => Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.VfxPreview.Description");
    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.gameMenu || Main.dedServ || VfxSystem.Instance == null) return;
        string command = args.Length == 0 ? "all" : args[0].ToLowerInvariant();
        if (command is "editor" or "gallery") { VfxEditorSystem.Instance?.Toggle(); return; }
        if (command == "status")
        { caller.Reply($"LuxVfx: {VfxSystem.Settings.Quality}; {VfxSystem.Instance.Statistics}"); return; }
        if (command == "stress")
        {
            if (args.Length is < 2 or > 3 || !int.TryParse(args[1], out int count) || count is < 1 or > 128
                || args.Length == 3 && args[2] != "large") { caller.Reply(Usage); return; }
            foreach (VfxHandle handle in Handles) handle.Stop(0);
            for (int i = 0; i < count; i++)
            {
                VfxPreset preset = i % 2 == 0 ? VfxPresets.SpatialRift : VfxPresets.AetherCharge;
                if (args.Length == 3) preset = preset with { Radius = 2048f };
                Handles[i] = LuxVfx.Start(preset, Main.LocalPlayer.Center + new Vector2((i % 8 - 3.5f) * 80, (i / 8 - 3) * 40),
                    new VfxOptions { Seed = i, Scale = args.Length == 3 ? 2f : 1f });
            }
            caller.Reply(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.VfxPreview.Stress"));
            return;
        }
        if (command == "reset") { VfxSystem.PreviewOverride = null; caller.Reply(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.VfxPreview.Reset")); return; }
        if (command == "tune")
        {
            if (args.Length != 3 || !Tune(args[1], args[2])) { caller.Reply(Usage); return; }
            caller.Reply(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.VfxPreview.Tuned"));
            return;
        }
        if (command is "beam" or "fork" or "dissolve" or "reassemble" or "layers" or "mask" or "post")
        {
            foreach (VfxHandle handle in Handles) handle.Stop(0);
            Vector2 at = Main.LocalPlayer.Center-new Vector2(0,130);
            if (command is "beam" or "fork") Handles[0] = LuxVfx.EmitBeam(
                (command == "beam" ? VfxPresets.ArcBeam : VfxPresets.ForkedLightning) with { DurationTicks=180 },
                at-new Vector2(340,0),at-new Vector2(0,230),at+new Vector2(340,0));
            else if (command is "dissolve" or "reassemble")
            {
                Main.instance.LoadItem(ItemID.FallenStar);
                Texture2D sprite = TextureAssets.Item[ItemID.FallenStar].Value;
                Rectangle source = Main.itemAnimations[ItemID.FallenStar]?.GetFrame(sprite) ?? sprite.Bounds;
                Vector2 size = new Vector2(source.Width,source.Height) * (160f/System.Math.Max(source.Width,source.Height));
                Handles[0] = LuxVfx.Dissolve(sprite,at,size,reassemble:command == "reassemble",durationTicks:180,source:source);
            }
            else if (command == "layers")
            {
                Handles[0] = LuxVfx.Start(VfxPresets.SpatialRift,at-new Vector2(160,0));
                Handles[1] = LuxVfx.Start(VfxPresets.SpatialRift,at+new Vector2(160,0),new VfxOptions { Layer=VfxLayer.OverWorld });
            }
            else if (command == "mask")
                Handles[0] = LuxVfx.Start(VfxPresets.AetherCharge,at,new VfxOptions { Mask=new VfxMask(VfxMaskShape.Rectangle,new Vector2(0.65f)) });
            else Handles[0] = LuxVfx.Start(VfxPresets.SpatialRift,at,new VfxOptions { ScreenDistortion=1f });
            caller.Reply(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.VfxPreview.Preview"));
            return;
        }
        if (command is not ("all" or "impact" or "charge" or "rift" or "stop")) { caller.Reply(Usage); return; }
        foreach (VfxHandle handle in Handles) handle.Stop();
        if (command == "stop") { VfxEditorSystem.Instance?.Close(); return; }
        Vector2 center = Main.MouseWorld;
        if (command == "all") center = Main.LocalPlayer.Center - new Vector2(0, 150);
        if (command is "all" or "impact") Handles[0] = LuxVfx.Emit(VfxPresets.AbyssImpact,
            center + (command == "all" ? new Vector2(-240, 0) : Vector2.Zero));
        if (command is "all" or "charge") Handles[1] = LuxVfx.Start(VfxPresets.AetherCharge, center);
        if (command is "all" or "rift") Handles[2] = LuxVfx.Start(VfxPresets.SpatialRift,
            center + (command == "all" ? new Vector2(240, 0) : Vector2.Zero));
        caller.Reply(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.VfxPreview.LocalPreview"));
    }
    private static bool Tune(string key, string value)
    {
        VfxSettings s = VfxSystem.Settings;
        key = key.ToLowerInvariant();
        if (key=="style" && Enum.TryParse(value,true,out VfxArtStyle style) && Enum.IsDefined(style))
        { VfxSystem.PreviewOverride=s with { ArtStyle=style }; return true; }
        if (key == "quality" && Enum.TryParse(value, true, out VfxQuality quality) && Enum.IsDefined(quality)) s = s with { Quality = quality };
        else if (key == "limit" && int.TryParse(value, out int limit) && limit is >= 8 and <= 128) s = s with { InstanceLimit = limit };
        else if (key is "flash" or "refraction" && bool.TryParse(value, out bool toggle))
            s = key == "flash" ? s with { ReducedFlashes = toggle } : s with { Refraction = toggle };
        else if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)
            && float.IsFinite(number) && number is >= 0 and <= 2)
        {
            switch (key)
            {
                case "intensity": s = s with { Intensity = number }; break;
                case "glow": s = s with { Glow = number }; break;
                case "bloom": s = s with { Bloom = number }; break;
                case "distortion": s = s with { Distortion = number }; break;
                default: return false;
            }
        }
        else return false;
        VfxSystem.PreviewOverride = s;
        return true;
    }
}
#endif
