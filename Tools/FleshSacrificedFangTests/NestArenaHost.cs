using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Common.Systems;

internal static class FangArenaSystem
{
    internal static bool HasArena, Mirrored, Witness = true;
    internal static Rectangle ArenaBounds = new(250, 250, 200, 200);
    internal static Vector2 KnotWorld = new(5500f, 5700f);
    internal static Vector2 CocoonWorld => KnotWorld + new Vector2(Mirrored ? -128f : 128f, -16f);
    internal static bool KnotClear => HasArena && !Collision.Blocked;
    internal static NPC Resident => Main.npc[7];
    internal static bool Contains(Player player, int margin = 0) => HasArena;
    internal static bool HasNestWitness => HasArena && Witness;
    internal static bool CanPull(Player player, NPC npc)
        => HasArena && player?.active == true && !player.dead && npc?.active == true && !Collision.Blocked
            && Vector2.DistanceSquared(player.Center, KnotWorld) <= 96f * 96f;
}
