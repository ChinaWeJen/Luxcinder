using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

public sealed class UIShimmerSettings
{
    public float Period { get; set; } = 1.35f;
    public float BandWidthFraction { get; set; } = 0.22f;
    public int GradientSteps { get; set; } = 9;
    public float Opacity { get; set; } = 0.28f;
}

public static class UIShimmerEffect
{
    private static readonly UIShimmerSettings DefaultSettings = new();

    public static void Draw(SpriteBatch spriteBatch, Rectangle area, Color color, float time, UIShimmerSettings settings = null)
    {
        if (spriteBatch == null || area.Width <= 0 || area.Height <= 0)
            return;

        settings ??= DefaultSettings;
        float period = Math.Max(0.05f, settings.Period);
        float cycle = time / period - MathF.Floor(time / period);
        float bandWidth = MathHelper.Clamp(settings.BandWidthFraction, 0.02f, 1f) * area.Width;
        float center = MathHelper.Lerp(area.Left - bandWidth, area.Right + bandWidth, cycle);
        int steps = Math.Clamp(settings.GradientSteps, 3, 32);
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        for (int index = 0; index < steps; index++)
        {
            float normalized = steps <= 1 ? 0f : index / (float)(steps - 1);
            float distance = MathF.Abs(normalized * 2f - 1f);
            float alpha = (1f - distance) * MathHelper.Clamp(settings.Opacity, 0f, 1f);
            int x = (int)MathF.Round(center - bandWidth * 0.5f + bandWidth * normalized);
            int width = Math.Max(1, (int)MathF.Ceiling(bandWidth / steps) + 1);
            Rectangle strip = Rectangle.Intersect(area, new Rectangle(x, area.Y, width, area.Height));
            if (strip.Width > 0)
                spriteBatch.Draw(pixel, strip, color * alpha);
        }
    }
}
