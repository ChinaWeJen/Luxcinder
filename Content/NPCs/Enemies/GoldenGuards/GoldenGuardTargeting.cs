using System;
using Luxcinder.Content.World.OlympusRange;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Enemies.GoldenGuards;

internal static class GoldenGuardTargeting
{
    internal static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    internal static Player GetCombatTarget(NPC npc, GoldenSquadOrder order, out Vector2 home)
    {
        if (!order.Paired)
        {
            TryGetActivePlayer(npc, out Player soloTarget, out home);
            return soloTarget;
        }

        home = npc.GetGlobalNPC<OlympusEncounterNPC>().Home;
        Player target = order.GetTarget();
        npc.target = target?.whoAmI ?? Main.maxPlayers;
        return target;
    }

    internal static bool TryGetActivePlayer(NPC npc, out Player player, out Vector2 home)
    {
        OlympusEncounterNPC member = npc.GetGlobalNPC<OlympusEncounterNPC>();
        home = member.Group == 0 ? npc.Center : member.Home;
        player = null;
        float range = npc.ModNPC is Guard ? Guard.SniperRange + 100f : 880f;
        float nearest = range * range;
        foreach (Player candidate in Main.ActivePlayers)
        {
            if (candidate.dead || candidate.ghost ||
                member.Group != 0 && Vector2.DistanceSquared(candidate.Center, home) > 1750f * 1750f)
                continue;

            float distance = Vector2.DistanceSquared(candidate.Center, npc.Center);
            if (distance >= nearest)
                continue;

            nearest = distance;
            player = candidate;
        }

        if (player != null)
            npc.target = player.whoAmI;
        return player != null;
    }

    internal static bool CanSee(NPC npc, Player player) =>
        OlympusEncounters.HasClearLine(npc.Center, player.Center);

    internal static Vector2 LocalFlightGoal(NPC npc, Player target, Vector2 desired, float radius)
    {
        // A nearby player can keep the patrol local even when a wall breaks visual contact.
        if (target == null)
        {
            float nearest = (Guard.SniperRange + 120f) * (Guard.SniperRange + 120f);
            foreach (Player player in Main.ActivePlayers)
            {
                float distance = Vector2.DistanceSquared(npc.Center, player.Center);
                if (player.dead || player.ghost || distance >= nearest)
                    continue;

                target = player;
                nearest = distance;
            }
        }

        if (target == null)
            return desired;

        Vector2 offset = desired - target.Center;
        if (offset.LengthSquared() <= radius * radius)
            return desired;

        if (Vector2.DistanceSquared(npc.Center, target.Center) <= radius * radius)
            return npc.Center;

        int side = npc.Center.X < target.Center.X ? -1 : 1;
        Vector2 flank = target.Center + new Vector2(side * radius * .55f, -radius * .32f);
        return CanTravel(npc, flank) ? flank : target.Center + new Vector2(side * radius * .38f, -radius * .16f);
    }

    internal static bool CanTravel(NPC npc, Vector2 target) => CanTravelFrom(npc, npc.Center, target);

    internal static bool CanTravelFrom(NPC npc, Vector2 from, Vector2 target)
    {
        Vector2 delta = target - from;
        Vector2 topLeft = from - npc.Size * .5f;
        int samples = Math.Max(1, (int)MathF.Ceiling(delta.Length() / 12f));
        for (int i = 1; i <= samples; i++)
            if (!OlympusEncounters.ClearSpace(topLeft + delta * (i / (float)samples), npc.width, npc.height))
                return false;

        return true;
    }

    internal static void FlyToward(NPC npc, Vector2 destination, float speed)
    {
        Vector2 offset = destination - npc.Center;
        Vector2 desired = offset.SafeNormalize(Vector2.Zero) * Math.Min(speed, offset.Length() * .12f);
        Vector2 forward = desired.SafeNormalize(Vector2.Zero) * Math.Max(18, speed * 7);
        if (desired != Vector2.Zero && !CanTravel(npc, npc.Center + forward))
        {
            Vector2 left = forward.RotatedBy(-MathHelper.PiOver2);
            Vector2 right = -left;
            if (Math.Abs(offset.Y) < Math.Abs(offset.X) && left.Y > right.Y ||
                Math.Abs(offset.Y) >= Math.Abs(offset.X) && npc.whoAmI % 2 != 0)
                (left, right) = (right, left);

            desired = CanTravel(npc, npc.Center + left) ? left.SafeNormalize(Vector2.Zero) * speed * .75f :
                CanTravel(npc, npc.Center + right) ? right.SafeNormalize(Vector2.Zero) * speed * .75f : Vector2.Zero;
        }

        npc.velocity = Vector2.Lerp(npc.velocity, desired, .14f);
    }

    internal static void WalkToward(NPC npc, Vector2 destination, float speed)
    {
        int direction = Math.Sign(destination.X - npc.Center.X);
        float desired = direction * speed;
        if (direction != 0 && npc.velocity.Y == 0)
        {
            Point ahead = (npc.Bottom + new Vector2(direction * (npc.width * .5f + 12f), 1)).ToTileCoordinates();
            bool step = OlympusEncounters.Solid(ahead.X, ahead.Y - 1);
            bool groundAhead = step || OlympusEncounters.Solid(ahead.X, ahead.Y) ||
                OlympusEncounters.Solid(ahead.X, ahead.Y + 1) || OlympusEncounters.Solid(ahead.X, ahead.Y + 2);
            if (!groundAhead)
                desired = 0f;
            else if (step || npc.collideX)
            {
                Vector2 above = npc.position + new Vector2(direction * 16f, -34f);
                if (OlympusEncounters.ClearSpace(above, npc.width, npc.height))
                    npc.velocity.Y = -5.2f;
                else
                    desired = 0f;
            }
        }

        npc.velocity.X = MathHelper.Lerp(npc.velocity.X, desired, .15f);
        if (direction != 0)
            npc.direction = npc.spriteDirection = direction;
    }

    internal static void ShowAim(Vector2 origin, Vector2 direction, float length, int dustType)
    {
        if (Main.dedServ)
            return;

        for (float step = 14; step <= length; step += 22)
        {
            Vector2 point = origin + direction * step;
            if (Collision.SolidCollision(point - Vector2.One, 2, 2))
                break;

            Dust dust = Dust.NewDustPerfect(point, dustType, Vector2.Zero, 105, default, .65f);
            dust.noGravity = true;
        }
    }
}
