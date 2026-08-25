using System;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

public static class UIEdgeFadeEffect
{
    public static void DrawHorizontal(SpriteBatch spriteBatch, Rectangle area, Color color, float width, float opacity, int steps = 14, float exponent = 1.55f)
        => Draw(spriteBatch, area, color, width, opacity, steps, exponent, horizontal: true);

    public static void DrawVertical(SpriteBatch spriteBatch, Rectangle area, Color color, float width, float opacity, int steps = 12, float exponent = 1.55f)
        => Draw(spriteBatch, area, color, width, opacity, steps, exponent, horizontal: false);

    private static void Draw(SpriteBatch spriteBatch, Rectangle area, Color color, float width, float opacity, int steps, float exponent, bool horizontal)
    {
        float maximumWidth = (horizontal ? area.Width : area.Height) * 0.5f;
        float fadeWidth = MathHelper.Clamp(width, 0f, Math.Max(0f, maximumWidth));
        float alpha = MathHelper.Clamp(opacity, 0f, 1f);
        if (area.Width <= 0 || area.Height <= 0 || fadeWidth <= 0f || alpha <= 0f)
            return;

        int count = Math.Max(1, Math.Min(Math.Max(1, steps), (int)MathF.Ceiling(fadeWidth)));
        int bandSize = Math.Max(1, (int)MathF.Ceiling(fadeWidth / count));
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        for (int index = 0; index < count; index++)
        {
            float progress = count <= 1 ? 0f : index / (float)(count - 1);
            float bandOpacity = alpha * MathF.Pow(1f - UIEasing.SmoothStep(progress), Math.Max(0.01f, exponent));
            if (bandOpacity <= 0f)
                continue;

            Color bandColor = color * bandOpacity;
            if (horizontal)
            {
                spriteBatch.Draw(pixel, new Rectangle(area.X + index * bandSize, area.Y, bandSize, area.Height), bandColor);
                spriteBatch.Draw(pixel, new Rectangle(area.Right - (index + 1) * bandSize, area.Y, bandSize, area.Height), bandColor);
            }
            else
            {
                spriteBatch.Draw(pixel, new Rectangle(area.X, area.Y + index * bandSize, area.Width, bandSize), bandColor);
                spriteBatch.Draw(pixel, new Rectangle(area.X, area.Bottom - (index + 1) * bandSize, area.Width, bandSize), bandColor);
            }
        }
    }
}
