namespace Luxcinder.Content.World.WholeBuildings;

internal readonly struct BuildingPose(Vector2 pivot, Vector2 offset, float angle)
{
    private readonly Vector2 _axis = new(MathF.Cos(angle), MathF.Sin(angle));

    internal Vector2 Pivot { get; } = pivot;
    internal Vector2 Offset { get; } = offset;
    internal float Angle { get; } = angle;

    internal Vector2 ToWorld(Vector2 rest) => Pivot + offset + Rotate(rest - Pivot);

    internal Vector2 ToRest(Vector2 world) => Pivot + Unrotate(world - Pivot - offset);

    internal Vector2 Rotate(Vector2 v) => new(v.X * _axis.X - v.Y * _axis.Y, v.X * _axis.Y + v.Y * _axis.X);

    internal Vector2 Unrotate(Vector2 v) => new(v.X * _axis.X + v.Y * _axis.Y, -v.X * _axis.Y + v.Y * _axis.X);

    internal BuildingPose Rebase(Vector2 pivot) => new(pivot, Pivot + Offset - pivot, Angle);

    internal BuildingPose Interpolate(BuildingPose next, float amount) =>
        new(Pivot, Vector2.Lerp(Offset, next.Offset, amount), Angle + MathHelper.WrapAngle(next.Angle - Angle) * amount);
}
