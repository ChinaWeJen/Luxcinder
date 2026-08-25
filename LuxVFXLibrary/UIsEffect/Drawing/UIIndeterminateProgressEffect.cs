using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

public sealed class UIIndeterminateProgressSettings
{
    public float Period { get; set; } = 1.25f;
    public float SegmentWidthFraction { get; set; } = 0.32f;
    public float TrackOpacity { get; set; } = 0.18f;
}

public static class UIIndeterminateProgressEffect
{
    private static readonly UIIndeterminateProgressSettings DefaultSettings = new();

    public static void Draw(SpriteBatch spriteBatch, Rectangle track, Color trackColor, Color progressColor, float time, UIIndeterminateProgressSettings settings = null)
    {
        if (spriteBatch == null || track.Width <= 0 || track.Height <= 0)
            return;

        settings ??= DefaultSettings;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        spriteBatch.Draw(pixel, track, trackColor * MathHelper.Clamp(settings.TrackOpacity, 0f, 1f));

        float period = Math.Max(0.05f, settings.Period);
        float cycle = time / period - MathF.Floor(time / period);
        float eased = cycle * cycle * (3f - 2f * cycle);
        int segmentWidth = Math.Max(1, (int)MathF.Round(track.Width * MathHelper.Clamp(settings.SegmentWidthFraction, 0.05f, 1f)));
        int x = (int)MathF.Round(MathHelper.Lerp(track.Left - segmentWidth, track.Right, eased));
        Rectangle segment = Rectangle.Intersect(track, new Rectangle(x, track.Y, segmentWidth, track.Height));
        if (segment.Width > 0)
            spriteBatch.Draw(pixel, segment, progressColor);
    }
}
