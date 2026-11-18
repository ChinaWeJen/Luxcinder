using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

public static class UICheckmarkEffect
{
    public static void Draw(SpriteBatch spriteBatch, Vector2 center, float size, float thickness, Color color, float progress)
    {
        if (spriteBatch == null || size <= 0f || thickness <= 0f)
            return;

        float t = MathHelper.Clamp(progress, 0f, 1f);
        Vector2 start = center + new Vector2(-size * 0.42f, -size * 0.02f);
        Vector2 middle = center + new Vector2(-size * 0.12f, size * 0.30f);
        Vector2 end = center + new Vector2(size * 0.48f, -size * 0.34f);
        float firstProgress = MathHelper.Clamp(t * 2f, 0f, 1f);
        float secondProgress = MathHelper.Clamp((t - 0.45f) / 0.55f, 0f, 1f);
        DrawLine(spriteBatch, start, Vector2.Lerp(start, middle, firstProgress), thickness, color);
        if (secondProgress > 0f)
            DrawLine(spriteBatch, middle, Vector2.Lerp(middle, end, secondProgress), thickness, color);
    }

    private static void DrawLine(SpriteBatch spriteBatch, Vector2 start, Vector2 end, float thickness, Color color)
    {
        Vector2 delta = end - start;
        if (delta.LengthSquared() <= 0.0001f)
            return;

        spriteBatch.Draw(TextureAssets.MagicPixel.Value, start, new Rectangle(0, 0, 1, 1), color, delta.ToRotation(), new Vector2(0f, 0.5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
    }
}
