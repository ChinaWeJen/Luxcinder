using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Common.Graphics.NightmareNebula;

internal readonly record struct NebulaInteractor(Vector2 Previous, Vector2 Position, float Radius = 10f);
internal readonly record struct NebulaRay(Vector2 Origin, Vector2 Direction, float Length, float Width, float Strength, float Light = 0f);

/// <summary>Local atmospheric transport, in tiles. Closed faces conserve density during advection;
/// slow ambient replenishment maintains the connected banks without respawning individual sprites.</summary>
internal sealed class NebulaFlowField
{
    internal const float ArenaWidth = 200f, ArenaHeight = 104f;
    internal int Width { get; }
    internal int Height { get; }
    internal float Time { get; private set; }
    internal int Revision { get; private set; }
    private readonly float _dx, _dy;
    private readonly bool[] _open;
    private float[] _density, _next;
    private readonly float[] _u, _v, _pushX, _pushY, _occupied, _visibility, _rayTarget;
    private readonly float[] _beamLight, _beamTarget;
    internal bool HasBeamLight { get; private set; }
    private readonly float[] _noise = new float[64 * 64];

    internal NebulaFlowField(int width, int height, int seed, Func<float, float, bool> accessible)
    {
        Width = Math.Clamp(width, 32, 256);
        Height = Math.Clamp(height, 20, 144);
        _dx = ArenaWidth / Width;
        _dy = ArenaHeight / Height;
        int count = Width * Height;
        _density = new float[count];
        _next = new float[count];
        _open = new bool[count];
        _u = new float[count];
        _v = new float[count];
        _pushX = new float[count];
        _pushY = new float[count];
        _occupied = new float[count];
        _visibility = new float[count];
        _rayTarget = new float[count];
        _beamLight = new float[count];
        _beamTarget = new float[count];
        uint random = unchecked((uint)seed);
        for (int i = 0; i < _noise.Length; i++)
        { random = random * 1664525u + 1013904223u; _noise[i] = (random >> 8) / 16777215f; }
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                Vector2 p = CellPosition(x, y);
                _open[i] = accessible(p.X, p.Y);
                _density[i] = _open[i] ? Ambient(p.X, p.Y) : 0;
                _visibility[i] = 1f;
            }
    }

    internal Vector2 CellPosition(int x, int y) => new((x + .5f) * _dx, (y + .5f) * _dy);
    internal bool IsOpen(int x, int y) => _open[y * Width + x];
    internal float DensityAt(int x, int y) => _density[y * Width + x];
    internal float VisibilityAt(int x, int y) => _visibility[y * Width + x];

    internal float Sample(Vector2 position) => Sample(position, _density);
    internal float SampleBeamLight(Vector2 position) => Sample(position, _beamLight);

    private float Sample(Vector2 position, float[] values)
    {
        float x = Math.Clamp(position.X / _dx - .5f, 0, Width - 1.001f);
        float y = Math.Clamp(position.Y / _dy - .5f, 0, Height - 1.001f);
        int ix = (int)x, iy = (int)y;
        float fx = x - ix, fy = y - iy;
        int i = iy * Width + ix;
        return MathHelper.Lerp(MathHelper.Lerp(values[i], values[i + 1], fx),
            MathHelper.Lerp(values[i + Width], values[i + Width + 1], fx), fy);
    }

    internal void Inherit(NebulaFlowField previous)
    {
        Time = previous.Time;
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                if (IsOpen(x, y))
                {
                    int i = y * Width + x;
                    Vector2 position = CellPosition(x, y);
                    _density[i] = previous.Sample(position);
                    _visibility[i] = previous.Sample(position, previous._visibility);
                    _beamLight[i] = previous.SampleBeamLight(position);
                    HasBeamLight |= _beamLight[i] > 0;
                }
            }
    }

    internal void Step(float dt, ReadOnlySpan<NebulaInteractor> players, ReadOnlySpan<NebulaRay> rays,
        bool replenish = true, bool ambientWind = true)
    {
        if (!float.IsFinite(dt) || dt <= 0 || dt > 1f / 30f + .00001f)
            throw new ArgumentOutOfRangeException(nameof(dt), "Use fixed substeps of at most 1/30 second.");
        Time += dt;
        Array.Clear(_pushX);
        Array.Clear(_pushY);
        Array.Clear(_occupied);
        Array.Fill(_rayTarget, 1f);
        Array.Clear(_beamTarget);
        foreach (NebulaInteractor player in players)
            AddPlayer(player, dt);
        foreach (NebulaRay ray in rays)
            AddRay(ray);
        float speedLimit = Math.Min(11f, .85f / (dt * (1f / _dx + 1f / _dy)));
        float inertia = 1f - MathF.Exp(-dt * 3.8f), visibilityRate = 1f - MathF.Exp(-dt * 7f);
        float lightRise = 1f - MathF.Exp(-dt * 26f), lightFall = 1f - MathF.Exp(-dt * 12f);
        HasBeamLight = false;
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                if (!_open[i])
                    continue;
                Vector2 p = CellPosition(x, y);
                float windX = 0, windY = 0;
                if (ambientWind)
                {
                    float a = Noise(p.X / 35f + Time * .004f, p.Y / 31f - Time * .003f);
                    float b = Noise(p.X / 35f + Time * .004f, p.Y / 31f - Time * .003f + .13f);
                    float c = Noise(p.X / 35f + Time * .004f + .13f, p.Y / 31f - Time * .003f);
                    windX = .28f + (b - a) * 4.5f + MathF.Sin(p.Y * .045f + Time * .035f) * .35f;
                    windY = -(c - a) * 4.5f + MathF.Cos(p.X * .04f - Time * .03f) * .18f;
                }
                _u[i] += (Math.Clamp(windX + _pushX[i], -speedLimit, speedLimit) - _u[i]) * inertia;
                _v[i] += (Math.Clamp(windY + _pushY[i], -speedLimit, speedLimit) - _v[i]) * inertia;
                _visibility[i] += (_rayTarget[i] - _visibility[i]) * visibilityRate;
                float light = MathHelper.Lerp(_beamLight[i], _beamTarget[i], _beamTarget[i] > _beamLight[i] ? lightRise : lightFall);
                _beamLight[i] = light >= 1f / 255f ? light : 0f;
                HasBeamLight |= _beamLight[i] > 0;
            }
        // Compute each face flux once with equal/opposite changes on its neighbours.
        // The timestep/cell-size/velocity bounds keep outgoing fractions below one.
        Array.Copy(_density, _next, _density.Length);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                if (!_open[i])
                    continue;
                if (x + 1 < Width && _open[i + 1])
                    Transfer(i, i + 1, (_u[i] + _u[i + 1]) * .5f * dt / _dx);
                if (y + 1 < Height && _open[i + Width])
                    Transfer(i, i + Width, (_v[i] + _v[i + Width]) * .5f * dt / _dy);
            }
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                if (!_open[i])
                    continue;
                float value = _next[i];
                if (replenish)
                {
                    Vector2 p = CellPosition(x, y);
                    float target = Ambient(p.X, p.Y) * (1f - _occupied[i]);
                    value += (target - value) * dt * .24f;
                }
                _next[i] = Math.Max(0f, value);
            }
        (_density, _next) = (_next, _density);
        Revision++;
    }

    private void Transfer(int a, int b, float fraction)
    {
        float flux = fraction * (fraction >= 0 ? _density[a] : _density[b]);
        _next[a] -= flux;
        _next[b] += flux;
    }

    private void AddPlayer(NebulaInteractor player, float dt)
    {
        Vector2 previous = player.Previous, position = player.Position;
        if (!Finite(position) || !Finite(previous))
            return;
        // Teleports create a local disturbance, never a corridor across the entire arena.
        if (Vector2.DistanceSquared(previous, position) > 35f * 35f)
            previous = position;
        float radius = Math.Clamp(player.Radius, 6f, 14f);
        float extent = radius * 1.3f;
        float phase = Noise(position.X / 19f, position.Y / 17f) * MathHelper.TwoPi;
        Vector2 velocity = (position - previous) / dt;
        if (velocity.LengthSquared() > 120f * 120f)
            velocity = Vector2.Normalize(velocity) * 120f;
        Vector2 delta = position - previous;
        float lengthSquared = delta.LengthSquared();
        int left = Math.Clamp((int)((Math.Min(previous.X, position.X) - extent) / _dx), 0, Width - 1);
        int right = Math.Clamp((int)((Math.Max(previous.X, position.X) + extent) / _dx) + 1, 0, Width - 1);
        int top = Math.Clamp((int)((Math.Min(previous.Y, position.Y) - extent) / _dy), 0, Height - 1);
        int bottom = Math.Clamp((int)((Math.Max(previous.Y, position.Y) + extent) / _dy) + 1, 0, Height - 1);
        for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                int i = y * Width + x;
                if (!_open[i])
                    continue;
                Vector2 p = CellPosition(x, y);
                float t = lengthSquared > .0001f ? Math.Clamp(Vector2.Dot(p - previous, delta) / lengthSquared, 0, 1) : 0;
                Vector2 offset = p - Vector2.Lerp(previous, position, t);
                float distance = offset.Length();
                float angle = MathF.Atan2(offset.Y, offset.X);
                float rolledRadius = radius * (.9f + .13f * MathF.Sin(angle * 3f + phase + Time * .24f)
                    + .07f * MathF.Sin(angle * 5f - phase - Time * .19f));
                float metricDistance = new Vector2(offset.X * .96f, offset.Y * .87f).Length();
                float strength = Smooth((rolledRadius - metricDistance) / Math.Max(1f, rolledRadius - 2f));
                if (strength <= 0)
                    continue;
                Vector2 direction = offset / Math.Max(.8f, distance);
                // A small tangential component rolls the edge instead of forming a circular cut-out.
                Vector2 curl = new(-direction.Y, direction.X);
                float turn = MathF.Sin(p.X * .35f + p.Y * .28f + Time * .42f) * 2.2f;
                float force = strength * strength;
                _pushX[i] += (direction.X * 9f + velocity.X * .055f + curl.X * turn) * force;
                _pushY[i] += (direction.Y * 9f + velocity.Y * .055f + curl.Y * turn) * force;
                _occupied[i] = Math.Max(_occupied[i], Smooth((4.5f - metricDistance) / 3f));
            }
    }

    private void AddRay(NebulaRay ray)
    {
        if (!Finite(ray.Origin) || !Finite(ray.Direction) || !float.IsFinite(ray.Length) || ray.Length <= 0 ||
            !float.IsFinite(ray.Width) || !float.IsFinite(ray.Strength) || !float.IsFinite(ray.Light))
            return;
        Vector2 dir = ray.Direction;
        float magnitude = dir.Length();
        if (!float.IsFinite(magnitude) || magnitude < .001f)
            return;
        dir /= magnitude;
        float begin = 0, end = Math.Min(ray.Length, 500f);
        if (!Clip(ray.Origin.X, dir.X, ArenaWidth, ref begin, ref end) ||
            !Clip(ray.Origin.Y, dir.Y, ArenaHeight, ref begin, ref end))
            return;
        float radius = Math.Clamp(ray.Width, 2f, 6f), strength = Math.Clamp(ray.Strength, 0, 1);
        float light = Math.Clamp(ray.Light, 0f, 1f);
        float reach = light > 0f ? radius * 2.8f : radius;
        Vector2 start = ray.Origin + dir * begin, stop = ray.Origin + dir * end;
        int x0 = Math.Max(0, (int)MathF.Floor((Math.Min(start.X, stop.X) - reach) / _dx));
        int y0 = Math.Max(0, (int)MathF.Floor((Math.Min(start.Y, stop.Y) - reach) / _dy));
        int x1 = Math.Min(Width - 1, (int)MathF.Floor((Math.Max(start.X, stop.X) + reach) / _dx));
        int y1 = Math.Min(Height - 1, (int)MathF.Floor((Math.Max(start.Y, stop.Y) + reach) / _dy));
        // The laser opens a narrow channel while lighting a wider mass of fog around it.
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int i = y * Width + x;
                if (!_open[i])
                    continue;
                Vector2 offset = CellPosition(x, y) - start;
                float along = Math.Clamp(Vector2.Dot(offset, dir), 0f, end - begin);
                float distanceSquared = (offset - dir * along).LengthSquared();
                if (distanceSquared >= reach * reach)
                    continue;
                float distance = MathF.Sqrt(distanceSquared);
                float visibility = 1f - .83f * strength * Smooth(1f - distance / radius);
                _rayTarget[i] = Math.Min(_rayTarget[i], visibility);
                _beamTarget[i] = Math.Max(_beamTarget[i], light * Smooth(1f - distance / reach));
            }
    }

    private static bool Clip(float origin, float direction, float extent, ref float begin, ref float end)
    {
        if (Math.Abs(direction) < .0001f)
            return origin >= 0 && origin <= extent;
        float a = -origin / direction, b = (extent - origin) / direction;
        if (a > b)
            (a, b) = (b, a);
        begin = Math.Max(begin, a);
        end = Math.Min(end, b);
        return end >= begin;
    }

    private float Ambient(float x, float y)
    {
        float warp = Noise(x / 41f + 9f + Time * .004f, y / 38f + 5f);
        float n = Noise(x / 32f + warp * 1.2f - Time * .005f, y / 28f + warp * .8f + Time * .003f);
        float ribbon = MathF.Sin(x * .032f + MathF.Sin(y * .055f + Time * .017f) * 1.5f + n * 2f);
        float banks = Smooth((n - .29f) * 2.8f);
        float density = .07f + banks * .78f + Smooth((ribbon + .5f) * .8f) * .24f;
        density *= .56f + .44f * Smooth((y - 2f) / 25f);
        return density + Smooth((y - 80f) / 23f) * .16f;
    }

    private float Noise(float x, float y)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float fx = Smooth(x - ix), fy = Smooth(y - iy);
        int a = (iy & 63) * 64 + (ix & 63), b = (iy & 63) * 64 + ((ix + 1) & 63);
        int c = ((iy + 1) & 63) * 64 + (ix & 63), d = ((iy + 1) & 63) * 64 + ((ix + 1) & 63);
        return MathHelper.Lerp(MathHelper.Lerp(_noise[a], _noise[b], fx), MathHelper.Lerp(_noise[c], _noise[d], fx), fy);
    }
    private static bool Finite(Vector2 p) => float.IsFinite(p.X) && float.IsFinite(p.Y);
    private static float Smooth(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
}
