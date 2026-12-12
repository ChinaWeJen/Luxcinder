using Microsoft.Xna.Framework;
using Terraria;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Content.World.FangCrimson;

namespace Luxcinder.Common.Systems;

public sealed partial class FangArenaSystem
{
    internal static Vector2 KnotWorld => LocalPoint(FangArenaLayout.Knot);
    internal static Vector2 CocoonWorld => LocalPoint(new Point(104, 141));
    internal static Vector2 LocalPoint(Point point) => KnotPosition(ArenaBounds, Mirrored, point);
    internal static Vector2 KnotPosition(Rectangle arena, bool mirrored, Point point)
    {
        int dx = point.X - FangArenaLayout.Arena.X, dy = point.Y - FangArenaLayout.Arena.Y;
        int x = mirrored ? arena.Right - 1 - dx : arena.Left + dx;
        return new Vector2(x * 16f + 8f, (arena.Top + dy) * 16f + 8f);
    }
    internal static bool CanPull(Player player, NPC npc)
        => HasArena && player?.active == true && !player.dead && npc?.active == true
            && npc.ModNPC is FleshSacrificedFang fang && fang.IsNestDormant && Contains(player)
            && Vector2.DistanceSquared(npc.Center, BossAnchor.ToVector2() * 16f + new Vector2(8f)) < 16f * 16f
            && Vector2.DistanceSquared(player.Center, KnotWorld) <= FangNestPull.Reach * FangNestPull.Reach
            && KnotUncontested(npc)
            && KnotClear
            && Collision.CanHitLine(player.Center, 1, 1, KnotWorld, 1, 1);
    internal static bool KnotClear => HasArena &&
        !Collision.SolidCollision(KnotWorld - new Vector2(16f, 21f), 32, 42);
    private static bool KnotUncontested(NPC resident)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
            if (Main.npc[i].active && !ReferenceEquals(Main.npc[i], resident) && Main.npc[i].ModNPC is FleshSacrificedFang) return false;
        return true;
    }
    internal static bool HasNestWitness
    {
        get
        {
            if (!HasArena) return false;
            for (int i = 0; i < Main.maxPlayers; i++)
                if (Main.player[i].active && !Main.player[i].dead && Contains(Main.player[i])) return true;
            return false;
        }
    }
}
