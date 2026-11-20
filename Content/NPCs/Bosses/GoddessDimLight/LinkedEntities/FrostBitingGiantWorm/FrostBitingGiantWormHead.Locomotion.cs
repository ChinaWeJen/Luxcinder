using System;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

internal sealed partial class FrostBitingGiantWormHead
{
    private void ApplyPhysicalTurning()
    {
        Vector2 desired = NPC.velocity;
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
        float heading = _turn.Update(targetHeading, angularLimit, 0.012f);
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
        float along = MathHelper.Clamp(distance / (TrailCoverage - 280f), 0f, 1f);
        float envelope = along * along;
        float phase = _swimClock - distance * 0.007f;
        float movement = MathHelper.Clamp(NPC.velocity.Length() / 20f, 0.25f, 1f);
        float lateral = (MathF.Sin(phase) * 18f * movement + _tailDeflection) * envelope;
        return new Vector2(-forward.Y, forward.X) * lateral;
    }
}
