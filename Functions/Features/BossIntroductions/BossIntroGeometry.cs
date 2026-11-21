using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Functions.Features.BossIntroductions;

[StructLayout(LayoutKind.Sequential)]
internal readonly struct BossIntroVertex : IVertexType
{
    internal readonly Vector2 Position;
    internal readonly Vector4 Meta;
    internal readonly Vector2 Flex;
    internal static readonly VertexDeclaration Declaration = new(
        new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.Position, 0),
        new VertexElement(8, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0),
        new VertexElement(24, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 1));
    VertexDeclaration IVertexType.VertexDeclaration => Declaration;
    internal BossIntroVertex(Vector2 position, float progress, float order, float lateral, float kind, Vector2 normal)
    { Position = position; Meta = new(progress, order, lateral, kind); Flex = normal; }
}

/// <summary>Continuous swept domains, with no perimeter extrusion or attached triangle teeth.</summary>
internal sealed class BossIntroGeometry
{
    internal readonly BossIntroVertex[] Vertices = new BossIntroVertex[14000];
    internal int Count { get; private set; }
    internal int Revision { get; private set; }
    private Vector2 _size;
    private float _plateWidth, _titleShift;

    internal void Configure(Vector2 size, float plateWidth, float titleShift)
    {
        if (_size == size && _plateWidth == plateWidth && _titleShift == titleShift) return;
        _size = size; _plateWidth = plateWidth; _titleShift = titleShift; Revision++; Count = 0;
        float aspect = size.X / size.Y;
        var right = new Path(aspect,
            [new(1.045f, 1.06f), new(1.005f, .84f), new(.93f, .62f), new(.83f, .68f)],
            [new(.83f, .68f), new(.745f, .73f), new(.78f, .96f), new(.74f, 1.12f)]);
        var left = new Path(aspect,
            [new(-.04f, 1.04f), new(.02f, .99f), new(.16f, .84f), new(.09f, .64f)],
            [new(.09f, .64f), new(.03f, .48f), new(-.04f, .34f), new(.035f, .235f)],
            [new(.035f, .235f), new(.14f, .10f), new(.32f, .20f), new(.48f, -.09f)]);
        // Far translucent wake, dense ribbon, traveling tip and a single asymmetric follower.
        Ribbon(right, false, 0, .205f, 140); Ribbon(left, true, 1, .235f, 230);
        Ribbon(right, false, 2, .045f, 140); Ribbon(left, true, 3, .052f, 230);
        Canopy(8, .180f, 92);
        Canopy(9, .068f, 92);
        Ribbon(right, false, 4, .115f, 140); Ribbon(left, true, 5, .130f, 230);
        Ribbon(right, false, 6, .145f, 140); Ribbon(left, true, 7, .160f, 230);
    }

    private Vector2 Shift(Vector2 p)
    {
        p.Y += _titleShift * (1 - BossIntroTimeline.Smooth(.18f, .42f, p.Y));
        return p;
    }

    private void Ribbon(Path path, bool left, int kind, float radius, int steps)
    {
        BossIntroVertex lastA = default, lastB = default;
        for (int i = 0; i <= steps; i++)
        {
            float s = i / (float)steps;
            Vector2 p = path.At(s), previous = path.At(s - .001f), next = path.At(s + .001f);
            if (left) { p = Shift(p); previous = Shift(previous); next = Shift(next); }
            Vector2 tangent = (next - previous) * new Vector2(_size.X / _size.Y, 1);
            tangent /= Math.Max(.00001f, tangent.Length());
            Vector2 normal = new(-tangent.Y * _size.Y / _size.X, tangent.X);
            float order = left ? MathHelper.Lerp(.28f, 1f, s) : .23f * s;
            BossIntroVertex a = new(p - normal * radius, s, order, -1, kind, normal);
            BossIntroVertex b = new(p + normal * radius, s, order, 1, kind, normal);
            if (i > 0) Quad(lastA, a, b, lastB);
            lastA = a; lastB = b;
        }
    }

    private void Canopy(int kind, float radius, int steps)
    {
        BossIntroVertex lastA = default, lastB = default;
        float end = Math.Max(.36f, _plateWidth + .12f);
        for (int i = 0; i <= steps; i++)
        {
            float s = i / (float)steps;
            float x = MathHelper.Lerp(-.11f, end, s);
            float y = _titleShift + .085f - .085f * s * s + .018f * MathF.Sin(s * 4);
            if (kind == 9) y += .015f - s * .075f;
            BossIntroVertex a = new(new(x, y - radius), s, .79f + s * .205f, -1, kind, Vector2.UnitY);
            BossIntroVertex b = new(new(x, y + radius), s, .79f + s * .205f, 1, kind, Vector2.UnitY);
            if (i > 0) Quad(lastA, a, b, lastB);
            lastA = a; lastB = b;
        }
    }

    private void Quad(BossIntroVertex a, BossIntroVertex b, BossIntroVertex c, BossIntroVertex d)
    { Vertices[Count++] = a; Vertices[Count++] = b; Vertices[Count++] = c; Vertices[Count++] = a; Vertices[Count++] = c; Vertices[Count++] = d; }

    private sealed class Path
    {
        private readonly (Vector2 Point, float Length)[] _samples;
        private readonly float _length;
        internal Path(float aspect, params Vector2[][] curves)
        {
            var samples = new List<(Vector2, float)>(); Vector2? last = null; float length = 0;
            foreach (var curve in curves)
                for (int i = 0; i <= 120; i++)
                {
                    float t = i / 120f, s = 1 - t;
                    Vector2 p = curve[0] * s * s * s + curve[1] * 3 * s * s * t
                        + curve[2] * 3 * s * t * t + curve[3] * t * t * t;
                    if (last is Vector2 previous) length += ((p - previous) * new Vector2(aspect, 1)).Length();
                    samples.Add((p, length)); last = p;
                }
            _samples = samples.ToArray(); _length = length;
        }
        internal Vector2 At(float s)
        {
            float wanted = Math.Clamp(s, 0, 1) * _length; int low = 0, high = _samples.Length - 1;
            while (low < high) { int mid = (low + high) / 2; if (_samples[mid].Length < wanted) low = mid + 1; else high = mid; }
            if (low == 0) return _samples[0].Point;
            var a = _samples[low - 1]; var b = _samples[low];
            return Vector2.Lerp(a.Point, b.Point, (wanted - a.Length) / Math.Max(.000001f, b.Length - a.Length));
        }
    }
}
