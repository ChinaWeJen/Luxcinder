using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

public sealed class UIFocusRingSettings
{
    public int Thickness { get; set; } = 2;
    public int OutsidePadding { get; set; } = 3;
    public float MinimumOpacity { get; set; } = 0.58f;
    public float MaximumOpacity { get; set; } = 0.92f;
    public float PulsePeriod { get; set; } = 1.5f;
}

public static class UIFocusRingEffect
{
    private static readonly UIFocusRingSettings DefaultSettings = new();

    public static void Draw(SpriteBatch spriteBatch, Rectangle target, Color color, float time, UIFocusRingSettings settings = null)
    {
        if (spriteBatch == null || target.Width <= 0 || target.Height <= 0)
            return;

        settings ??= DefaultSettings;
        int padding = Math.Max(0, settings.OutsidePadding);
        Rectangle area = new(target.X - padding, target.Y - padding, target.Width + padding * 2, target.Height + padding * 2);
        int thickness = Math.Clamp(settings.Thickness, 1, Math.Max(1, Math.Min(area.Width, area.Height) / 2));
        float opacity = UIPulseEffect.Sample(time, settings.MinimumOpacity, settings.MaximumOpacity, settings.PulsePeriod);
        Color drawColor = color * MathHelper.Clamp(opacity, 0f, 1f);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        spriteBatch.Draw(pixel, new Rectangle(area.X, area.Y, area.Width, thickness), drawColor);
        spriteBatch.Draw(pixel, new Rectangle(area.X, area.Bottom - thickness, area.Width, thickness), drawColor);
        spriteBatch.Draw(pixel, new Rectangle(area.X, area.Y + thickness, thickness, Math.Max(0, area.Height - thickness * 2)), drawColor);
        spriteBatch.Draw(pixel, new Rectangle(area.Right - thickness, area.Y + thickness, thickness, Math.Max(0, area.Height - thickness * 2)), drawColor);
    }
}
