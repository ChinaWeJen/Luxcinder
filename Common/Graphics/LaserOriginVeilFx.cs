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
        Effect effect = LuxShader.LaserOriginVeil;
        Texture2D noise = LuxNoiseTextures.Soft;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (effect is not { IsDisposed: false } || noise is null || noise.IsDisposed
            || pixel is null || pixel.IsDisposed)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 drawPos = worldCenter - Main.screenPosition;
        Vector2 zoom = Main.GameViewMatrix.Zoom;
        Vector2 worldSize = new Vector2(sizePx) * zoom;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Matrix projection = Matrix.CreateOrthographicOffCenter(
            0f, Main.instance.GraphicsDevice.Viewport.Width,
            Main.instance.GraphicsDevice.Viewport.Height, 0f, 0f, 1f);

        Vector3 main = new Color(28, 10, 46).ToVector3();
        Vector3 secondary = new Color(150, 62, 232).ToVector3();
        float progress = MathHelper.Clamp(
            opacity * (0.90f + 0.10f * MathF.Sin(time * 6.5f + seed)), 0f, 1f);

        SpriteBatch spriteBatch = Main.spriteBatch;
        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, view);

        if (VfxMaterials.TryConfigureSpriteField(
                effect,
                new SpriteFieldMaterial(progress, worldSize, main, secondary),
                view * projection,
                time))
        {
            effect.CurrentTechnique.Passes[0].Apply();
            Main.instance.GraphicsDevice.Textures[1] = noise;
            Main.instance.GraphicsDevice.SamplerStates[1] = SamplerState.LinearWrap;
            spriteBatch.Draw(pixel, drawPos, null, Color.White, 0f, new Vector2(0.5f),
                new Vector2(sizePx), SpriteEffects.None, 0f);
        }

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);
    }
}
