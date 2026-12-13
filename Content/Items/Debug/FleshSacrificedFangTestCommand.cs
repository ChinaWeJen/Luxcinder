using Luxcinder.Content.NPCs.Bosses;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

/// <summary>World-authoritative visual and locomotion inspection for the eight-legged crawler.</summary>
public sealed class FleshSacrificedFangTestCommand : ModCommand
{
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFangDebug;
    public override string Command => "luxfang";
    public override CommandType Type => CommandType.World;
    public override string Usage => "/luxfang [pose|crawl|fight|grab|kick|sidekick]";
    public override string Description => Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.Commands.FleshSacrificedFangTest.Description");

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        string mode = args.Length == 0 ? "pose" : args[0].ToLowerInvariant();
        if (args.Length > 1 || (mode != "pose" && mode != "crawl" && mode != "fight" && mode != "grab" && mode != "kick" && mode != "sidekick"))
        {
            caller.Reply(Usage);
            return;
        }
        Player player = caller.Player;
        if (player == null || !player.active || player.dead)
        {
            caller.Reply(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.Commands.FleshSacrificedFangTest.EnterWorld"));
            return;
        }
        int type = ModContent.NPCType<FleshSacrificedFang>();
        NPC boss = null;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.type == type) { boss = npc; break; }
        if (boss == null)
        {
            float offset = FangEncounter.HeadReach(FangRig.WorldScale) + (mode == "fight" ? 560f : 160f);
            Vector2 position = player.Center - new Vector2(0f, offset);
            int index = NPC.NewNPC(player.GetSource_Misc("FleshSacrificedFangTest"), (int)position.X, (int)position.Y,
                type, Target: player.whoAmI);
            if ((uint)index >= Main.maxNPCs)
            {
                caller.Reply(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.FangArena.NoSlot"));
                return;
            }
            boss = Main.npc[index];
            boss.Center = position;
        }
        var fang = (FleshSacrificedFang)boss.ModNPC;
        if (mode is "grab" or "kick" or "sidekick") fang.PreviewStrike(mode == "grab" ? FangAttackKind.Grab : mode == "kick" ? FangAttackKind.Kick : FangAttackKind.SideKick, player.Center);
        else fang.SetMode(mode == "pose" ? FangMode.Pose : mode == "fight" ? FangMode.Fight : FangMode.Crawl);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: boss.whoAmI);
        caller.Reply(mode is "grab" or "kick" or "sidekick" ? Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.Commands.FleshSacrificedFangTest.Strike")
            : mode == "fight" ? "Active encounter: the boss creates angles, punishes close approaches and hunts retreating targets."
            : mode == "pose" ? "Reference pose: contact damage disabled. Use /luxfang crawl to test movement."
            : "Air crawling preview: contact damage disabled. Use /luxfang fight to start combat.");
    }
}
