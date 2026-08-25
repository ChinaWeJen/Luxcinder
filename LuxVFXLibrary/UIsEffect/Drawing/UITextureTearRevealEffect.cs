using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

public sealed class UITextureTearRevealSettings
{
    public float MaximumEdgeJitterPixels { get; set; } = 35f;
    public float BandLengthVariancePixels { get; set; } = 190f;
    public float TargetBandHeightPixels { get; set; } = 8f;
    public int MaximumBandCount { get; set; } = 180;
    public float NoiseSeed { get; set; }
    public float MotionSpeed { get; set; } = 1f;

    public static UITextureTearRevealSettings CreateSubtle() => new()
    {
        MaximumEdgeJitterPixels = 18f,
        BandLengthVariancePixels = 90f,
        TargetBandHeightPixels = 10f
    };

    public static UITextureTearRevealSettings CreateEmphasized() => new()
    {
        MaximumEdgeJitterPixels = 52f,
        BandLengthVariancePixels = 260f,
        TargetBandHeightPixels = 6f
    };
}

public static class UITextureTearRevealEffect
{
    public static void DrawInside(
        SpriteBatch spriteBatch,
        Texture2D texture,
        Rectangle destination,
        Rectangle screen,
        Color color,
        float progress,
        float effectTime,
        UITextureTearRevealSettings settings)
    {
        float t = MathHelper.Clamp(progress, 0f, 1f);
        if (t >= 0.999f)
        {
            spriteBatch.Draw(texture, destination, color);
            return;
        }

        ForEachBand(screen, t, effectTime, settings, (clip, _, _) =>
            DrawTexturePortion(spriteBatch, texture, destination, clip, color));
    }

    public static void DrawOutside(
        SpriteBatch spriteBatch,
        Texture2D texture,
        Rectangle destination,
        Rectangle screen,
        Color color,
        float progress,
        float effectTime,
        UITextureTearRevealSettings settings)
    {
        float t = MathHelper.Clamp(progress, 0f, 1f);
        if (t >= 0.999f)
            return;

        ForEachBand(screen, t, effectTime, settings, (band, left, right) =>
        {
            if (left > screen.Left)
                DrawTexturePortion(spriteBatch, texture, destination, new Rectangle(screen.Left, band.Y, left - screen.Left, band.Height), color);
            if (right < screen.Right)
                DrawTexturePortion(spriteBatch, texture, destination, new Rectangle(right, band.Y, screen.Right - right, band.Height), color);
        });
    }

    public static void DrawOutsideMask(
        SpriteBatch spriteBatch,
        Rectangle screen,
        Color color,
        float progress,
        float effectTime,
        UITextureTearRevealSettings settings)
    {
        float t = MathHelper.Clamp(progress, 0f, 1f);
        if (t >= 0.999f)
            return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        ForEachBand(screen, t, effectTime, settings, (band, left, right) =>
        {
            if (left > screen.Left)
                spriteBatch.Draw(pixel, new Rectangle(screen.Left, band.Y, left - screen.Left, band.Height), color);
            if (right < screen.Right)
                spriteBatch.Draw(pixel, new Rectangle(right, band.Y, screen.Right - right, band.Height), color);
        });
    }

    private static void ForEachBand(
        Rectangle screen,
        float progress,
        float effectTime,
        UITextureTearRevealSettings settings,
        Action<Rectangle, int, int> drawBand)
    {
        if (settings == null || screen.Width <= 0 || screen.Height <= 0)
            return;

        float targetBandHeight = Math.Max(1f, settings.TargetBandHeightPixels);
        int desiredBandCount = (int)MathF.Ceiling(screen.Height / targetBandHeight);
        int bandCount = Math.Clamp(desiredBandCount, 1, Math.Max(1, settings.MaximumBandCount));
        int centerX = screen.X + screen.Width / 2;
        int revealHalfBase = (int)(screen.Width * 0.5f * progress);
        float jitter = MathHelper.Lerp(settings.MaximumEdgeJitterPixels, 0f, progress);

        for (int bandIndex = 0; bandIndex < bandCount; bandIndex++)
        {
            int y = screen.Y + bandIndex * screen.Height / bandCount;
            int nextY = screen.Y + (bandIndex + 1) * screen.Height / bandCount;
            int height = Math.Max(1, nextY - y);
            GetBandEdges(bandIndex, centerX, revealHalfBase, jitter, progress, effectTime, settings, out int left, out int right);
            left = Math.Clamp(left, screen.Left, screen.Right);
            right = Math.Clamp(right, screen.Left, screen.Right);
            drawBand(new Rectangle(left, y, Math.Max(0, right - left), height), left, right);
        }
    }

    private static void GetBandEdges(
        int band,
        int centerX,
        int revealHalfBase,
        float jitter,
        float progress,
        float effectTime,
        UITextureTearRevealSettings settings,
        out int left,
        out int right)
    {
        float animatedTime = effectTime * Math.Max(0f, settings.MotionSpeed);
        float seed = settings.NoiseSeed;
        float lengthNoise = Noise1D(band * 3.17f + animatedTime * 0.9f + seed * 7.31f);
        int revealHalf = Math.Max(0, revealHalfBase + (int)(lengthNoise * settings.BandLengthVariancePixels * (1f - progress)));
        left = (int)(centerX - revealHalf + Noise1D(band * 12.31f + animatedTime * 1.3f + seed * 3.17f) * jitter);
        right = (int)(centerX + revealHalf + Noise1D(band * 9.77f + animatedTime * 1.1f + 10f + seed * 5.93f) * jitter);
    }

    private static void DrawTexturePortion(SpriteBatch spriteBatch, Texture2D texture, Rectangle destination, Rectangle clip, Color color)
    {
        if (destination.Width <= 0 || destination.Height <= 0 || !clip.Intersects(destination))
            return;

        Rectangle target = Rectangle.Intersect(clip, destination);
        float scaleX = texture.Width / (float)destination.Width;
        float scaleY = texture.Height / (float)destination.Height;
        int sourceX = Math.Clamp((int)MathF.Floor((target.X - destination.X) * scaleX), 0, texture.Width - 1);
        int sourceY = Math.Clamp((int)MathF.Floor((target.Y - destination.Y) * scaleY), 0, texture.Height - 1);
        int sourceWidth = Math.Clamp((int)MathF.Ceiling(target.Width * scaleX), 1, texture.Width - sourceX);
        int sourceHeight = Math.Clamp((int)MathF.Ceiling(target.Height * scaleY), 1, texture.Height - sourceY);
        spriteBatch.Draw(texture, target, new Rectangle(sourceX, sourceY, sourceWidth, sourceHeight), color);
    }

    private static float Noise1D(float value)
    {
        float a = MathF.Sin(value);
        float b = MathF.Sin(value * 0.73f + 1.234f);
        float c = MathF.Sin(value * 1.91f + 4.321f);
        return (a + 0.6f * b + 0.4f * c) * 0.5f;
    }
}
