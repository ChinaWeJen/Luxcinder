using System;
using System.IO;
using Microsoft.Xna.Framework;

namespace Luxcinder.Core.Physics;

/// <summary>Bounded head-path history sampled by arc length, for articulated bodies and trailing attachments.</summary>
public sealed class PhysicsDistanceTrail2D
{
    private readonly Vector2[] _points;
    private readonly bool[] _dangerous;
    private readonly float _minimumRecordDistance;
    private int _newest;
    private int _count;

    public PhysicsDistanceTrail2D(int capacity = 256, float minimumRecordDistance = 0.5f)
    {
        if (capacity < 2 || capacity > 1024)
            throw new ArgumentOutOfRangeException(nameof(capacity));
        if (!float.IsFinite(minimumRecordDistance) || minimumRecordDistance <= 0f)
            throw new ArgumentOutOfRangeException(nameof(minimumRecordDistance));
        _minimumRecordDistance = minimumRecordDistance;
        _points = new Vector2[capacity];
        _dangerous = new bool[capacity];
    }

    public void Reset(Vector2 head, Vector2 forward, float initialLength)
    {
        if (!PhysicsMotion2D.IsFinite(head) || !PhysicsMotion2D.IsFinite(forward)
            || !float.IsFinite(initialLength) || initialLength <= 0f)
            throw new ArgumentOutOfRangeException(nameof(head));
        forward = forward.LengthSquared() > 1e-6f ? Vector2.Normalize(forward) : Vector2.UnitY;
        Vector2 tail = head - forward * initialLength;
        if (!PhysicsMotion2D.IsFinite(tail))
            throw new ArgumentOutOfRangeException(nameof(initialLength));
        _newest = 0;
        _count = 2;
        _points[0] = head;
        _points[1] = tail;
        Array.Clear(_dangerous);
    }

    public void Record(Vector2 head, bool dangerous = false)
    {
        if (!PhysicsMotion2D.IsFinite(head))
            throw new ArgumentOutOfRangeException(nameof(head));
        if (_count == 0)
            throw new InvalidOperationException("Reset the trail before recording motion.");
        if (Vector2.DistanceSquared(head, _points[_newest]) < _minimumRecordDistance * _minimumRecordDistance)
            return;
        _newest = (_newest + _points.Length - 1) % _points.Length;
        _points[_newest] = head;
        _dangerous[_newest] = dangerous;
        _count = Math.Min(_count + 1, _points.Length);
    }

    public Vector2 Sample(float distance, out Vector2 forward)
        => Sample(distance, out forward, out _);

    /// <summary>dangerous belongs to the traveled path edge, so contact windows follow the body by distance.</summary>
    public Vector2 Sample(float distance, out Vector2 forward, out bool dangerous)
    {
        if (_count < 2)
            throw new InvalidOperationException("Reset the trail before sampling motion.");
        if (!float.IsFinite(distance) || distance < 0f)
            throw new ArgumentOutOfRangeException(nameof(distance));
        forward = Vector2.UnitY;
        dangerous = false;
        Vector2 current = Point(0);
        for (int i = 1; i < _count; i++)
        {
            Vector2 older = Point(i);
            Vector2 delta = current - older;
            float length = delta.Length();
            if (length > 1e-5f)
            {
                forward = delta / length;
                if (distance <= length)
                {
                    dangerous = _dangerous[(_newest + i - 1) % _points.Length];
                    return current - forward * distance;
                }
                distance -= length;
            }
            current = older;
        }
        return current - forward * distance;
    }

    public void WriteSnapshot(BinaryWriter writer, float maximumDistance = float.PositiveInfinity)
    {
        if (float.IsNaN(maximumDistance) || maximumDistance <= 0f)
            throw new ArgumentOutOfRangeException(nameof(maximumDistance));
        int count = _count;
        if (float.IsFinite(maximumDistance))
        {
            float distance = 0f;
            count = Math.Min(2, _count);
            for (int i = 1; i < _count; i++)
            {
                distance += Vector2.Distance(Point(i - 1), Point(i));
                count = i + 1;
                if (distance >= maximumDistance)
                    break;
            }
        }
        writer.Write((ushort)count);
        for (int i = 0; i < count; i++)
        {
            Vector2 point = Point(i);
            writer.Write(point.X);
            writer.Write(point.Y);
            writer.Write(_dangerous[(_newest + i) % _points.Length]);
        }
    }

    public void ReadSnapshot(BinaryReader reader)
    {
        int count = reader.ReadUInt16();
        if (count < 2 || count > _points.Length)
            throw new InvalidDataException("Invalid articulated-body trail count.");
        var received = new Vector2[count];
        var dangerous = new bool[count];
        for (int i = 0; i < count; i++)
        {
            received[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            dangerous[i] = reader.ReadBoolean();
            if (!PhysicsMotion2D.IsFinite(received[i]))
                throw new InvalidDataException("Articulated-body trail contains a non-finite point.");
        }
        Array.Copy(received, _points, count);
        Array.Copy(dangerous, _dangerous, count);
        _count = count;
        _newest = 0;
    }

    private Vector2 Point(int index) => _points[(_newest + index) % _points.Length];
}
