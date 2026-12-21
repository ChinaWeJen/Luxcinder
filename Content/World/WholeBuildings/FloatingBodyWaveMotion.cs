using Luxcinder.Core.Physics;

namespace Luxcinder.Content.World.WholeBuildings;

// 漂浮体：全体式建筑和系泊漂浮物体共用波面采样与姿态更新。
internal sealed class FloatingBodyWaveMotion(float translationFrequency, float translationDamping, float rollFrequency, float rollDamping)
{
    private readonly DampedSpring2D _translation = new(translationFrequency, translationDamping, Vector2.Zero);
    private readonly DampedSpring2D _roll = new(rollFrequency, rollDamping, Vector2.Zero);

    internal BuildingPose Advance(Vector2 pivot, Vector3 target)
    {
        const float Step = 1f / 60f;
        Vector2 offset = _translation.Update(new Vector2(target.X, target.Y), Step);
        float angle = _roll.Update(new Vector2(target.Z, 0f), Step).X;
        return new BuildingPose(pivot, offset, angle);
    }

    internal void Reset(BuildingPose pose)
    {
        _translation.Reset(pose.Offset);
        _roll.Reset(new Vector2(pose.Angle, 0f));
    }

    internal void EnterWater(float speed, float massPerWidth)
    {
        float speedChange = Math.Clamp(speed * (7f + massPerWidth * .72f), 0f, 160f);
        _translation.AddVelocityImpulse(new Vector2(0f, speedChange));
    }

    internal static Vector3 WaveTarget(float center, float span, Vector3 phases, Func<float, Vector3, float> lift)
    {
        // Average three stations per side. A long building bridges several short crests at once.
        float left = Sample(center - span * .38f) * .55f + Sample(center - span * .23f) * .30f + Sample(center - span * .08f) * .15f;
        float right = Sample(center + span * .38f) * .55f + Sample(center + span * .23f) * .30f + Sample(center + span * .08f) * .15f;
        float roll = Math.Clamp(MathF.Atan2(left - right, span * .58f), -.082f, .082f);
        return new Vector3(Math.Clamp(-50f * roll, -5f, 5f), -(left + right) * .5f, roll);

        float Sample(float x) => lift(x, phases) + 2.6f * MathF.Sin(x * .0039f + phases.Y + 1.1f);
    }
}
