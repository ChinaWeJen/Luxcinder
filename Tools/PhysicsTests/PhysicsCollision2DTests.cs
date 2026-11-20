using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace Luxcinder.Physics.Tests;

public sealed class PhysicsCollision2DTests
{
    [Fact]
    public void SweptAabbCannotSkipAThinWallAndReflectsForRemainingTime()
    {
        PhysicsCollisionResult2D result = PhysicsCollision2D.MoveAabb(
            Vector2.Zero,
            new Vector2(100f, 0f),
            new Vector2(2f, 2f),
            1f,
            restitution: 0.5f,
            surfaceFriction: 0f,
            StopAtWall);

        Assert.True(result.HitX);
        Assert.False(result.HitY);
        Assert.True(result.Completed);
        Assert.InRange(result.Position.X, 0f, 49f);
        Assert.Equal(-50f, result.Velocity.X, 3);
        Assert.True(result.Substeps > 1);
    }

    [Fact]
    public void CornerCollisionReportsBothAxesAndReflectsBothComponents()
    {
        PhysicsCollisionResult2D result = PhysicsCollision2D.MoveAabb(
            Vector2.Zero,
            new Vector2(100f, 80f),
            new Vector2(2f, 2f),
            1f,
            restitution: 1f,
            surfaceFriction: 0f,
            StopAtCorner);

        Assert.True(result.HitX);
        Assert.True(result.HitY);
        Assert.True(result.Velocity.X < 0f);
        Assert.True(result.Velocity.Y < 0f);
    }

    [Fact]
    public void DiagonalFreeMotionDoesNotTurnFloatRoundingIntoAContact()
    {
        Vector2 initialVelocity = new(100f, 80f);
        PhysicsCollisionResult2D result = PhysicsCollision2D.MoveAabb(
            Vector2.Zero,
            initialVelocity,
            new Vector2(2f, 2f),
            1f,
            restitution: 1f,
            surfaceFriction: 0f,
            AllowAll);

        Assert.False(result.HitX);
        Assert.False(result.HitY);
        Assert.Equal(initialVelocity, result.Velocity);
        Assert.True(Vector2.Distance(initialVelocity, result.Position) < 0.0001f);
    }

    [Fact]
    public void SubstepLimitIsReportedAndUnsimulatedTimeIsPreserved()
    {
        PhysicsCollisionResult2D result = PhysicsCollision2D.MoveAabb(
            Vector2.Zero,
            new Vector2(100f, 0f),
            Vector2.One,
            1f,
            restitution: 0f,
            surfaceFriction: 0f,
            AllowAll,
            maximumStepDistance: 1f,
            maximumSubsteps: 2);

        Assert.False(result.Completed);
        Assert.Equal(2, result.Substeps);
        Assert.Equal(0.98f, result.RemainingTicks, 3);
        Assert.Equal(2f, result.Position.X, 3);
    }

    [Fact]
    public void CollisionQueryCannotMoveBodyFartherOrOppositeTheRequestedPath()
    {
        PhysicsCollisionResult2D result = PhysicsCollision2D.MoveAabb(
            Vector2.Zero,
            Vector2.UnitX,
            Vector2.One,
            1f,
            restitution: 0f,
            surfaceFriction: 0f,
            (_, _, _, _) => new Vector2(-100f, 100f));

        Assert.Equal(Vector2.Zero, result.Position);
        Assert.Equal(Vector2.Zero, result.Velocity);
        Assert.True(result.HitX);
        Assert.False(result.HitY);
    }

    private static Vector2 AllowAll(Vector2 topLeft, Vector2 displacement, int width, int height)
        => displacement;

    private static Vector2 StopAtWall(Vector2 topLeft, Vector2 displacement, int width, int height)
    {
        const float wallX = 50f;
        float gap = wallX - (topLeft.X + width);
        if (displacement.X > 0f && displacement.X > gap)
            return new Vector2(Math.Max(0f, gap), displacement.Y);
        return displacement;
    }

    private static Vector2 StopAtCorner(Vector2 topLeft, Vector2 displacement, int width, int height)
    {
        const float wallX = 50f;
        const float floorY = 40f;
        float allowedX = displacement.X;
        float allowedY = displacement.Y;
        float gapX = wallX - (topLeft.X + width);
        float gapY = floorY - (topLeft.Y + height);
        if (displacement.X > 0f && displacement.X > gapX)
            allowedX = Math.Max(0f, gapX);
        if (displacement.Y > 0f && displacement.Y > gapY)
            allowedY = Math.Max(0f, gapY);
        return new Vector2(allowedX, allowedY);
    }
}
