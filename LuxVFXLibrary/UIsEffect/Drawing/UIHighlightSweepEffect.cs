using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

public sealed class UIHighlightSweepSettings
{
    public float WidthFraction { get; set; } = 0.16f;
    public float Opacity { get; set; } = 0.38f;
    public int GradientSteps { get; set; } = 7;
}

public static class UIHighlightSweepEffect
{
    private static readonly UIHighlightSweepSettings DefaultSettings = new();

    public static void Draw(SpriteBatch spriteBatch, Rectangle area, Color color, float progress, UIHighlightSweepSettings settings = null)
    {
        if (spriteBatch == null || area.Width <= 0 || area.Height <= 0)
            return;

        settings ??= DefaultSettings;
        float width = area.Width * MathHelper.Clamp(settings.WidthFraction, 0.02f, 0.8f);
        float center = MathHelper.Lerp(area.Left - width, area.Right + width, MathHelper.Clamp(progress, 0f, 1f));
        int steps = Math.Clamp(settings.GradientSteps, 3, 24);
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        for (int index = 0; index < steps; index++)
        {
            float t = index / (float)(steps - 1);
            float alpha = (1f - MathF.Abs(t * 2f - 1f)) * MathHelper.Clamp(settings.Opacity, 0f, 1f);
            int x = (int)MathF.Round(center - width * 0.5f + width * t);
            Rectangle strip = Rectangle.Intersect(area, new Rectangle(x, area.Y, Math.Max(1, (int)MathF.Ceiling(width / steps) + 1), area.Height));
            if (strip.Width > 0)
                spriteBatch.Draw(pixel, strip, color * alpha);
        }
    }
}
