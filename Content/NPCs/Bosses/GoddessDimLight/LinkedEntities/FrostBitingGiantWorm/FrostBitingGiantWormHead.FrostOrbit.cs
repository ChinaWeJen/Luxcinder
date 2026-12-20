using System;
using Luxcinder.Content.Projectiles.Bosses;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

internal sealed partial class FrostBitingGiantWormHead
{
    // Opening attack: ?啁?粹爸. Ticks are at 60 per second.
    internal const int FrostOrbitDurationTicks = 12 * 60;
    internal const float FrostOrbitStartRadius = 40f * 16f;
    internal const float FrostOrbitRadiusStep = 5f * 16f;
    internal const int FrostOrbitShrinkIntervalTicks = 3 * 60;
    internal const int FrostOrbitShrinkCount = 2;
    internal const int FrostOrbitFirstVolleyTick = 2 * 60;
    internal const int FrostOrbitVolleyIntervalTicks = 3 * 60;
    internal const int FrostOrbitVolleyCount = 3;
    internal const float FrostOrbitBaseSpeed = 30f;
    internal const float FrostOrbitSpeedStep = 2f;
    internal const float FrostOrbitPortalOffset = 96f;
    internal const float FrostOrbitPortalDiameter = 112f;
    internal const float FrostOrbitSpikeSpeed = FrostWormIceSpike.Speed;
    internal const int FrostOrbitSpikeDamage = 22;

    private bool _openingAttackDone;
    private sbyte _orbitDirection = 1;
    // Snapshot of the player's position when this orbit starts; the worm circles this fixed
    // point instead of following the player around.
    private Vector2 _frostOrbitCenter;

    internal static float GetFrostOrbitRadius(int stateTimer)
    {
        int shrinks = Math.Clamp(stateTimer / FrostOrbitShrinkIntervalTicks, 0, FrostOrbitShrinkCount);
        return FrostOrbitStartRadius - FrostOrbitRadiusStep * shrinks;
    }

    internal static float GetFrostOrbitSpeed(int stateTimer)
    {
        int shrinks = Math.Clamp(stateTimer / FrostOrbitShrinkIntervalTicks, 0, FrostOrbitShrinkCount);
        return FrostOrbitBaseSpeed + FrostOrbitSpeedStep * shrinks;
    }

    internal static bool IsFrostOrbitVolleyTick(int stateTimer)
    {
        if (stateTimer < FrostOrbitFirstVolleyTick)
            return false;
        int elapsed = stateTimer - FrostOrbitFirstVolleyTick;
        return elapsed / FrostOrbitVolleyIntervalTicks < FrostOrbitVolleyCount
            && elapsed % FrostOrbitVolleyIntervalTicks == 0;
    }

    internal static int GetFrostOrbitTicksUntilNextVolley(int stateTimer)
    {
        int lastVolley = FrostOrbitFirstVolleyTick + (FrostOrbitVolleyCount - 1) * FrostOrbitVolleyIntervalTicks;
        if (stateTimer > lastVolley)
            return int.MaxValue;
        if (stateTimer <= FrostOrbitFirstVolleyTick)
            return FrostOrbitFirstVolleyTick - stateTimer;
        int remainder = (stateTimer - FrostOrbitFirstVolleyTick) % FrostOrbitVolleyIntervalTicks;
        return remainder == 0 ? 0 : FrostOrbitVolleyIntervalTicks - remainder;
    }

    private void BeginFrostOrbit(Player target)
    {
        _openingAttackDone = true;
        _frostOrbitCenter = target.Center;
        Vector2 radial = NPC.Center - _frostOrbitCenter;
        if (NPC.velocity.LengthSquared() > 4f)
        {
            float cross = radial.X * NPC.velocity.Y - radial.Y * NPC.velocity.X;
            _orbitDirection = (sbyte)(cross >= 0f ? 1 : -1);
        }
        else
        {
            _orbitDirection = (sbyte)(radial.Y >= 0f ? -1 : 1);
        }
        _headContact = false;
        _steering.Reset();
        SetState(AttackState.FrostOrbit);
    }

    private void SteerFrostOrbit(Player target, float radius, float speed)
    {
        Vector2 center = _frostOrbitCenter;
        Vector2 radial = NPC.Center - center;
        float distance = radial.Length();
        Vector2 outward = distance > 0.001f
            ? radial / distance
            : -_turn.Heading.ToRotationVector2();
        Vector2 tangent = new Vector2(-outward.Y, outward.X) * _orbitDirection;
        // Orbit around the captured snapshot center: parent velocity is not inherited, so the
        // circle stays fixed even while the player runs away.
        float radialVelocity = Vector2.Dot(NPC.velocity, outward);
        float tangentVelocity = Vector2.Dot(NPC.velocity, tangent);
        // A discrete straight step along the tangent drifts outward by speed^2 / (2 * radius) per tick
        // relative to the measured radial velocity. Compensate so the orbit settles on the requested radius.
        float curvatureDrift = tangentVelocity * tangentVelocity / (2f * MathF.Max(distance, 64f));
        float radialSpeed = Math.Clamp(
            (radius - distance) * 0.08f - (radialVelocity - curvatureDrift) * 1f - curvatureDrift,
            -speed * 0.4f, speed * 0.4f);
        // Infernum-style urgency: chase the orbit point at a high, escalating speed.
        // Feed the turn motor's exact steady tracking lag forward, then add a damped radial correction.
        float orbitRate = speed / MathF.Max(distance, 64f);
        float trackingError = MathF.Max(
            orbitRate / PhysicsTurn2D.ErrorDamping,
            orbitRate * orbitRate / (2f * MaxTurnAngularAcceleration));
        // The motor advances heading by orbitRate during the same update, so the steady heading
        // trails the desired target by (trackingError - orbitRate).
        float lead = _orbitDirection * MathF.Min(trackingError - orbitRate, 0.4f);
        float radialAngle = -_orbitDirection * MathF.Asin(Math.Clamp(radialSpeed / speed, -0.9f, 0.9f));
        float desiredHeading = tangent.ToRotation() + lead + radialAngle;
        NPC.velocity = desiredHeading.ToRotationVector2() * speed;
    }

    private void UpdateFrostOrbit(Player target)
    {
        float radius = GetFrostOrbitRadius(_stateTimer);
        float speed = GetFrostOrbitSpeed(_stateTimer);
        SteerFrostOrbit(target, radius, speed);

        if (IsAuthority && IsFrostOrbitVolleyTick(_stateTimer))
        {
            FireFrostOrbitVolley(target);
        }
        if (_stateTimer >= FrostOrbitDurationTicks && IsAuthority)
        {
            _steering.Reset();
            _skyFlyStartTick = 0;
            SetState(AttackState.FrostSkyStrike);
        }
    }

    private void FireFrostOrbitVolley(Player target)
    {
        var ordered = new System.Collections.Generic.List<(int Order, NPC Segment)>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC segment = Main.npc[i];
            if (segment == null || !segment.active || segment.realLife != NPC.whoAmI)
                continue;
            if (segment.type != BodyType && segment.type != TailType)
                continue;
            ordered.Add(((int)segment.ai[2], segment));
        }
        if (ordered.Count == 0)
            return;
        ordered.Sort((a, b) => a.Order.CompareTo(b.Order));
        var positions = new System.Collections.Generic.List<Vector2>(ordered.Count);
        foreach (var entry in ordered)
            positions.Add(entry.Segment.Center);
        int[] picks = FrostWormVolleyPattern.SelectBodySegments(positions, target.Center,
            (min, max) => Main.rand.Next(min, max),
            (min, max) => Main.rand.NextFloat(min, max));
        int projectileType = ModContent.ProjectileType<FrostWormIceSpike>();
        foreach (int pick in picks)
        {
            NPC segment = ordered[pick].Segment;
            Vector2 outward = (segment.Center - target.Center).SafeNormalize(Vector2.UnitY);
            Vector2 portalPosition = segment.Center + outward * FrostOrbitPortalOffset;
            Vector2 toPlayer = target.Center - portalPosition;
            float lineLength = toPlayer.Length();
            float launchAngle = lineLength > 0.001f
                ? toPlayer.ToRotation()
                : (-outward).ToRotation();
            SpawnFrostOrbitPortal(portalPosition);
            int index = Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                portalPosition,
                Vector2.Zero,
                projectileType,
                FrostOrbitSpikeDamage,
                1.5f,
                Main.myPlayer,
                FrostWormIceSpike.WarningTicks + 1,
                launchAngle,
                lineLength);
            if (index >= 0 && index < Main.maxProjectiles)
                Main.projectile[index].netUpdate = true;
        }
    }

    private void SpawnFrostOrbitPortal(Vector2 point)
    {
        int type = ModContent.ProjectileType<IceRiftPortalFx>();
        int diameter = (int)FrostOrbitPortalDiameter;
        for (int side = 0; side < 2; side++)
        {
            int index = Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                point,
                Vector2.Zero,
                type,
                0,
                0f,
                Main.myPlayer,
                0f,
                side,
                0f);
            if (index < 0 || index >= Main.maxProjectiles)
                continue;
            Projectile portal = Main.projectile[index];
            Vector2 center = portal.Center;
            portal.width = diameter;
            portal.height = diameter;
            portal.position = center - portal.Size * 0.5f;
            portal.netUpdate = true;
        }
    }
}
