using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.VFXLibrary.UIsEffect.Advanced;

public sealed class UIFlowShaderSettings
{
    public float CyclesPerSecond { get; set; } = 0.35f;
    public float FadeInFraction { get; set; } = 0.08f;
    public float FadeOutFraction { get; set; } = 0.12f;

    public static UIFlowShaderSettings CreateSubtle() => new() { CyclesPerSecond = 0.2f, FadeInFraction = 0.14f, FadeOutFraction = 0.18f };
    public static UIFlowShaderSettings CreateEmphasized() => new() { CyclesPerSecond = 0.6f, FadeInFraction = 0.04f, FadeOutFraction = 0.06f };
}

public static class UIFlowShaderEffect
{
    private static readonly UIFlowShaderSettings DefaultSettings = new();

    public static void Draw(
        SpriteBatchX spriteBatch,
        Texture2D texture,
        Rectangle destination,
        Color color,
        float time,
        UIFlowShaderSettings settings = null)
    {
        if (spriteBatch == null || texture == null || texture.IsDisposed || destination.Width <= 0 || destination.Height <= 0)
            return;

        settings ??= DefaultSettings;
        Effect effect = LuxShader.StandardFlowShader;
        if (!UIShaderEffectUtility.IsUsable(spriteBatch, effect) ||
            !StandardFlowEffect.TryConfigure(effect, texture.Size(),
                new Vector2(destination.Width, destination.Height),
                time * settings.CyclesPerSecond * 100f, color.ToVector4(),
                settings.FadeInFraction, settings.FadeOutFraction))
        {
            spriteBatch.Draw(texture, destination, color);
            return;
        }

        if (!UIShaderEffectUtility.TryPush(spriteBatch, effect))
        {
            spriteBatch.Draw(texture, destination, color);
            return;
        }

        try
        {
            spriteBatch.Draw(texture, destination, Color.White);
        }
        finally
        {
            spriteBatch.Pop();
        }
    }

}
