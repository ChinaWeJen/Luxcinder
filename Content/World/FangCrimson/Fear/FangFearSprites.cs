using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Luxcinder.Content.World.FangCrimson.Fear;

/// <summary>Native-pixel caps and repeated interiors; ordinary artwork is never stretched.</summary>
internal static class FangFearSprites
{
    internal static void Membrane(SpriteBatch batch, Texture2D texture, Vector2 position, Rectangle frame, int width, Color color)
    {
        int cap = Math.Min(8, frame.Width / 4), middle = frame.Width - cap * 2;
        Piece(batch, texture, position, new Rectangle(frame.X, frame.Y, cap, frame.Height), color);
        int x = cap;
        while (x < width - cap)
        {
            int source = (x - cap) % middle;
            int count = Math.Min(Math.Min(16, middle - source), width - cap - x);
            Piece(batch, texture, position + new Vector2(x, 0), new Rectangle(frame.X + cap + source, frame.Y, count, frame.Height), color);
            x += count;
        }
        Piece(batch, texture, position + new Vector2(width - cap, 0), new Rectangle(frame.Right - cap, frame.Y, cap, frame.Height), color);
    }
    internal static void Nerve(SpriteBatch batch, Texture2D texture, Vector2 position, int height, Color color)
    {
        int cap = Math.Min(24, texture.Height / 4), middle = texture.Height - cap * 2;
        Piece(batch, texture, position, new Rectangle(0, 0, texture.Width, cap), color);
        int y = cap;
        while (y < height - cap)
        {
            int source = (y - cap) % middle;
            int count = Math.Min(Math.Min(16, middle - source), height - cap - y);
            Piece(batch, texture, position + new Vector2(0, y), new Rectangle(0, cap + source, texture.Width, count), color);
            y += count;
        }
        Piece(batch, texture, position + new Vector2(0, height - cap), new Rectangle(0, texture.Height - cap, texture.Width, cap), color);
    }
    private static void Piece(SpriteBatch batch, Texture2D texture, Vector2 position, Rectangle source, Color color)
        => batch.Draw(texture, position, source, color, 0, Vector2.Zero, 1.0f, SpriteEffects.None, 0);
}
