using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.World.FangCrimson.Fear;

/// <summary>Actor readability affects the sprite only; it never illuminates the world behind it.</summary>
internal static class FangFearLighting
{
    internal static Color Surface(Vector2 world, Color minimum)
    {
        Color sampled = Lighting.GetColor((int)(world.X / 16), (int)(world.Y / 16));
        return new Color(System.Math.Max(sampled.R, minimum.R), System.Math.Max(sampled.G, minimum.G),
            System.Math.Max(sampled.B, minimum.B));
    }
    internal static Color Body(Vector2 world, int part)
        => Surface(world, part == 2 ? new Color(160, 143, 133) : new Color(116, 103, 105));
}
