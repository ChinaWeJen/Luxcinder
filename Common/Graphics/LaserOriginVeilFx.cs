using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;

namespace Luxcinder.Common.Graphics;

/// <summary>
/// 激光起点遮罩（LaserOriginVeil.fx）的公共绘制入口。
/// 画在**前景层**（由 NPC/弹幕的 PreDraw 调用），否则放在光束的 behind-tiles 层会被墙挡住。
/// </summary>
public static class LaserOriginVeilFx
{
    public static void Draw(Vector2 worldCenter, float sizePx, float opacity, float seed)
    {
        float time = Main.GlobalTimeWrappedHourly;
        float progress = MathHelper.Clamp(
            opacity * (0.90f + 0.10f * MathF.Sin(time * 6.5f + seed)), 0f, 1f);
        Draw(Main.spriteBatch, Main.screenPosition, worldCenter, sizePx, progress,
            new Color(28, 10, 46), new Color(150, 62, 232));
    }

    public static void Draw(SpriteBatch spriteBatch, Vector2 screenPosition, Vector2 worldCenter,
        float sizePx, float opacity, Color primary, Color secondary)
    {
        Effect effect = LuxShader.LaserOriginVeil;
        Texture2D noise = LuxNoiseTextures.Soft;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (effect is not { IsDisposed: false } || noise is null || noise.IsDisposed
            || pixel is null || pixel.IsDisposed || opacity <= 0)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 drawPos = worldCenter - screenPosition;
        Vector2 zoom = Main.GameViewMatrix.Zoom;
        Vector2 worldSize = new Vector2(sizePx) * zoom;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        GraphicsDevice device = Main.instance.GraphicsDevice;
        Matrix projection = Matrix.CreateOrthographicOffCenter(
            0f, device.Viewport.Width, device.Viewport.Height, 0f, 0f, 1f);

        if (!VfxMaterials.TryConfigureSpriteField(effect,
                new SpriteFieldMaterial(opacity, worldSize, primary.ToVector3(), secondary.ToVector3()),
                view * projection, time))
            return;

        Texture oldNoise = device.Textures[1];
        SamplerState oldSampler = device.SamplerStates[1];
        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, view);
        try
        {
            effect.CurrentTechnique.Passes[0].Apply();
            device.Textures[1] = noise;
            device.SamplerStates[1] = SamplerState.LinearWrap;
            int size = (int)MathF.Round(sizePx);
            Rectangle area = new((int)MathF.Round(drawPos.X) - size / 2,
                (int)MathF.Round(drawPos.Y) - size / 2, size, size);
            spriteBatch.Draw(pixel, area, Color.White);
        }
        finally
        {
            spriteBatch.End();
            device.Textures[1] = oldNoise;
            device.SamplerStates[1] = oldSampler;
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }
    }
}
