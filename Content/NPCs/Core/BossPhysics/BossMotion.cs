using System;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Core.BossPhysics;

/// <summary>
/// 为 Boss 提供基于速度的确定性运动求解。该类不直接修改位置，因而保留 Terraria 的碰撞与网络插值流程。
/// </summary>
public static class BossMotion
{
    private const float Epsilon = 0.0001f;

    /// <summary>
    /// 生成由两组不同频率叠加而成的悬浮偏移，避免单一正弦运动产生机械感。
    /// </summary>
    public static Vector2 GetHoverOffset(float elapsedTicks, int identity, in BossHoverProfile profile)
    {
        float phase = identity * 0.7548777f;
        float secondaryPhase = identity * 1.324718f + 1.1f;
        float secondary = profile.SecondaryMotionStrength;

        float x = MathF.Sin(elapsedTicks * profile.HorizontalFrequency + phase);
        x += MathF.Sin(elapsedTicks * profile.HorizontalFrequency * 0.47f + secondaryPhase) * secondary;

        float y = MathF.Sin(elapsedTicks * profile.VerticalFrequency + phase * 1.37f);
        y += MathF.Cos(elapsedTicks * profile.VerticalFrequency * 0.61f + secondaryPhase) * secondary;

        float normalization = 1f / (1f + secondary);
        return new Vector2(
            x * profile.HorizontalAmplitude * normalization,
            y * profile.VerticalAmplitude * normalization);
    }

    /// <summary>
    /// 围绕移动锚点悬浮并保持惯性。返回当前帧采用的悬浮目标点。
    /// </summary>
    public static Vector2 Hover(
        NPC npc,
        Vector2 anchorPosition,
        Vector2 anchorVelocity,
        float elapsedTicks,
        int identity,
        in BossFlightProfile flightProfile,
        in BossHoverProfile hoverProfile)
    {
        Vector2 hoverTarget = anchorPosition + GetHoverOffset(elapsedTicks, identity, hoverProfile);
        Arrive(npc, hoverTarget, anchorVelocity, flightProfile);
        return hoverTarget;
    }

    public static Vector2 Arrive(NPC npc, Vector2 targetPosition, in BossFlightProfile profile)
    {
        return Arrive(npc, targetPosition, Vector2.Zero, profile);
    }

    /// <summary>
    /// 以受限加速度向目标点移动，并根据距离自动减速。返回本帧实际施加的加速度。
    /// </summary>
    public static Vector2 Arrive(
        NPC npc,
        Vector2 targetPosition,
        Vector2 targetVelocity,
        in BossFlightProfile profile)
    {
        Vector2 predictedTarget = targetPosition + targetVelocity * profile.TargetLeadTicks;
        Vector2 displacement = predictedTarget - npc.Center;
        float distance = displacement.Length();

        float arrivalProgress = SmoothStep(MathHelper.Clamp(distance / profile.ArrivalRadius, 0f, 1f));
        Vector2 desiredVelocity = distance > Epsilon
            ? displacement * (profile.MaxSpeed * arrivalProgress / distance)
            : Vector2.Zero;

        Vector2 velocityDelta = desiredVelocity - npc.velocity;
        float currentSpeed = npc.velocity.Length();
        float desiredSpeed = desiredVelocity.Length();
        bool reversing = desiredSpeed > Epsilon && Vector2.Dot(npc.velocity, desiredVelocity) < 0f;

        float accelerationLimit = reversing
            ? profile.TurningAcceleration
            : desiredSpeed + Epsilon < currentSpeed
                ? profile.Braking
                : profile.Acceleration;

        Vector2 appliedAcceleration = PhysicsMotion2D.ClampMagnitude(velocityDelta, accelerationLimit);
        npc.velocity += appliedAcceleration;

        ApplyLateralGrip(npc, desiredVelocity, profile.LateralGrip);
        npc.velocity = ClampLength(npc.velocity, profile.MaxSpeed);
        return appliedAcceleration;
    }

    /// <summary>
    /// 施加一次保留部分原速度的冲刺。保留惯性可使转向冲刺呈现可读的弧线，而非瞬间折角。
    /// </summary>
    public static void LaunchDash(
        NPC npc,
        Vector2 direction,
        float speed,
        float inheritedVelocityRatio = 0.15f,
        float maximumSpeedRatio = 1.10f)
    {
        Vector2 forward = direction.SafeNormalize(Vector2.UnitX);
        float clampedSpeed = Math.Max(0f, speed);
        float inertiaRatio = Math.Clamp(inheritedVelocityRatio, 0f, 1f);
        float maximumSpeed = clampedSpeed * Math.Max(1f, maximumSpeedRatio);
        npc.velocity = PhysicsMotion2D.ClampMagnitude(forward * clampedSpeed + npc.velocity * inertiaRatio, maximumSpeed);
    }

    /// <summary>
    /// 在冲刺过程中以有限转向力维持方向，不会每帧强制覆盖现有速度。
    /// </summary>
    public static Vector2 MaintainDash(
        NPC npc,
        Vector2 direction,
        float targetSpeed,
        float steeringAcceleration,
        float drag = 1f)
    {
        Vector2 desiredVelocity = direction.SafeNormalize(Vector2.UnitX) * Math.Max(0f, targetSpeed);
        Vector2 acceleration = PhysicsMotion2D.ClampMagnitude(desiredVelocity - npc.velocity, Math.Max(0f, steeringAcceleration));
        npc.velocity += acceleration;
        npc.velocity *= Math.Clamp(drag, 0f, 1f);
        return acceleration;
    }

    /// <summary>
    /// 以线性制动力和比例阻力平滑释放惯性。
    /// </summary>
    public static void Brake(NPC npc, float braking, float drag = 1f)
    {
        float speed = npc.velocity.Length();
        if (speed <= Epsilon)
        {
            npc.velocity = Vector2.Zero;
            return;
        }

        float nextSpeed = Math.Max(0f, speed - Math.Max(0f, braking));
        nextSpeed *= Math.Clamp(drag, 0f, 1f);
        npc.velocity *= nextSpeed / speed;
    }

    /// <summary>
    /// 计算对匀速目标的提前拦截方向，适用于冲刺和高速投射物瞄准。
    /// </summary>
    public static Vector2 GetInterceptDirection(
        Vector2 origin,
        Vector2 targetPosition,
        Vector2 targetVelocity,
        float travelSpeed,
        float maximumLeadTicks)
    {
        float speed = Math.Max(Epsilon, travelSpeed);
        return PhysicsTrajectory2D.GetInterceptDirection(
            origin,
            targetPosition,
            targetVelocity,
            speed,
            maximumLeadTicks,
            Vector2.UnitX);
    }

    /// <summary>
    /// 根据水平速度更新轻微倾斜，并在停止后自然回正。
    /// </summary>
    public static void UpdateBank(
        NPC npc,
        float referenceSpeed,
        float maximumBankRadians,
        float response,
        float direction = 1f)
    {
        float normalizedSpeed = MathHelper.Clamp(npc.velocity.X / Math.Max(Epsilon, referenceSpeed), -1f, 1f);
        float targetRotation = normalizedSpeed * maximumBankRadians * direction;
        npc.rotation = ApproachAngle(npc.rotation, targetRotation, Math.Clamp(response, 0f, 1f));
    }

    public static float ApproachAngle(float current, float target, float response)
        => PhysicsMotion2D.ApproachAngle(current, target, response);

    private static void ApplyLateralGrip(NPC npc, Vector2 desiredVelocity, float grip)
    {
        npc.velocity = PhysicsMotion2D.RemoveLateralVelocity(npc.velocity, desiredVelocity, grip);
    }

    private static Vector2 ClampLength(Vector2 value, float maximumLength)
    {
        return PhysicsMotion2D.ClampMagnitude(value, maximumLength);
    }

    private static float SmoothStep(float value) => value * value * (3f - 2f * value);
}
