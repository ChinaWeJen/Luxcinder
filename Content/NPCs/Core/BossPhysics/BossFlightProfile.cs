using System;

namespace Luxcinder.Content.NPCs.Core.BossPhysics;

/// <summary>
/// 描述飞行 Boss 接近目标时的速度、惯性与转向特征。
/// 所有速度单位均为像素/帧，加速度单位为像素/帧²。
/// </summary>
public readonly struct BossFlightProfile
{
    public float MaxSpeed { get; }
    public float Acceleration { get; }
    public float Braking { get; }
    public float TurningAcceleration { get; }
    public float ArrivalRadius { get; }
    public float TargetLeadTicks { get; }
    public float LateralGrip { get; }

    public BossFlightProfile(
        float maxSpeed,
        float acceleration,
        float braking,
        float turningAcceleration,
        float arrivalRadius,
        float targetLeadTicks = 0f,
        float lateralGrip = 0f)
    {
        MaxSpeed = Math.Max(0f, maxSpeed);
        Acceleration = Math.Max(0f, acceleration);
        Braking = Math.Max(0f, braking);
        TurningAcceleration = Math.Max(0f, turningAcceleration);
        ArrivalRadius = Math.Max(1f, arrivalRadius);
        TargetLeadTicks = Math.Max(0f, targetLeadTicks);
        LateralGrip = Math.Clamp(lateralGrip, 0f, 1f);
    }
}

/// <summary>
/// 描述悬浮目标点的非机械式复合摆动。
/// </summary>
public readonly struct BossHoverProfile
{
    public float HorizontalAmplitude { get; }
    public float VerticalAmplitude { get; }
    public float HorizontalFrequency { get; }
    public float VerticalFrequency { get; }
    public float SecondaryMotionStrength { get; }

    public BossHoverProfile(
        float horizontalAmplitude,
        float verticalAmplitude,
        float horizontalFrequency,
        float verticalFrequency,
        float secondaryMotionStrength = 0.35f)
    {
        HorizontalAmplitude = Math.Max(0f, horizontalAmplitude);
        VerticalAmplitude = Math.Max(0f, verticalAmplitude);
        HorizontalFrequency = Math.Max(0f, horizontalFrequency);
        VerticalFrequency = Math.Max(0f, verticalFrequency);
        SecondaryMotionStrength = Math.Clamp(secondaryMotionStrength, 0f, 1f);
    }
}
