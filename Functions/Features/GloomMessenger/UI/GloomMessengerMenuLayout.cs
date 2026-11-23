using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Functions.Features.GloomMessenger.UI;

internal readonly struct GloomMessengerMenuLayout
{
    private static readonly Vector2[] Offsets = { new(92, 194), new(201, 122), new(248, 50) };
    private static readonly Vector2[] Column = { new(148, 170), new(148, 106), new(148, 42) };
    private readonly Vector2 _direction;
    private readonly bool _compact;

    internal GloomMessengerMenuLayout(Rectangle icon, int width, int height, bool narrowWindow = false)
    {
        Root = new Vector2(icon.Center.X, icon.Center.Y);
        _direction = new(Root.X <= width * 0.5f ? 1f : -1f, Root.Y <= height * 0.5f ? 1f : -1f);
        float roomX = Math.Max(Root.X, width - Root.X);
        float roomY = Math.Max(Root.Y, height - Root.Y);
        _compact = narrowWindow || roomX < 368f || roomY < 250f;
        Scale = Math.Clamp(Math.Min((roomX - 8f) / (_compact ? 260f : 362f),
            (roomY - 8f) / (_compact ? 220f : 245f)), 0.02f, 1f);
    }

    internal static int Count => Offsets.Length;
    internal Vector2 Root { get; }
    internal float Scale { get; }

    internal Vector2 Center(int index) => Root + (_compact ? Column[index] : Offsets[index]) * _direction * Scale;
    internal int NextVertical(int index, int delta) => (index + delta * (_direction.Y < 0 ? 1 : -1) + Count) % Count;

    internal static float Reveal(int index, float progress) => MathHelper.SmoothStep(0f, 1f,
        Math.Clamp((progress - index * 0.055f) / 0.64f, 0f, 1f));

    internal int HitTest(Vector2 mouse, float progress)
    {
        for (int i = 0; i < Count; i++)
        {
            if (Reveal(i, progress) < 0.14f)
                continue;

            Vector2 delta = (mouse - Center(i)) / new Vector2(96f, 31f) / Scale;
            if (MathF.Abs(delta.X) + 0.29f * MathF.Abs(delta.Y) <= 1f && MathF.Abs(delta.Y) <= 1f)
                return i;
        }

        return -1;
    }
}
