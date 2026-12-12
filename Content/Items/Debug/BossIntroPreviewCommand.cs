#if !LUXCINDER_PRODUCTION
using System.Globalization;
using Luxcinder.Functions.Features.BossIntroductions;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

/// <summary>Inspects the entrance without spawning, damaging, or freezing a boss.</summary>
public sealed class BossIntroPreviewCommand : ModCommand
{
    public override string Command => "luxintro";
    public override CommandType Type => CommandType.Chat;
    public override string Usage => "/luxintro [NPC internal name] [seconds] | /luxintro stop";
    public override string Description => Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.Commands.BossIntroPreview.Description");

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.gameMenu) return;
        if (args.Length > 0 && args[0].Equals("stop", System.StringComparison.OrdinalIgnoreCase))
        { BossIntroSystem.StopPreview(); return; }
        string name = "NightmaresNucleus";
        if (args.Length > 0) name = args[0];
        float? time = null;
        if (args.Length > 1)
        {
            if (!float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                || !float.IsFinite(value) || value < 0 || value >= BossIntroTimeline.Duration)
            { caller.Reply(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.Commands.BossIntroPreview.InvalidSeconds", BossIntroTimeline.Duration)); return; }
            time = value;
        }
        if (Mod.TryFind<ModNPC>(name, out ModNPC npc)) name = npc.DisplayName.Value;
        BossIntroSystem.Preview(name, time);
    }
}
#endif
