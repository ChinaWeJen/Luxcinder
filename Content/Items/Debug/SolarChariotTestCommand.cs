#if !LUXCINDER_PRODUCTION
using Luxcinder.Content.NPCs.Bosses.SolarChariot;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

public sealed class SolarChariotTestCommand : ModCommand
{
    public override string Command => "luxchariot";
    public override CommandType Type => CommandType.World;
    public override string Usage => "/luxchariot [1|2|3]";
    public override string Description => Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.Commands.SolarChariotTest.Description");

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        Player player = caller.Player;
        if (player == null || !player.active || player.dead) return;
        int phase = 1;
        if (args.Length > 1 || (args.Length == 1 && (!int.TryParse(args[0], out phase) || phase < 1 || phase > 3)))
        {
            caller.Reply(Usage);
            return;
        }
        int type = ModContent.NPCType<SolarChariot>();
        if (NPC.AnyNPCs(type))
        {
            caller.Reply(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.Commands.SolarChariotTest.Active"));
            return;
        }
        int index = NPC.NewNPC(player.GetSource_Misc("SolarChariotPhysicsTest"),
            (int)player.Center.X, (int)player.Center.Y - 420, type, Target: player.whoAmI);
        if ((uint)index >= Main.maxNPCs) return;
        NPC boss = Main.npc[index];
        if (phase > 1) boss.life = (int)(boss.lifeMax * (phase == 2 ? 0.45f : 0.20f));
        boss.netUpdate = true;
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: index);
        caller.Reply(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.Commands.SolarChariotTest.Summoned"));
    }
}
#endif
