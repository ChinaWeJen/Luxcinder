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
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFang;
    public override string Command => "luxfang";
    public override CommandType Type => CommandType.World;
    public override string Usage => "/luxfang [pose|crawl|fight]";
    public override string Description => "Inspect the eight-leg pose, air crawling or the ambush encounter.";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        string mode = args.Length == 0 ? "pose" : args[0].ToLowerInvariant();
        if (args.Length > 1 || (mode != "pose" && mode != "crawl" && mode != "fight"))
        {
            caller.Reply(Usage);
            return;
        }
        Player player = caller.Player;
        if (player == null || !player.active || player.dead)
        {
            caller.Reply("Enter a world with a living player before testing the crawler.");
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
                caller.Reply("No free NPC slot is available.");
                return;
            }
            boss = Main.npc[index];
            boss.Center = position;
        }
        ((FleshSacrificedFang)boss.ModNPC).SetMode(mode == "pose" ? FangMode.Pose : mode == "fight" ? FangMode.Fight : FangMode.Crawl);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: boss.whoAmI);
        caller.Reply(mode == "fight" ? "Ambush encounter: approach for a pounce or close dash; retreat far enough to trigger hunting."
            : mode == "pose" ? "Reference pose: contact damage disabled. Use /luxfang crawl to test movement."
            : "Air crawling preview: contact damage disabled. Use /luxfang fight to start combat.");
    }
}
