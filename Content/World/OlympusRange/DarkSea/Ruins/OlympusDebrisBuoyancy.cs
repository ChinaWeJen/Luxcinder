using Luxcinder.Content.World.WholeBuildings;
using Terraria.Enums;

namespace Luxcinder.Content.World.OlympusRange;

internal struct OlympusDebrisBuoyancy(bool crate, Vector2 halfSize)
{
    private const float Step = 1f / 60f;
    private const float Gravity = 280f;
    private readonly Vector2 _halfSize = halfSize;
    private readonly float _drag = crate ? 2.4f : halfSize.X > 16f ? 2.8f : 4.0f;
    private readonly float _rollDrag = crate || halfSize.X > 16f ? 4.8f : 3.3f;
    private readonly float _breakerTorque = crate ? 49f : 82f * Math.Min(1f, 16f / halfSize.X);
    private readonly float _inertia = crate ? 188f : 42f * Math.Max(1f, halfSize.LengthSquared() / 128f);
    private Vector2 _velocity;
    private float _angularVelocity;

    internal static Vector2 MassOffset(bool crate, BlockType shape) => crate ? new Vector2(0f, 4f) : shape switch
    {
        BlockType.HalfBlock => new Vector2(0f, 4f),
        BlockType.SlopeDownRight => new Vector2(-8f / 3f, 8f / 3f),
        BlockType.SlopeDownLeft => new Vector2(8f / 3f, 8f / 3f),
        BlockType.SlopeUpRight => new Vector2(-8f / 3f, -8f / 3f),
        BlockType.SlopeUpLeft => new Vector2(8f / 3f, -8f / 3f),
        _ => Vector2.Zero
    };

    internal Vector3 Advance(Vector3 pose, float surface, float slope, float current, float breaking,
        float massPerWidth, BlockType shape = BlockType.Solid, Vector3 airflow = default)
    {
        // Water displaces the rotated cross-section. The force acts at the center of the submerged area.
        var (submerged, buoyancyArm) = Immersion(pose.Y - surface, pose.Z, slope, shape);
        float restingImmersion = (crate ? .24f : .49f) + Math.Clamp(massPerWidth * .054f, .02f, .27f);
        float displaced = submerged / restingImmersion;
        float wetted = Math.Min(displaced, 1f);
        float lift = Gravity * displaced;
        float relativeFlow = current + breaking * 164f - _velocity.X;
        float windExposure = (1f - .65f * wetted) * Math.Min(1f, 16f / _halfSize.X) * (crate ? .74f : 1f);
        _velocity.X += (relativeFlow * _drag * wetted - _velocity.X * .22f * (1f - wetted) + airflow.X * windExposure) * Step;
        _velocity.Y += (Gravity - lift - _velocity.Y * (1.4f + 7f * wetted) + airflow.Y * windExposure) * Step;
        _velocity = Vector2.Clamp(_velocity, new Vector2(-180f, -160f), new Vector2(180f, 620f));

        // Pressure at the breaking lip pushes the upper face over the submerged portion.
        float torque = -buoyancyArm * lift / _inertia + _breakerTorque * breaking * wetted + airflow.Z * windExposure;
        _angularVelocity += (torque - _angularVelocity * (.4f + _rollDrag * wetted)) * Step;
        _angularVelocity = Math.Clamp(_angularVelocity, -12f, 12f);
        return new Vector3(pose.X + _velocity.X * Step, pose.Y + _velocity.Y * Step,
            MathHelper.WrapAngle(pose.Z + _angularVelocity * Step));
    }

    private (float Fraction, float Arm) Immersion(float depth, float roll, float slope, BlockType shape)
    {
        Span<Vector2> outline = stackalloc Vector2[4];
        int count;
        if (shape == BlockType.Solid)
        {
            outline[0] = -_halfSize;
            outline[1] = new(_halfSize.X, -_halfSize.Y);
            outline[2] = _halfSize;
            outline[3] = new(-_halfSize.X, _halfSize.Y);
            count = 4;
        }
        else
            count = BuildingCollision.BuildPolygon(shape, new Vector2(-8f), outline);

        Vector2 mass = MassOffset(crate, shape);
        var rotation = new BuildingPose(Vector2.Zero, Vector2.Zero, roll);
        for (int i = 0; i < count; i++)
            outline[i] = rotation.Rotate(outline[i] - mass);

        float gradient = MathF.Tan(slope);
        // Clip the outline against the local water surface, then compute its area and first moment.
        Span<Vector2> wet = stackalloc Vector2[5];
        int submergedCount = 0;
        Vector2 previous = outline[count - 1];
        float previousDepth = DepthAt(previous, depth, gradient);
        for (int i = 0; i < count; i++)
        {
            Vector2 point = outline[i];
            float pointDepth = DepthAt(point, depth, gradient);
            if ((pointDepth >= 0f) != (previousDepth >= 0f))
                wet[submergedCount++] = Vector2.Lerp(previous, point, previousDepth / (previousDepth - pointDepth));
            if (pointDepth >= 0f)
                wet[submergedCount++] = point;
            previous = point;
            previousDepth = pointDepth;
        }
        if (submergedCount < 3)
            return default;

        float twiceArea = 0f;
        float moment = 0f;
        previous = wet[submergedCount - 1];
        for (int i = 0; i < submergedCount; i++)
        {
            Vector2 point = wet[i];
            float cross = previous.X * point.Y - previous.Y * point.X;
            twiceArea += cross;
            moment += (previous.X + point.X) * cross;
            previous = point;
        }
        if (twiceArea <= .001f)
            return default;

        float area = 4f * _halfSize.X * _halfSize.Y * (shape == BlockType.Solid ? 1f : .5f);
        return (Math.Clamp(twiceArea / (2f * area), 0f, 1f), moment / (3f * twiceArea));
    }

    private static float DepthAt(Vector2 vertex, float depth, float gradient) => depth + vertex.Y - gradient * vertex.X;

    internal void Hit(Vector2 normal)
    {
        float approach = Math.Min(0f, Vector2.Dot(_velocity, normal));
        _angularVelocity -= normal.X * approach * (.044f * Math.Min(1f, 8f / _halfSize.X));
        _velocity -= normal * (approach * 1.22f);
    }

    internal void EnterWater(float speed, float massPerWidth) =>
        _velocity.Y = Math.Max(_velocity.Y, Math.Min(620f, speed * (38f + massPerWidth * 2.6f)));

    internal void Stop()
    {
        _velocity = Vector2.Zero;
        _angularVelocity = 0f;
    }
}
