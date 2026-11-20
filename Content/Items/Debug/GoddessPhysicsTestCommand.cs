#if !LUXCINDER_PRODUCTION
using Luxcinder.Content.NPCs.Bosses.GoddessDimLight;
using Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

public sealed class GoddessPhysicsTestCommand : ModCommand
{
    public override string Command => "luxgoddess";
    public override CommandType Type => CommandType.World;
    public override string Usage => "/luxgoddess [worm]";
    public override string Description => "Test Goddess Dim Light flight and blade physics, or the frost worm with 'worm'.";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (args.Length > 1 || (args.Length == 1 && args[0] != "worm"))
        {
            caller.Reply(Usage);
            return;
        }
        Player player = caller.Player;
        if (player == null || !player.active || player.dead)
        {
            caller.Reply("Enter a world with a living player before testing boss physics.");
            return;
        }
        bool worm = args.Length == 1;
        int type = worm ? ModContent.NPCType<FrostBitingGiantWormHead>() : ModContent.NPCType<GoddessDimLight>();
        if (NPC.AnyNPCs(type))
        {
            caller.Reply("That physics sample is already active.");
            return;
        }
        int index = NPC.NewNPC(player.GetSource_Misc("GoddessPhysicsTest"),
            (int)player.Center.X + 380, (int)player.Center.Y + (worm ? 360 : -250), type, Target: player.whoAmI);
        if ((uint)index >= Main.maxNPCs)
        {
            caller.Reply("No free NPC slot is available.");
            return;
        }
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: index);
        caller.Reply(worm ? "Frost worm physics sample summoned." : "Goddess flight and blade physics sample summoned.");
    }
}
#endif
