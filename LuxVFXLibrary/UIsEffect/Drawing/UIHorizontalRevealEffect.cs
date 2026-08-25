using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

public static class UIHorizontalRevealEffect
{
    public static void Draw(SpriteBatch spriteBatch, Texture2D texture, Rectangle destination, Color color, float progress, float blurWidthPixels = 0f, int blurSteps = 5)
    {
        float reveal = MathHelper.Clamp(progress, 0f, 1f);
        if (reveal >= 1f)
        {
            spriteBatch.Draw(texture, destination, color);
            return;
        }

        float visibleWidth = texture.Width * reveal;
        float blurWidth = Math.Max(0f, blurWidthPixels);
        if (blurWidth <= 0f)
        {
            DrawSlice(spriteBatch, texture, destination, color, 0f, visibleWidth);
            return;
        }

        if (visibleWidth <= blurWidth)
        {
            DrawSlice(spriteBatch, texture, destination, color * (visibleWidth / blurWidth), 0f, visibleWidth);
            return;
        }

        float solidWidth = visibleWidth - blurWidth;
        DrawSlice(spriteBatch, texture, destination, color, 0f, solidWidth);

        int steps = Math.Max(1, blurSteps);
        float stepWidth = blurWidth / steps;
        for (int i = 0; i < steps; i++)
            DrawSlice(spriteBatch, texture, destination, color * (1f - i / (float)steps), solidWidth + i * stepWidth, stepWidth + 1f);
    }

    private static void DrawSlice(SpriteBatch spriteBatch, Texture2D texture, Rectangle destination, Color color, float sourceX, float sourceWidth)
    {
        int x = Math.Clamp((int)sourceX, 0, texture.Width);
        int width = Math.Clamp((int)MathF.Ceiling(sourceWidth), 0, texture.Width - x);
        if (width <= 0)
            return;

        float start = x / (float)texture.Width;
        float fraction = width / (float)texture.Width;
        Rectangle source = new(x, 0, width, texture.Height);
        Rectangle target = new(
            destination.X + (int)(destination.Width * start),
            destination.Y,
            Math.Max(1, (int)MathF.Ceiling(destination.Width * fraction)),
            destination.Height);
        spriteBatch.Draw(texture, target, source, color);
    }
}
