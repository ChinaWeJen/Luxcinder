using Luxcinder.Assets.Register;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace Luxcinder.VFXLibrary.UIsEffect.Advanced;

public readonly record struct UIFogPanelStyle(Color Shade, Color Mist, Color Highlight,
    float CornerRadius = 14f, float Opacity = 1f, float Emphasis = 0f)
{
    public static UIFogPanelStyle Default => new(new Color(91, 82, 139), new Color(144, 162, 199),
        new Color(247, 202, 148));
}

/// <summary>雾气面板。把半透明流雾绘制在调用方提供的 UI 区域内。</summary>
public static class UIFogPanelEffect
{
    /// <summary>绘制背景材质并恢复当前批次。文字和图标应在此调用之后绘制。</summary>
    public static void Draw(SpriteBatchX batch, Rectangle bounds, float seconds, UIFogPanelStyle? style = null)
    {
        UIFogPanelStyle surface = style ?? UIFogPanelStyle.Default;
        float opacity = MathHelper.Clamp(surface.Opacity, 0f, 1f);
        if (bounds.Width <= 0 || bounds.Height <= 0 || opacity <= 0f)
            return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Effect effect = LuxShader.UIFogPanel;
        if (!UIShaderEffectUtility.TryPush(batch, effect, BlendState.AlphaBlend))
        {
            batch.Draw(pixel, bounds, Color.Lerp(new Color(8, 11, 18), surface.Shade, 0.13f) * (opacity * 0.73f));
            return;
        }

        try
        {
            float phase = seconds * 0.38f;
            effect.Parameters["uPanelSize"].SetValue(new Vector2(bounds.Width, bounds.Height));
            effect.Parameters["uCornerRadius"].SetValue(Math.Max(0f, surface.CornerRadius));
            effect.Parameters["uOpacity"].SetValue(opacity);
            effect.Parameters["uEmphasis"].SetValue(MathHelper.Clamp(surface.Emphasis, 0f, 1f));
            effect.Parameters["uPanelShade"].SetValue(surface.Shade.ToVector3());
            effect.Parameters["uPanelLight"].SetValue(surface.Highlight.ToVector3());
            effect.Parameters["uAirTint"].SetValue(surface.Mist.ToVector3());
            effect.Parameters["uRibbonHeight"].SetValue(0.67f + 0.07f * MathF.Sin(seconds * 0.28f));
            effect.Parameters["uMistDrift"].SetValue(new Vector2(MathF.Sin(phase) * 0.23f, MathF.Cos(phase) * 0.15f));
            batch.Draw(pixel, bounds, Color.White);
        }
        finally
        {
            batch.Pop();
        }
    }
}
