using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

public sealed class UIOrbitingMeteorSettings
{
    public int StreamCount { get; set; } = 2;
    public int TrailSamples { get; set; } = 7;
    public float AngularSpeed { get; set; } = 1.35f;
    public float FadePeriod { get; set; } = 3.6f;
    public float MinimumVisibility { get; set; } = 0.45f;
    public float MaximumVisibility { get; set; } = 1f;
    public Vector2 FirstRadius { get; set; } = new(18f, 11.5f);
    public Vector2 SecondRadius { get; set; } = new(15.5f, 13.5f);
    public Color FirstColor { get; set; } = new(122, 72, 224);
    public Color SecondColor { get; set; } = new(185, 116, 255);
    public float TrailAngularSpacing { get; set; } = 0.095f;
    public float TrailMinimumOpacity { get; set; } = 0f;
    public float TrailMaximumOpacity { get; set; } = 0.42f;
    public float TrailFadeExponent { get; set; } = 1.25f;
    public Vector2 TrailMinimumScale { get; set; } = new(0.055f, 0.025f);
    public Vector2 TrailMaximumScale { get; set; } = new(0.13f, 0.055f);
    public float HeadBaseScale { get; set; } = 0.125f;
    public float HeadPulseAmplitude { get; set; } = 0.015f;
    public float HeadOpacity { get; set; } = 0.68f;
    public float HeadGlowOpacity { get; set; } = 0.13f;
    public float HeadGlowScale { get; set; } = 1.75f;

    public static UIOrbitingMeteorSettings CreateSubtle() => new()
    {
        MinimumVisibility = 0.28f,
        MaximumVisibility = 0.72f,
        TrailMaximumOpacity = 0.30f,
        HeadOpacity = 0.52f
    };

    public static UIOrbitingMeteorSettings CreateEmphasized() => new()
    {
        TrailSamples = 9,
        MinimumVisibility = 0.58f,
        TrailMaximumOpacity = 0.52f,
        HeadOpacity = 0.82f,
        HeadGlowOpacity = 0.19f
    };
}

public static class UIOrbitingMeteorEffect
{
    public static void Draw(SpriteBatch spriteBatch, Texture2D texture, Vector2 center, float time, float scale, float phase, UIOrbitingMeteorSettings settings)
    {
        if (spriteBatch == null || texture == null || texture.IsDisposed || settings == null)
            return;

        int streamCount = Math.Clamp(settings.StreamCount, 1, 8);
        int trailSamples = Math.Clamp(settings.TrailSamples, 0, 64);
        Vector2 origin = texture.Size() * 0.5f;
        float baseAngle = time * settings.AngularSpeed + phase;

        for (int stream = 0; stream < streamCount; stream++)
        {
            float angle = baseAngle + stream * MathHelper.TwoPi / streamCount;
            Vector2 radius = (stream & 1) == 0 ? settings.FirstRadius : settings.SecondRadius;
            radius *= scale;
            Color trailColor = (stream & 1) == 0 ? settings.FirstColor : settings.SecondColor;
            float visibility = UIPulseEffect.Sample(time, settings.MinimumVisibility, settings.MaximumVisibility, settings.FadePeriod, phase * 0.52f + stream * MathHelper.Pi);

            for (int sample = trailSamples - 1; sample >= 0; sample--)
            {
                float trailProgress = trailSamples <= 1 ? 1f : 1f - sample / (float)(trailSamples - 1);
                float shapedProgress = MathF.Pow(trailProgress, Math.Max(0.01f, settings.TrailFadeExponent));
                float sampleAngle = angle - sample * settings.TrailAngularSpacing;
                Vector2 offset = new(MathF.Cos(sampleAngle) * radius.X, MathF.Sin(sampleAngle) * radius.Y);
                Vector2 tangent = new(-MathF.Sin(sampleAngle) * radius.X, MathF.Cos(sampleAngle) * radius.Y);
                Vector2 meteorScale = Vector2.Lerp(settings.TrailMinimumScale, settings.TrailMaximumScale, shapedProgress) * scale;
                float opacity = MathHelper.Lerp(settings.TrailMinimumOpacity, settings.TrailMaximumOpacity, shapedProgress) * visibility;
                spriteBatch.Draw(texture, center + offset, null, trailColor * opacity, tangent.ToRotation(), origin, meteorScale, SpriteEffects.None, 0f);
            }

            Vector2 headOffset = new(MathF.Cos(angle) * radius.X, MathF.Sin(angle) * radius.Y);
            float headScale = (settings.HeadBaseScale + MathF.Sin(baseAngle * 2.4f + stream * 1.7f) * settings.HeadPulseAmplitude) * scale;
            Color headColor = Color.Lerp(trailColor, Color.White, 0.28f);
            spriteBatch.Draw(texture, center + headOffset, null, trailColor * (MathHelper.Clamp(settings.HeadGlowOpacity, 0f, 1f) * visibility), 0f, origin, headScale * settings.HeadGlowScale, SpriteEffects.None, 0f);
            spriteBatch.Draw(texture, center + headOffset, null, headColor * (MathHelper.Clamp(settings.HeadOpacity, 0f, 1f) * visibility), 0f, origin, headScale, SpriteEffects.None, 0f);
        }
    }
}
