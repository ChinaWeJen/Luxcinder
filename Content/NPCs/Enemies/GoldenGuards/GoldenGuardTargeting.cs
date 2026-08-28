using Terraria;

namespace Luxcinder.Content.NPCs.Enemies.GoldenGuards;

internal static class GoldenGuardTargeting
{
    public static bool TryGetActivePlayer(NPC npc, out Player player)
    {
        npc.TargetClosest(faceTarget: false);
        if (npc.HasValidTarget)
        {
            player = Main.player[npc.target];
            if (player.active && !player.dead)
                return true;
        }

        player = null;
        return false;
    }
}
