using Luxcinder.Assets.Register;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Luxcinder.Common.Graphics.Vfx;

namespace Luxcinder.VFXLibrary.UIsEffect.Advanced;

public static class UIPixelationShaderEffect
{
    public static void Draw(
        SpriteBatchX spriteBatch,
        Texture2D texture,
        Rectangle destination,
        Rectangle? source,
        Color color,
        Vector2 targetResolution)
    {
        if (spriteBatch == null || texture == null || texture.IsDisposed || destination.Width <= 0 || destination.Height <= 0)
            return;

        Effect effect = LuxShader.Pixelation;
        if (!UIShaderEffectUtility.IsUsable(spriteBatch,effect) || !VfxMaterials.TryConfigurePixelation(effect,targetResolution))
        {
            spriteBatch.Draw(texture, destination, source, color);
            return;
        }

        if (!UIShaderEffectUtility.TryPush(spriteBatch, effect))
        {
            spriteBatch.Draw(texture, destination, source, color);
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
