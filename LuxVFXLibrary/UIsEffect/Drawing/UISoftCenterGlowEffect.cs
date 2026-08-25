using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

public sealed class UISoftCenterGlowSettings
{
    public float PrimaryScale { get; set; } = 2.1f;
    public float AccentScale { get; set; } = 1.35f;
    public float PrimaryOpacity { get; set; } = 0.18f;
    public float AccentOpacity { get; set; } = 0.08f;
    public Vector2 AccentOffsetFraction { get; set; } = new(0.18f, -0.1f);
    public float PulseMinimum { get; set; } = 0.92f;
    public float PulseMaximum { get; set; } = 1f;
    public float PulsePeriod { get; set; } = MathHelper.TwoPi / 1.15f;

    public static UISoftCenterGlowSettings CreateSubtle() => new()
    {
        PrimaryOpacity = 0.11f,
        AccentOpacity = 0.04f,
        PulseMinimum = 0.96f
    };

    public static UISoftCenterGlowSettings CreateEmphasized() => new()
    {
        PrimaryOpacity = 0.26f,
        AccentOpacity = 0.13f,
        PrimaryScale = 2.35f,
        PulseMinimum = 0.84f
    };
}

public static class UISoftCenterGlowEffect
{
    private static readonly UISoftCenterGlowSettings DefaultSettings = new();

    public static void Draw(
        SpriteBatch spriteBatch,
        Texture2D softTexture,
        Rectangle area,
        float time,
        float intensity,
        Color primaryColor,
        Color accentColor,
        UISoftCenterGlowSettings settings = null)
    {
        if (softTexture == null || softTexture.IsDisposed || area.Width <= 0 || area.Height <= 0)
            return;

        settings ??= DefaultSettings;
        float strength = Math.Max(0f, intensity);
        Vector2 center = area.Center.ToVector2();
        Vector2 origin = softTexture.Size() * 0.5f;
        float baseScale = area.Height / Math.Max(1f, softTexture.Height);
        float pulse = UIPulseEffect.Sample(time, settings.PulseMinimum, settings.PulseMaximum, settings.PulsePeriod);
        spriteBatch.Draw(softTexture, center, null, primaryColor * (MathHelper.Clamp(settings.PrimaryOpacity, 0f, 1f) * strength * pulse), 0f, origin, baseScale * settings.PrimaryScale, SpriteEffects.None, 0f);
        spriteBatch.Draw(
            softTexture,
            center + new Vector2(area.Width * settings.AccentOffsetFraction.X, area.Height * settings.AccentOffsetFraction.Y),
            null,
            accentColor * (MathHelper.Clamp(settings.AccentOpacity, 0f, 1f) * strength * pulse),
            0f,
            origin,
            baseScale * settings.AccentScale,
            SpriteEffects.None,
            0f);
    }
}
