using System;
using Luxcinder.Content.NPCs.Bosses;
using Luxcinder.Content.World.FangCrimson.Fear;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

public sealed class FangFearCommand : ModCommand
{
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFangDebug;
    public override string Command => "luxfangfear";
    public override CommandType Type => CommandType.Chat;
    public override string Usage => "/luxfangfear [exit|recover]";
    public override string Description => Language.GetTextValue("Mods.Luxcinder.FangFear.Command");
    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer) { caller.Reply(Language.GetTextValue("Mods.Luxcinder.FangFear.SinglePlayer")); return; }
        if (caller.Player.difficulty == 2) { caller.Reply(Language.GetTextValue("Mods.Luxcinder.FangFear.Hardcore")); return; }
        if (args.Length > 1) { caller.Reply(Usage); return; }
        string mode = args.Length == 0 ? "enter" : args[0].ToLowerInvariant();
        if (mode == "exit") { FangFearSystem.Exit(); return; }
        if (mode == "recover") { caller.Player.GetModPlayer<FangFearPlayer>().Recover(); return; }
        if (mode != "enter") { caller.Reply(Usage); return; }
        if (caller.Player.dead || FangFearSystem.Active) return;
        if (!FangFearSystem.Begin(null, caller.Player, preview: true)) caller.Reply(Language.GetTextValue("Mods.Luxcinder.FangFear.EnterFailed"));
    }
}
