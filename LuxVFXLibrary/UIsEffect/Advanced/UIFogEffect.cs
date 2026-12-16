using Luxcinder.Assets.Register;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace Luxcinder.VFXLibrary.UIsEffect.Advanced;

/// <summary>雾气。为文字或内容区绘制自然消散的动态雾层。</summary>
public static class UIFogEffect
{
    public static void Draw(SpriteBatchX batch, Rectangle contentBounds, float seconds, Color shade, Color mist,
        float opacity = 1f, float depth = 0f)
    {
        if (contentBounds.Width <= 0 || contentBounds.Height <= 0 || opacity <= 0f)
            return;

        depth = MathHelper.Clamp(depth, 0f, 1f);
        Point center = contentBounds.Center;
        float phase = seconds * 0.32f + center.X * 0.012f + center.Y * 0.018f;
        Vector2 flow = new(MathF.Sin(phase) * 0.31f, MathF.Cos(phase * 0.77f) * 0.27f);
        int padX = (int)MathHelper.Lerp(Math.Clamp(contentBounds.Width * 0.40f, 22f, 52f),
            Math.Clamp(contentBounds.Width * 0.19f, 68f, 148f), depth);
        int padY = (int)MathHelper.Lerp(Math.Clamp(contentBounds.Height * 0.75f, 17f, 32f),
            Math.Clamp(contentBounds.Height * 0.27f, 56f, 120f), depth);
        Rectangle area = contentBounds;
        area.Inflate(padX, padY);

        Effect effect = LuxShader.UIFog;
        if (!UIShaderEffectUtility.TryPush(batch, effect, BlendState.AlphaBlend))
            return;

        try
        {
            effect.CurrentTechnique = effect.Techniques["UIFog"];
            effect.Parameters["uFlow"].SetValue(flow);
            effect.Parameters["uContentSize"].SetValue(new Vector2(contentBounds.Width, contentBounds.Height));
            effect.Parameters["uPadding"].SetValue(new Vector2(padX, padY));
            effect.Parameters["uShade"].SetValue(shade.ToVector3());
            effect.Parameters["uMist"].SetValue(mist.ToVector3());
            effect.Parameters["uOpacity"].SetValue(MathHelper.Clamp(opacity, 0f, 1f));
            effect.Parameters["uDepth"].SetValue(depth);
            batch.Draw(TextureAssets.MagicPixel.Value, area, Color.White);
        }
        finally
        {
            batch.Pop();
        }
    }

    /// <summary>绘制雾气滚动条。滑块的位置和滚动行为由调用方维护。</summary>
    public static void DrawScrollbar(SpriteBatchX batch, Rectangle track, Rectangle thumb, float seconds,
        bool enabled, bool dragging)
    {
        if (track.Width <= 0 || track.Height <= 0 || thumb.Height <= 0)
            return;

        Effect effect = LuxShader.UIFog;
        if (!UIShaderEffectUtility.TryPush(batch, effect, BlendState.AlphaBlend))
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            batch.Draw(pixel, track, new Color(13, 16, 23) * 0.24f);
            batch.Draw(pixel, thumb, new Color(153, 169, 194) * (dragging ? 0.36f : enabled ? 0.25f : 0.12f));
            return;
        }

        try
        {
            Rectangle area = track;
            area.Inflate(Math.Max(2, track.Width / 2), 0);
            effect.CurrentTechnique = effect.Techniques["UIFogScrollbar"];
            effect.Parameters["uScrollGeometry"].SetValue(new Vector4(
                2f * area.Width / track.Width, track.Height,
                thumb.Top - track.Top + thumb.Height * 0.5f, thumb.Height * 0.5f));
            effect.Parameters["uScrollMotion"].SetValue(new Vector2(seconds, dragging ? 1.15f : enabled ? 0.84f : 0.36f));
            batch.Draw(TextureAssets.MagicPixel.Value, area, Color.White);
        }
        finally
        {
            batch.Pop();
        }
    }
}
