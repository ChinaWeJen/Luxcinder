using System;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

internal sealed partial class FrostBitingGiantWormHead
{
    internal const float MaxTurnAngularAcceleration = 0.012f;

    private void ApplyPhysicalTurning()
    {
        if (_state == AttackState.FrostArcDive)
        {
            ApplyFrostArcDiveMotion();
            return;
        }
        Vector2 desired = NPC.velocity;
        if (_state == AttackState.FrostSkyStrike
            && _skyFlyStartTick > 0
            && _stateTimer >= _skyFlyStartTick
            && _stateTimer <= CurrentSkyFlyEndTick)
        {
            // Fast portal flight: turn normally toward the departure portal and accelerate into it,
            // preserving angular speed/acceleration bounds instead of snapping the movement heading.
            Vector2 offset = _skyPortalOut - NPC.Center;
            float distance = offset.Length();
            if (distance > 0.5f)
            {
                // DoG-style portal entry: fly straight at the portal without a last-moment hook,
                // then keep the same heading through it so the body streams in without whipping.
                Vector2 direction = offset / distance;
                float flyHeading = _turn.Update(direction.ToRotation(), 0.14f, MaxTurnAngularAcceleration);
                float flyCurrentSpeed = _incomingVelocity.Length();
                int remainingTicks = Math.Max(1, CurrentSkyFlyEndTick - _stateTimer + 1);
                float flyTargetSpeed = MathHelper.Clamp(distance / remainingTicks, 8f, FrostSkyFlySpeed);
                float flySpeed = flyCurrentSpeed + Math.Clamp(flyTargetSpeed - flyCurrentSpeed, -30f, 30f);
                float step = MathF.Min(MathF.Max(flySpeed, 0f), distance);
                NPC.velocity = flyHeading.ToRotationVector2() * step;
                NPC.rotation = flyHeading + MathHelper.PiOver2;
            }
            else
            {
                float flyHeading = _turn.Update(_turn.Heading, 0.14f, MaxTurnAngularAcceleration);
                NPC.velocity = Vector2.Zero;
                NPC.rotation = flyHeading + MathHelper.PiOver2;
            }
            _swimClock += 0.04f + NPC.velocity.Length() * 0.0018f;
            _tailSpring.Update(new Vector2(Math.Clamp(-_turn.AngularVelocity * 150f, -18f, 18f), 0f), 1f);
            _tailDeflection = Math.Clamp(_tailSpring.Position.X, -24f, 24f);
            return;
        }
        if (_state == AttackState.FrostSkyStrike
            && _skyFlyStartTick > 0
            && _stateTimer > CurrentSkyFlyEndTick
            && _stateTimer <= CurrentSkyEntryEndTick)
        {
            // Continue straight through the departure portal along the incoming flight direction
            // (DoG-style): never turn, stop, or snap direction at the portal rim.
            if (_stateTimer == CurrentSkyFlyEndTick + 1)
            {
                Vector2 incomingDirection = _incomingVelocity.LengthSquared() > 0.01f
                    ? _incomingVelocity.SafeNormalize(_turn.Heading.ToRotationVector2())
                    : _turn.Heading.ToRotationVector2();
                _skyEntryDirection = incomingDirection;
            }
            float entryHeading = _turn.Update(_skyEntryDirection.ToRotation(), 0.14f, MaxTurnAngularAcceleration);
            NPC.velocity = _skyEntryDirection * FrostSkyEntrySpeed;
            NPC.rotation = entryHeading + MathHelper.PiOver2;
            _swimClock += 0.04f + NPC.velocity.Length() * 0.0018f;
            _tailSpring.Update(new Vector2(Math.Clamp(-_turn.AngularVelocity * 150f, -18f, 18f), 0f), 1f);
            _tailDeflection = Math.Clamp(_tailSpring.Position.X, -24f, 24f);
            return;
        }
        if (_state == AttackState.FrostSkyStrike
            && _skyFlyStartTick > 0
            && _stateTimer > CurrentSkyChargeEndTick)
        {
            // Off-field return: slip invisibly under the player while the lightning barrage runs.
            float outroTargetHeading = desired.LengthSquared() > 0.001f
                ? desired.ToRotation()
                : MathHelper.Pi;
            float settledHeading = _turn.Update(outroTargetHeading, 0.14f, MaxTurnAngularAcceleration);
            NPC.velocity = desired;
            NPC.rotation = settledHeading + MathHelper.PiOver2;
            _swimClock += 0.04f + NPC.velocity.Length() * 0.0018f;
            _tailSpring.Update(new Vector2(Math.Clamp(-_turn.AngularVelocity * 150f, -18f, 18f), 0f), 1f);
            _tailDeflection = Math.Clamp(_tailSpring.Position.X, -24f, 24f);
            return;
        }
        if (_state == AttackState.FrostSkyStrike
            && _skyFlyStartTick > 0
            && _stateTimer > CurrentSkyEntryEndTick
            && _stateTimer < CurrentSkyChargeStartTick)
        {
            // Hidden portal travel: glide to the fixed arrival portal while the turn motor
            // quietly rotates the hidden head toward the portal->Destination charge heading.
            Vector2 aimOffset = _skyChargeAimTarget - _skyChargeStart;
            float aimHeading = aimOffset.LengthSquared() > 0.01f
                ? aimOffset.ToRotation()
                : MathHelper.Pi;
            float hiddenHeading = _turn.Update(aimHeading, 0.14f, MaxTurnAngularAcceleration);
            NPC.velocity = desired;
            NPC.rotation = hiddenHeading + MathHelper.PiOver2;
            _swimClock += 0.04f + NPC.velocity.Length() * 0.0018f;
            _tailSpring.Update(new Vector2(Math.Clamp(-_turn.AngularVelocity * 150f, -18f, 18f), 0f), 1f);
            _tailDeflection = Math.Clamp(_tailSpring.Position.X, -24f, 24f);
            return;
        }
        float speed = _incomingVelocity.Length();
        float requestedSpeed = Math.Min(60f, desired.Length());
        float targetHeading = desired.LengthSquared() > 0.001f ? desired.ToRotation() : _turn.Heading;
        if (_state == AttackState.SpikeWindup && _stateTimer >= _profile.WindupTicks - _profile.LockTicks)
        {
            targetHeading = _chargeDirection.ToRotation();
            requestedSpeed = 0f;
        }
        if (_state == AttackState.SpikeCharging) targetHeading = _chargeDirection.ToRotation();
        // Higher speed requires a wider turning radius (centripetal acceleration = speed * angular velocity).
        float angularLimit = Math.Min(0.14f, 3.4f / Math.Max(1f, speed));
        float heading = _turn.Update(targetHeading, angularLimit, MaxTurnAngularAcceleration);
        float speedStep = requestedSpeed > speed ? (_headContact ? 9f : 1.8f) : 3.4f;
        speed += Math.Clamp(requestedSpeed - speed, -speedStep, speedStep);
        NPC.velocity = heading.ToRotationVector2() * speed;
        NPC.rotation = heading + MathHelper.PiOver2;
        if (_headContact) _chargeTravel += Math.Max(0f, Vector2.Dot(NPC.velocity, _chargeDirection));

        _swimClock += 0.04f + speed * 0.0018f;
        _tailSpring.Update(new Vector2(Math.Clamp(-_turn.AngularVelocity * 150f, -18f, 18f), 0f), 1f);
        _tailDeflection = Math.Clamp(_tailSpring.Position.X, -24f, 24f);
    }

    private void UpdateBreachLeap()
    {
        FollowPath(_profile.LeapTicks);
        if (_stateTimer >= _profile.LeapTicks && IsAuthority)
        {
            _steering.Reset();
            SetState(AttackState.SpikePositioning);
        }
    }

    private static float FindSurfaceY(Vector2 playerCenter)
    {
        // Read-only local probes work on slopes and avoid world-edge tile indexing.
        for (float offset = -128f; offset <= 720f; offset += 16f)
        {
            Vector2 probe = playerCenter + new Vector2(-16f, offset);
            if (Collision.SolidCollision(probe, 32, 16))
                return probe.Y;
        }
        // Airborne arenas still get a continuous leap/dive; no terrain is created or destroyed.
        return playerCenter.Y + 160f;
    }

    internal Vector2 GetBodyWave(float distance, Vector2 forward)
    {
        if (IsDying) return Vector2.Zero;
        // While streaming through the portal and charging out, keep the trailing chain straight:
        // body wave + tail spring would read as the body coiling instead of emerging straight.
        if (_state == AttackState.FrostArcDive && _stateTimer > FrostArcDiveFlightTicks)
            return Vector2.Zero;
        if (_state == AttackState.FrostSkyStrike
            && _stateTimer > CurrentSkyFlyEndTick
            && _stateTimer <= CurrentSkyChargeEndTick)
            return Vector2.Zero;
        float along = MathHelper.Clamp(distance / (TrailCoverage - 280f), 0f, 1f);
        float envelope = along * along;
        float phase = _swimClock - distance * 0.007f;
        float movement = MathHelper.Clamp(NPC.velocity.Length() / 20f, 0.25f, 1f);
        float lateral = (MathF.Sin(phase) * 18f * movement + _tailDeflection) * envelope;
        return new Vector2(-forward.Y, forward.X) * lateral;
    }
}
