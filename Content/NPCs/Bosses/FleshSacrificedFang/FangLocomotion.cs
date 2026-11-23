using System;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

/// <summary>Plans yaw and forward translation together; the gait, thorax and head share this motion frame.</summary>
internal static class FangLocomotion
{
    internal const float MaximumTurnRate = 0.006f;
    internal const float TurnAcceleration = 0.00035f;
    internal const float Acceleration = 0.10f;

    internal static FangMotionPlan Plan(FangBodyPose body, Vector2 velocity, float turnRate, Vector2 desiredVelocity,
        float? facing = null, float acceleration = Acceleration,
        float maximumTurnRate = MaximumTurnRate, float turnAcceleration = TurnAcceleration, bool allowReverse = false,
        bool allowStrafe = false, bool weightPivot = false)
    {
        float error = facing.HasValue ? PhysicsMotion2D.WrapAngle(facing.Value - body.Rotation)
            : desiredVelocity.LengthSquared() > 0.001f
                ? PhysicsMotion2D.WrapAngle(FangRig.Angle(desiredVelocity) - MathHelper.PiOver2 - body.Rotation) : 0f;
        float desiredTurn = Math.Clamp(error * 0.08f, -maximumTurnRate, maximumTurnRate);
        float turn = turnRate + Math.Clamp(desiredTurn - turnRate, -turnAcceleration, turnAcceleration);
        if (allowStrafe)
        {
            float strafeWeight = Math.Clamp(1f - MathF.Abs(error) / MathHelper.Pi, 0.20f, 1f);
            // Let the head lead a large turn while the supporting legs move the thorax around it.
            if (weightPivot)
                strafeWeight *= MathHelper.SmoothStep(1f, .20f, (MathF.Abs(error) - .35f) / 1.10f);
            Vector2 requested = desiredVelocity * strafeWeight;
            Vector2 next = PhysicsMotion2D.MoveTowards(velocity, requested, acceleration);
            return new(FangRig.Rotate(next, -body.Rotation - turn), turn, requested);
        }
        // Large heading changes pivot before accelerating, rather than translating sideways through planted feet.
        float alignment = Math.Max(0f, MathF.Cos(error));
        bool reverse = allowReverse && Vector2.Dot(desiredVelocity, FangRig.Direction(body.Rotation + MathHelper.PiOver2)) < 0f;
        float desiredSpeed = desiredVelocity.Length() * alignment * alignment * (reverse ? -1f : 1f);
        // Preserve signed momentum while a backing step brakes into a planted attack pose.
        float currentSpeed = Vector2.Dot(velocity, FangRig.Direction(body.Rotation + MathHelper.PiOver2));
        float speed = currentSpeed + Math.Clamp(desiredSpeed - currentSpeed, -acceleration, acceleration);
        Vector2 intent = FangRig.Direction(body.Rotation + turn + MathHelper.PiOver2) * desiredSpeed;
        return new(speed, turn, intent);
    }

    internal static FangBodyPose Predict(FangBodyPose body, Vector2 velocity, float turn, float ticks)
    {
        Vector2 displacement;
        if (MathF.Abs(turn) < 0.00001f)
            displacement = velocity * ticks;
        else
        {
            float angle = turn * ticks;
            float sine = MathF.Sin(angle), oneMinusCosine = 1f - MathF.Cos(angle);
            displacement = new Vector2(velocity.X * sine - velocity.Y * oneMinusCosine,
                velocity.X * oneMinusCosine + velocity.Y * sine) / turn;
        }
        return new(body.Center + displacement, body.Rotation + turn * ticks, body.Scale);
    }
}

internal readonly struct FangMotionPlan
{
    internal readonly float Speed, Turn;
    internal readonly Vector2 Intent;
    private readonly Vector2 localVelocity;
    private readonly bool strafe;
    internal FangMotionPlan(float speed, float turn, Vector2 intent)
        => (Speed, Turn, Intent, localVelocity, strafe) = (speed, turn, intent, Vector2.Zero, false);
    internal FangMotionPlan(Vector2 local, float turn, Vector2 intent)
        => (Speed, Turn, Intent, localVelocity, strafe) = (local.Length(), turn, intent, local, true);
    internal Vector2 Velocity(float rotation, float fraction = 1f)
        => strafe ? FangRig.Rotate(localVelocity, rotation + Turn * fraction) * fraction
            : FangRig.Direction(rotation + Turn * fraction + MathHelper.PiOver2) * (Speed * fraction);
}
