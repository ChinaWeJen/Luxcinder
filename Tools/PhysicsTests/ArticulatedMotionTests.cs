using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace Luxcinder.Physics.Tests;

public sealed class ArticulatedMotionTests
{
    [Fact]
    public void SpatialRecordingPreservesLongBodyCoverageDuringVerySlowMotion()
    {
        var trail = new PhysicsDistanceTrail2D(512, minimumRecordDistance: 4f);
        trail.Reset(Vector2.Zero, Vector2.UnitX, 1600f);
        for (int i = 1; i <= 20000; i++) trail.Record(new Vector2(i * 0.1f, 0f));
        Vector2 point = trail.Sample(1500f, out Vector2 forward);
        Assert.InRange(point.X, 496f, 500.001f);
        Assert.Equal(Vector2.UnitX, forward);
    }

    [Fact]
    public void ArcLengthSamplingCarriesACornerDownTheBody()
    {
        var trail = new PhysicsDistanceTrail2D();
        trail.Reset(Vector2.Zero, Vector2.UnitX, 100f);
        trail.Record(new Vector2(10f, 0f));
        trail.Record(new Vector2(10f, 10f));
        Assert.Equal(new Vector2(10f, 5f), trail.Sample(5f, out Vector2 front));
        Assert.Equal(Vector2.UnitY, front);
        Assert.Equal(new Vector2(5f, 0f), trail.Sample(15f, out Vector2 back));
        Assert.Equal(Vector2.UnitX, back);
    }

    [Fact]
    public void BoundedTrailWrapsAndExtendsItsTailWithoutAllocatingPerFrame()
    {
        var trail = new PhysicsDistanceTrail2D(8);
        trail.Reset(Vector2.Zero, Vector2.UnitX, 100f);
        for (int i = 1; i <= 100; i++) trail.Record(new Vector2(i * 2f, 0f));
        Assert.Equal(new Vector2(190f, 0f), trail.Sample(10f, out _));
        Assert.Equal(new Vector2(-100f, 0f), trail.Sample(300f, out _));
    }

    [Fact]
    public void TrailSnapshotRestoresIdenticalSegmentPositionsAndRejectsInvalidCounts()
    {
        var server = new PhysicsDistanceTrail2D();
        server.Reset(Vector2.Zero, Vector2.UnitX, 600f);
        for (int i = 1; i < 90; i++) server.Record(new Vector2(i * 3f, MathF.Sin(i * 0.04f) * 70f));
        using var data = new MemoryStream();
        server.WriteSnapshot(new BinaryWriter(data));
        data.Position = 0;
        var client = new PhysicsDistanceTrail2D();
        client.ReadSnapshot(new BinaryReader(data));
        for (int i = 0; i < 26; i++)
        {
            Assert.Equal(server.Sample(i * 13.5f, out Vector2 a), client.Sample(i * 13.5f, out Vector2 b));
            Assert.Equal(a, b);
        }
        using var invalid = new MemoryStream(new byte[] { 255, 255 });
        Assert.Throws<InvalidDataException>(() => client.ReadSnapshot(new BinaryReader(invalid)));
        Assert.Equal(server.Sample(10f, out _), client.Sample(10f, out _));
    }

    [Fact]
    public void PoseSnapshotReplaysTheSameWeaponAttachmentAfterRecoil()
    {
        var server = new PhysicsPose2D(0.035f, 0.85f, 2.5f, 0f);
        server.Reset(0f, Vector2.Zero);
        server.AddImpulse(new Vector2(-0.6f, 0f), 0.018f);
        for (int i = 0; i < 6; i++) server.Update(0.2f, new Vector2(20f, 2f), bankWeight: 0.25f);
        using var data = new MemoryStream();
        server.WriteSnapshot(new BinaryWriter(data));
        data.Position = 0;
        var client = new PhysicsPose2D(0.035f, 0.85f, 2.5f, 0f);
        client.ReadSnapshot(new BinaryReader(data));
        for (int i = 0; i < 30; i++)
        {
            server.Update(0.3f, new Vector2(12f, 4f), bankWeight: 0.25f);
            client.Update(0.3f, new Vector2(12f, 4f), bankWeight: 0.25f);
            Assert.Equal(server.Rotation, client.Rotation);
            Assert.Equal(server.Offset, client.Offset);
            Assert.Equal(Vector2.One, client.Scale);
        }
    }
}
