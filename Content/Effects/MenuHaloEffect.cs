#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace Luxcinder.Content.Effects
{
    public sealed class MenuHaloEffect : ModSystem
    {
        private const string FilterKey = "Luxcinder:MenuHalo";

        private float intensity;
        private float pulseSpeed;

        public override void Load()
        {
            if (Main.dedServ)
                return;

            // 这个效果只用于主菜单背景装饰。
            Filters.Scene[FilterKey] = new Filter(
                new ScreenShaderData("FilterMiniTower")
                    .UseColor(1f, 0.9f, 0.8f)
                    .UseOpacity(0f),
                EffectPriority.VeryHigh);
        }

        public override void PostUpdateEverything()
        {
            if (Main.dedServ)
                return;

            // 只在主菜单运行。游戏内运行会破坏 SpriteBatch 的矩阵，导致 UI 缩放下出现偏移/错位。
            if (!Main.gameMenu || Main.menuMode != 0)
            {
                intensity = 0f;
                if (Filters.Scene[FilterKey]?.IsActive() == true)
                    Filters.Scene.Deactivate(FilterKey);
                return;
            }

            // 使用主音量作为强度基础
            intensity = Main.musicVolume * 0.8f;
            pulseSpeed = 0.5f + intensity * 0.3f;

            // 更新着色器参数（只有激活后才会生效）
            if (Filters.Scene[FilterKey]?.IsActive() == true)
            {
                Filters.Scene[FilterKey].GetShader()
                    .UseIntensity(intensity)
                    .UseProgress(pulseSpeed);
            }
        }

        public override void PostDrawInterface(SpriteBatch spriteBatch)
        {
            if (Main.dedServ)
                return;

            if (!Main.gameMenu || Main.menuMode != 0 || intensity <= 0.1f)
                return;

            if (Filters.Scene[FilterKey] == null)
                return;

            Filters.Scene[FilterKey].Activate(Main.screenPosition, Main.ScreenSize);
            Filters.Scene[FilterKey].GetShader()
                .UseColor(
                    MathHelper.Lerp(0.8f, 1.2f, intensity),
                    MathHelper.Lerp(0.7f, 1.1f, intensity),
                    MathHelper.Lerp(0.6f, 1.0f, intensity))
                .UseOpacity(intensity * 0.3f);

            // 关键：无论 End/Begin 怎么折腾，都必须带 UIScaleMatrix 并恢复它，否则会影响后续任何 UI（比如建造提示）。
            try
            {
                spriteBatch.End();
            }
            catch
            {
                return;
            }
            spriteBatch.Begin(
                SpriteSortMode.Immediate,
                BlendState.Additive,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Main.UIScaleMatrix);

            Texture2D noise = ModContent.Request<Texture2D>("Terraria/Images/Misc/noise").Value;
            spriteBatch.Draw(
                noise,
                new Rectangle(0, 0, Main.screenWidth, Main.screenHeight),
                Color.White * intensity * 0.5f);

            try { spriteBatch.End(); } catch { }
            try
            {
                spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Main.UIScaleMatrix);
            }
            catch
            {
            }
        }
    }
}
