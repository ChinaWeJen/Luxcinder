using System;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

public sealed class UIClickRippleSettings
{
    public float StartRadius { get; set; } = 4f;
    public float EndRadius { get; set; } = 34f;
    public float StartOpacity { get; set; } = 0.34f;
    public float EndOpacity { get; set; }

    public static UIClickRippleSettings CreateSubtle() => new() { EndRadius = 24f, StartOpacity = 0.2f };
    public static UIClickRippleSettings CreateEmphasized() => new() { EndRadius = 46f, StartOpacity = 0.48f };
}

public static class UIClickRippleEffect
{
    private static readonly UIClickRippleSettings DefaultSettings = new();

    public static void Draw(SpriteBatch spriteBatch, Texture2D softCircleTexture, Vector2 center, Color color, float progress, UIClickRippleSettings settings = null)
    {
        if (spriteBatch == null || softCircleTexture == null || softCircleTexture.IsDisposed)
            return;

        settings ??= DefaultSettings;
        float t = MathHelper.Clamp(progress, 0f, 1f);
        float eased = 1f - (1f - t) * (1f - t);
        float radius = MathHelper.Lerp(Math.Max(0f, settings.StartRadius), Math.Max(0f, settings.EndRadius), eased);
        float opacity = MathHelper.Lerp(settings.StartOpacity, settings.EndOpacity, UIEasing.SmootherStep(t));
        float textureRadius = Math.Max(1f, Math.Max(softCircleTexture.Width, softCircleTexture.Height) * 0.5f);
        spriteBatch.Draw(softCircleTexture, center, null, color * MathHelper.Clamp(opacity, 0f, 1f), 0f, softCircleTexture.Size() * 0.5f, radius / textureRadius, SpriteEffects.None, 0f);
    }
}
