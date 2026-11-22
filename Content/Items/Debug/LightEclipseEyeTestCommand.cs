#if !LUXCINDER_PRODUCTION
using Luxcinder.Content.NPCs.Bosses.LightEclipseEye;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

/// <summary>Spawns the flight physics sample on world authority in development builds.</summary>
public sealed class LightEclipseEyeTestCommand : ModCommand
{
    public override string Command => "luxeye";
    public override CommandType Type => CommandType.World;
    public override string Usage => "/luxeye";
    public override string Description => "Summon Light Eclipse Eye to test flight inertia, dash motion and recoil.";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        Player player = caller.Player;
        if (player == null || !player.active || player.dead)
        {
            caller.Reply("Enter a world with a living player before summoning the physics sample.");
            return;
        }

        int bossType = ModContent.NPCType<LightEclipseEye>();
        if (NPC.AnyNPCs(bossType))
        {
            caller.Reply("Light Eclipse Eye is already active.");
            return;
        }
        int index = NPC.NewNPC(player.GetSource_Misc("LightEclipseEyePhysicsTest"),
            (int)player.Center.X, (int)player.Center.Y - 420, bossType, Target: player.whoAmI);
        if ((uint)index >= Main.maxNPCs)
        {
            caller.Reply("No free NPC slot is available.");
            return;
        }
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: index);
        caller.Reply("Light Eclipse Eye summoned. Watch banking, windup compression, dash recovery and volley recoil.");
    }
}
#endif
