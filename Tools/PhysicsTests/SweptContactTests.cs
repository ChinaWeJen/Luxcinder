using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace Luxcinder.Physics.Tests;

public sealed class SweptContactTests
{
    [Fact]
    public void FastHeadCannotSkipAPlayerBetweenFrames()
    {
        Assert.True(PhysicsSweep2D.IntersectsAabb(new Vector2(0f, 0f), new Vector2(46f, 0f),
            new Vector2(16f, 15f), new Rectangle(20, -5, 4, 10)));
        Assert.False(PhysicsSweep2D.IntersectsAabb(new Vector2(0f, 0f), new Vector2(46f, 0f),
            new Vector2(16f, 15f), new Rectangle(20, 20, 4, 10)));
    }

    [Fact]
    public void DiagonalContactRejectsEmptyCornersOfTheBroadBounds()
    {
        Assert.False(PhysicsSweep2D.IntersectsAabb(Vector2.Zero, new Vector2(100f, 100f),
            new Vector2(4f, 4f), new Rectangle(80, 0, 5, 5)));
        Assert.True(PhysicsSweep2D.IntersectsAabb(Vector2.Zero, new Vector2(100f, 100f),
            new Vector2(4f, 4f), new Rectangle(48, 48, 5, 5)));
    }

    [Fact]
    public void StationaryBodyAndInvalidGeometryHaveDefinedContact()
    {
        Assert.True(PhysicsSweep2D.IntersectsAabb(Vector2.Zero, Vector2.Zero, new Vector2(16f), new Rectangle(-2, -2, 4, 4)));
        Assert.False(PhysicsSweep2D.IntersectsAabb(Vector2.Zero, Vector2.Zero, new Vector2(16f), Rectangle.Empty));
        Assert.False(PhysicsSweep2D.IntersectsAabb(new Vector2(float.NaN), Vector2.One, Vector2.One, new Rectangle(0, 0, 5, 5)));
    }

    [Fact]
    public void ContactFlagsTravelDownTheBodyAndSurviveSnapshot()
    {
        var trail = new PhysicsDistanceTrail2D();
        trail.Reset(Vector2.Zero, Vector2.UnitX, 600f);
        trail.Record(new Vector2(40f, 0f), dangerous: true);
        trail.Record(new Vector2(80f, 0f), dangerous: true);
        trail.Record(new Vector2(100f, 0f), dangerous: false);
        trail.Sample(5f, out _, out bool head);
        trail.Sample(35f, out _, out bool body);
        trail.Sample(110f, out _, out bool tail);
        Assert.False(head);
        Assert.True(body);
        Assert.False(tail);
        using var data = new MemoryStream();
        trail.WriteSnapshot(new BinaryWriter(data), 100f);
        data.Position = 0;
        var client = new PhysicsDistanceTrail2D();
        client.ReadSnapshot(new BinaryReader(data));
        for (int i = 0; i < 100; i++)
        {
            Assert.Equal(trail.Sample(i, out _, out bool a), client.Sample(i, out _, out bool b));
            Assert.Equal(a, b);
        }
        client.Reset(Vector2.Zero, Vector2.UnitX, 600f);
        client.Sample(30f, out _, out bool afterReset);
        Assert.False(afterReset);
    }
}
