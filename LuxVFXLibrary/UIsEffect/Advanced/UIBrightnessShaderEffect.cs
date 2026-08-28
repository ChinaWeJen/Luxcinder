using Luxcinder.Assets.Register;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.VFXLibrary.UIsEffect.Advanced;

public static class UIBrightnessShaderEffect
{
    public static void Draw(
        SpriteBatchX spriteBatch,
        Texture2D texture,
        Rectangle destination,
        Rectangle? source,
        Color color,
        float brightness = 1.15f,
        float opacity = 1f)
    {
        if (spriteBatch == null || texture == null || texture.IsDisposed || destination.Width <= 0 || destination.Height <= 0)
            return;

        Effect effect = LuxShader.BrightnessShader;
        if (!UIShaderEffectUtility.IsUsable(spriteBatch, effect) || !CanConfigure(effect))
        {
            spriteBatch.Draw(texture, destination, source, color * MathHelper.Clamp(opacity, 0f, 1f));
            return;
        }

        effect.Parameters["uBrightness"].SetValue(MathHelper.Clamp(brightness, 0f, 4f));
        effect.Parameters["uOpacity"].SetValue(MathHelper.Clamp(opacity, 0f, 1f));
        if (!UIShaderEffectUtility.TryPush(spriteBatch, effect))
        {
            spriteBatch.Draw(texture, destination, source, color * MathHelper.Clamp(opacity, 0f, 1f));
            return;
        }

        try
        {
            spriteBatch.Draw(texture, destination, source, color);
        }
        finally
        {
            spriteBatch.Pop();
        }
    }

    private static bool CanConfigure(Effect effect)
        => effect?.Parameters["uBrightness"] != null && effect.Parameters["uOpacity"] != null;
}
