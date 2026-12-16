using System;
using Luxcinder.Content.World.OlympusRange;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Enemies.GoldenGuards;

internal static class GoldenGuardTerrain
{
    internal readonly record struct Cover(Vector2 Hide, Vector2 Peek);
    private const float JumpGravity = .30f;

    internal static bool NearOtherGuard(NPC npc, Vector2 position, float distance)
    {
        foreach (NPC other in Main.ActiveNPCs)
            if (other.whoAmI != npc.whoAmI && other.ModNPC is Guard &&
                Vector2.DistanceSquared(position, other.Center) < distance * distance)
                return true;

        return false;
    }

    private static bool TrySurface(float x, float top, float bottom, out float surface)
    {
        int tileX = (int)(x / 16f);
        float localX = x - tileX * 16f;
        for (int y = (int)(top / 16f); y <= (int)(bottom / 16f); y++)
        {
            if (!WorldGen.InWorld(tileX, y, 2))
                break;

            Tile tile = Main.tile[tileX, y];
            if (!tile.HasUnactuatedTile || !Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType])
                continue;

            surface = y * 16f + (tile.IsHalfBlock ? 8f : tile.Slope switch
            {
                SlopeType.SlopeDownRight => localX,
                SlopeType.SlopeDownLeft => 16f - localX,
                _ => 0f
            });
            if (surface >= top && surface <= bottom)
                return true;
        }

        surface = 0f;
        return false;
    }

    internal static bool TryGetStance(NPC npc, out float tilt, out float footOffset)
    {
        Vector2 feet = npc.Bottom;
        const float footSpan = 20f;
        if (!TrySurface(feet.X - footSpan / 2, feet.Y - 13f, feet.Y + 18f, out float left) ||
            !TrySurface(feet.X + footSpan / 2, feet.Y - 13f, feet.Y + 18f, out float right))
        {
            tilt = footOffset = 0f;
            return false;
        }

        tilt = MathHelper.Clamp(MathF.Atan2(right - left, footSpan), -.58f, .58f);
        footOffset = MathHelper.Clamp((left + right) * .5f - feet.Y, -7f, 12f);
        return true;
    }

    private static bool TryFooting(float x, float feetY, int width, int height, float rise, float drop, out Vector2 center)
    {
        center = default;
        float halfSpan = Math.Max(5f, width * .28f);
        if (!TrySurface(x - halfSpan, feetY - rise, feetY + drop, out float left) ||
            !TrySurface(x + halfSpan, feetY - rise, feetY + drop, out float right) || Math.Abs(left - right) > 22f)
            return false;

        float surface = Math.Min(left, right);
        Vector2 topLeft = new(x - width / 2f, surface - height - 2f);
        if (!OlympusEncounters.ClearSpace(topLeft, width, height - 2))
            return false;

        center = topLeft + new Vector2(width / 2f, height / 2f);
        return true;
    }

    private static bool Walkable(NPC npc, Vector2 from, Vector2 to)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(Math.Abs(to.X - from.X) / 12f));
        float y = from.Y + npc.height / 2f;
        for (int i = 1; i <= steps; i++)
        {
            if (!TryFooting(MathHelper.Lerp(from.X, to.X, i / (float)steps), y,
                    npc.width, npc.height, 14f, 18f, out Vector2 next))
                return false;

            y = next.Y + npc.height / 2f;
        }

        return Math.Abs(y - npc.height / 2f - to.Y) < 18f;
    }

    internal static bool TryChooseCover(NPC npc, Vector2 observed, Vector2 previous, out Cover cover)
    {
        cover = default;
        float chance = 0f;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int distance = side == -1 ? 0 : 36; distance <= 150; distance += 18)
            {
                if (!TryFooting(npc.Center.X + side * distance, npc.Bottom.Y, npc.width, npc.height, 44f, 44f, out Vector2 hide) ||
                    Vector2.DistanceSquared(hide, observed) < 130f * 130f || NearOtherGuard(npc, hide, 82f) ||
                    OlympusEncounters.HasClearLine(hide - new Vector2(0, 12), observed) || !Walkable(npc, npc.Center, hide))
                    continue;

                int toward = Math.Sign(observed.X - hide.X);
                for (int reveal = 30; reveal <= 70; reveal += 10)
                {
                    if (!TryFooting(hide.X + toward * reveal, hide.Y + npc.height / 2f, npc.width, npc.height, 25f, 28f, out Vector2 peek) ||
                        Vector2.DistanceSquared(peek, observed) is < 112f * 112f or > 405f * 405f || NearOtherGuard(npc, peek, 72f) ||
                        !Walkable(npc, hide, peek) || !OlympusEncounters.HasClearLine(peek - new Vector2(0, 12), observed))
                        continue;

                    float weight = Vector2.DistanceSquared(hide, previous) < 42f * 42f ? .25f : 1f;
                    chance += weight;
                    if (Main.rand.NextFloat(chance) < weight)
                        cover = new Cover(hide, peek);

                    break;
                }
            }
        }

        return chance > 0f;
    }

    internal static bool TryChooseEvade(NPC npc, Vector2 threat, out Vector2 landing, out Vector2 launch)
    {
        landing = launch = default;
        float best = float.MinValue;
        int away = npc.Center.X >= threat.X ? 1 : -1;
        for (int direction = -1; direction <= 1; direction += 2)
        {
            for (int distance = 104; distance <= 252; distance += 21)
            {
                if (!TryFooting(npc.Center.X + direction * distance, npc.Bottom.Y, npc.width, npc.height, 56f, 40f, out Vector2 target) ||
                    Vector2.DistanceSquared(threat, target) < 124f * 124f || NearOtherGuard(npc, target, 78f) ||
                    !TryPlanJump(npc, target, out Vector2 velocity))
                    continue;

                bool hidden = !OlympusEncounters.HasClearLine(target - new Vector2(0, 12), threat);
                float score = (direction == away ? 30f : 0f) + (hidden ? 38f : 0f)
                    + Math.Min(340f, Vector2.Distance(target, threat)) * .22f
                    - Math.Abs(distance - 225f) * .27f + Main.rand.NextFloat(7f);
                if (score <= best)
                    continue;

                best = score;
                landing = target;
                launch = velocity;
            }
        }

        return best > float.MinValue;
    }

    internal static bool TryValidateEvade(NPC npc, Vector2 landing, out Vector2 launch)
    {
        launch = default;
        return !NearOtherGuard(npc, landing, 72f) &&
            TryFooting(landing.X, landing.Y + npc.height / 2f, npc.width, npc.height, 8f, 10f, out Vector2 safe) &&
            TryPlanJump(npc, safe, out launch);
    }

    private static bool TryPlanJump(NPC npc, Vector2 target, out Vector2 launch)
    {
        Vector2 offset = target - npc.Center;
        for (int duration = 28; duration <= 49; duration += 7)
        {
            launch = new Vector2(offset.X / duration, offset.Y / duration - JumpGravity * (duration + 1) * .5f);
            if (Math.Abs(launch.X) > 6.6f || launch.Y < -8.7f || launch.Y > -2.5f)
                continue;

            bool clear = true;
            for (int tick = 2; tick < duration; tick += 2)
            {
                Vector2 step = npc.position + launch * tick + new Vector2(0, JumpGravity * tick * (tick + 1) * .5f);
                if (OlympusEncounters.ClearSpace(step, npc.width, npc.height - 5))
                    continue;

                clear = false;
                break;
            }

            if (clear)
                return true;
        }

        launch = default;
        return false;
    }

    internal static bool HasVolleyExit(Player player, Vector2 muzzle, Vector2 direction, float spread, NPC guard)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 candidate = player.Center;
            for (int step = 1; step <= 7; step++)
            {
                float x = player.Center.X + side * step * 12f;
                if (!TryFooting(x, candidate.Y + player.height / 2f, player.width, player.height, 13, 20, out candidate))
                    break;

                Vector2 separation = candidate - guard.Center;
                if (Math.Abs(separation.X) < (player.width + guard.width) / 2f + 2 && Math.Abs(separation.Y) < guard.height * .75f)
                    break;

                if (step >= 3 && OutsideFan(muzzle, direction, spread, candidate, player.width / 2f + 10f))
                    return true;
            }
        }

        // An airborne player can drift to an open lane without assuming wings or a dash.
        if (Math.Abs(player.velocity.Y) <= 1.2f)
            return false;

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 delta = new(side * 56f, 18f);
            Vector2 allowed = Collision.TileCollision(player.position, delta, player.width, player.height);
            if (Vector2.DistanceSquared(allowed, delta) < 4f &&
                OutsideFan(muzzle, direction, spread, player.Center + allowed, player.width / 2f + 12f))
                return true;
        }

        return false;
    }

    private static bool OutsideFan(Vector2 from, Vector2 heading, float spread, Vector2 position, float margin)
    {
        Vector2 offset = position - from;
        for (int i = -1; i <= 1; i++)
        {
            Vector2 ray = heading.RotatedBy(spread * i);
            float distance = Vector2.Dot(offset, ray);
            if (distance <= 0f || Math.Abs(offset.X * ray.Y - offset.Y * ray.X) > margin)
                continue;

            if (OlympusEncounters.HasClearLine(from, from + ray * distance))
                return false;
        }

        return true;
    }
}
