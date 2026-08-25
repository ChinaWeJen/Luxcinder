using Luxcinder.Assets.Register;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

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
        EffectParameter resolutionParameter = UIShaderEffectUtility.IsUsable(spriteBatch, effect)
            ? effect.Parameters["uTargetResolution"]
            : null;
        if (resolutionParameter == null)
        {
            spriteBatch.Draw(texture, destination, source, color);
            return;
        }

        resolutionParameter.SetValue(new Vector2(
            MathHelper.Clamp(targetResolution.X, 1f, 4096f),
            MathHelper.Clamp(targetResolution.Y, 1f, 4096f)));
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
