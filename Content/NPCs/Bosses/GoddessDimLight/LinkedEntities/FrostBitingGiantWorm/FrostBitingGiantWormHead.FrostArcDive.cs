using System;
using Luxcinder.Content.Projectiles.Bosses;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

internal sealed partial class FrostBitingGiantWormHead
{
    // Solo phase 2 cycling attack: a 1.5 second fast arc-dive + dense lightning chase.
    // The worm bursts out of the ground behind the player immediately, arcs overhead and drills
    // into the ground at the player's predicted 5-tile movement point. Every 3 ticks during the
    // opening warning window it scans the player's current position and leaves a "[!]" zone;
    // the warning window is sized so the last sky bolt ends on the exact tick the worm reaches
    // its predicted dive point.
    internal const int FrostArcDiveDurationTicks = 90; // 1.5s
    internal const int FrostArcDiveWarningTicks = FrostSkyLightning.WarningTicks;
    internal const int FrostArcDiveActiveTicks = FrostSkyLightning.ActiveTicks;
    internal const int FrostArcDiveWarningIntervalTicks = 3;
    internal const int FrostArcDiveWarningWindowTicks =
        FrostArcDiveDurationTicks - (FrostArcDiveWarningTicks + FrostArcDiveActiveTicks); // 34
    internal const int FrostArcDiveWarningCount =
        (FrostArcDiveWarningWindowTicks - 1) / FrostArcDiveWarningIntervalTicks + 1; // 12
    internal const int FrostArcDiveFlightTicks = 90; // visible arc lasts the full 1.5s
    internal const int FrostArcDiveEmergeHiddenTicks = 0;
    internal const int FrostArcDiveLockTick = FrostArcDiveFlightTicks * 4 / 5; // 72
    internal const float FrostArcDiveLeadTiles = 5f;
    internal const float FrostArcDiveLeadPixels = FrostArcDiveLeadTiles * 16f; // 80
    internal const float FrostArcDiveBehindDistance = 760f;
    internal const float FrostArcDiveArcHeight = 1080f;
    internal const float FrostArcDiveStartDepth = 35f;
    internal const float FrostArcDiveGroundDepth = 70f;
    internal const float FrostArcDiveFlightMaxSpeed = 64f;
    internal const float FrostArcDiveAimLerp = 0.3f;
    internal const float FrostArcDiveAimMaxStep = 16f;
    internal const float FrostArcDiveWarningSize = FrostSkyLightning.DefaultSize;

    private Vector2 _frostArcStart;
    private Vector2 _frostArcDivePoint;
    private bool _frostArcLocked;

    internal static bool IsFrostArcDiveWarningTick(int timer)
        => timer >= 1 && timer <= FrostArcDiveWarningWindowTicks
            && (timer - 1) % FrostArcDiveWarningIntervalTicks == 0;

    internal static Vector2 GetFrostArcDiveMoveDirection(Vector2 playerVelocity, int facing)
    {
        if (playerVelocity.LengthSquared() > 0.01f)
            return Vector2.Normalize(playerVelocity);
        return new Vector2(facing >= 0 ? 1f : -1f, 0f);
    }

    internal static Vector2 PredictFrostArcDivePoint(Vector2 playerCenter, Vector2 moveDirection)
        => playerCenter + moveDirection * FrostArcDiveLeadPixels;

    internal static Vector2 GetFrostArcDiveStart(Vector2 playerCenter, Vector2 moveDirection, int facing)
    {
        float behindDirX = MathF.Abs(moveDirection.X) > 0.05f
            ? MathF.Sign(moveDirection.X)
            : (facing >= 0 ? 1f : -1f);
        float x = playerCenter.X - behindDirX * FrostArcDiveBehindDistance;
        float surfaceY = FindSurfaceY(new Vector2(x, playerCenter.Y));
        return new Vector2(x, surfaceY + FrostArcDiveStartDepth);
    }

    internal static Vector2 GetFrostArcDiveGroundPoint(Vector2 playerCenter, Vector2 moveDirection)
    {
        Vector2 predicted = PredictFrostArcDivePoint(playerCenter, moveDirection);
        float surfaceY = FindSurfaceY(new Vector2(predicted.X, playerCenter.Y));
        return new Vector2(predicted.X, surfaceY + FrostArcDiveGroundDepth);
    }

    internal static Vector2 SmoothFrostArcDiveTarget(Vector2 current, Vector2 ideal)
    {
        Vector2 lerped = Vector2.Lerp(current, ideal, FrostArcDiveAimLerp);
        Vector2 delta = ideal - lerped;
        float distance = delta.Length();
        if (distance <= FrostArcDiveAimMaxStep || distance <= 0.0001f)
            return ideal;
        return lerped + delta / distance * FrostArcDiveAimMaxStep;
    }

    internal static Vector2 GetFrostArcDiveControlPoint(Vector2 start, Vector2 end)
    {
        Vector2 midpoint = (start + end) * 0.5f;
        return new Vector2(midpoint.X, midpoint.Y - FrostArcDiveArcHeight);
    }

    internal static Vector2 GetFrostArcDivePoint(Vector2 start, Vector2 end, float progress)
    {
        Vector2 control = GetFrostArcDiveControlPoint(start, end);
        float t = MathHelper.Clamp(progress, 0f, 1f);
        float inverse = 1f - t;
        return inverse * inverse * start + 2f * inverse * t * control + t * t * end;
    }

    private bool IsWormCompletelyUnderground(Player target)
    {
        float surfaceY = FindSurfaceY(target.Center);
        if (NPC.Center.Y - NPC.height * 0.5f < surfaceY)
            return false;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC segment = Main.npc[i];
            if (segment == null || !segment.active || segment == NPC)
                continue;
            if (segment.realLife != NPC.whoAmI)
                continue;
            if (segment.Center.Y - segment.height * 0.5f < surfaceY)
                return false;
        }
        return true;
    }

    private void UpdateFrostArcDive(Player target)
    {
        int timer = _stateTimer;
        if (timer <= FrostArcDiveFlightTicks)
        {
            NPC.alpha = timer <= FrostArcDiveEmergeHiddenTicks ? 255 : 0;
            Vector2 moveDirection = GetFrostArcDiveMoveDirection(target.velocity, target.direction);
            if (timer == 1)
            {
                _frostArcStart = GetFrostArcDiveStart(target.Center, moveDirection, target.direction);
                _frostArcDivePoint = GetFrostArcDiveGroundPoint(target.Center, moveDirection);
                _frostArcLocked = false;
                NPC.Center = _frostArcStart;
                NPC.velocity = Vector2.Zero;
                Vector2 initialForward = (GetFrostArcDivePoint(_frostArcStart, _frostArcDivePoint,
                    1f / FrostArcDiveFlightTicks) - _frostArcStart).SafeNormalize(Vector2.UnitX);
                _turn.Reset(initialForward.ToRotation());
                _steering.Reset();
                _bodyTrail.Reset(NPC.Center, initialForward, TrailCoverage);
                _contactStart = NPC.Center;
            }
            else if (!_frostArcLocked && timer < FrostArcDiveLockTick)
            {
                Vector2 predicted = GetFrostArcDiveGroundPoint(target.Center, moveDirection);
                _frostArcDivePoint = SmoothFrostArcDiveTarget(_frostArcDivePoint, predicted);
            }
            if (!_frostArcLocked && timer >= FrostArcDiveLockTick)
            {
                _frostArcLocked = true;
                if (IsAuthority)
                    NPC.netUpdate = true;
            }

            float previousProgress = (timer - 1) / (float)FrostArcDiveFlightTicks;
            float nextProgress = timer / (float)FrostArcDiveFlightTicks;
            Vector2 expected = GetFrostArcDivePoint(_frostArcStart, _frostArcDivePoint, previousProgress);
            Vector2 next = GetFrostArcDivePoint(_frostArcStart, _frostArcDivePoint, nextProgress);
            NPC.velocity = next - expected + PhysicsMotion2D.ClampMagnitude((next - NPC.Center) * 0.25f, 14f);
            _headContact = timer > FrostArcDiveEmergeHiddenTicks + 1 && timer < FrostArcDiveFlightTicks - 2;
        }
        else
        {
            _headContact = false;
            NPC.alpha = 255;
            NPC.velocity = Vector2.Zero;
        }

        if (IsAuthority && IsFrostArcDiveWarningTick(timer))
            SpawnFrostSkyZoneAt(target.Center.X, target.Center.Y, FrostArcDiveWarningSize,
                FrostArcDiveActiveTicks, FrostArcDiveWarningTicks);

        if (timer >= FrostArcDiveDurationTicks && IsAuthority)
        {
            NPC.alpha = 0;
            _headContact = false;
            _steering.Reset();
            SetState(AttackState.Burrowing);
        }
    }

    private void ApplyFrostArcDiveMotion()
    {
        Vector2 desired = NPC.velocity;
        if (_stateTimer <= FrostArcDiveFlightTicks)
        {
            float speed = _stateTimer == 1 ? 0f : _incomingVelocity.Length();
            float requestedSpeed = MathF.Min(FrostArcDiveFlightMaxSpeed, desired.Length());
            float targetHeading = desired.LengthSquared() > 0.001f ? desired.ToRotation() : _turn.Heading;
            float heading = _turn.Update(targetHeading, 0.16f, MaxTurnAngularAcceleration * 1.5f);
            float speedStep = requestedSpeed > speed ? 12f : 10f;
            speed += Math.Clamp(requestedSpeed - speed, -speedStep, speedStep);
            NPC.velocity = heading.ToRotationVector2() * speed;
            NPC.rotation = heading + MathHelper.PiOver2;
        }
        else
        {
            NPC.velocity = Vector2.Zero;
        }
        _swimClock += 0.04f + NPC.velocity.Length() * 0.0018f;
        _tailSpring.Update(new Vector2(Math.Clamp(-_turn.AngularVelocity * 150f, -18f, 18f), 0f), 1f);
        _tailDeflection = Math.Clamp(_tailSpring.Position.X, -24f, 24f);
    }
}
