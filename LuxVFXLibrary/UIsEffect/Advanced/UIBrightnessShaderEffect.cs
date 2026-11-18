using Luxcinder.Assets.Register;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Luxcinder.Common.Graphics.Vfx;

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
        if (!UIShaderEffectUtility.IsUsable(spriteBatch, effect) || !VfxMaterials.TryConfigureBrightness(effect,brightness,opacity))
        {
            spriteBatch.Draw(texture, destination, source, color * MathHelper.Clamp(opacity, 0f, 1f));
            return;
        }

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

}
