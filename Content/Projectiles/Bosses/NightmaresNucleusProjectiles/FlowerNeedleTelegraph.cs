using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Common.Systems;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    /// <summary>
    /// 花的「米字」弹幕预警：0.5s 内从花心朝 8 个方向拉出紫色射线（可穿物块，纯预警无伤害）。
    /// 方向由本体在扫到花的那一刻锁定，之后的 8 发针形弹与预警线完全一致。
    /// </summary>
    public class FlowerNeedleTelegraph : ModProjectile
    {
        public const int TelegraphTicks = 30;

        /// <summary>找不到建筑边界时的兜底长度（= 半个 3200px 场地）。</summary>
        private const float DefaultHalfArenaLength = 1600f;


        public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DontAttachHideToAlpha[Type] = true;
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3000;   // 预警线可能从屏幕外的花射进来
        }

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.hostile = false;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = TelegraphTicks;
            Projectile.aiStyle = 0;
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            Projectile.rotation = Projectile.ai[0];
        }

        public override bool PreDraw(ref Color lightColor)
        {
            float progress = 1f - MathHelper.Clamp(Projectile.timeLeft / (float)TelegraphTicks, 0f, 1f);
            float alpha = MathHelper.Clamp(progress * 1.6f, 0f, 1f);
            if (alpha <= 0.01f)
                return false;

            float aim = Projectile.ai[0];
            float length = ResolveLineLength() * MathHelper.Lerp(0.55f, 1f, progress);
            Vector2 center = Projectile.Center;
            float time = Main.GlobalTimeWrappedHourly;

            if (TryDrawShaderLines(center, aim, length, alpha, time))
                return false;

            DrawPixelFallback(center, aim, length, alpha, time);
            return false;
        }

        /// <summary>预警线长度：半个建筑场地（tiles → px），建筑边界缺失时用 1600px 兜底。</summary>
        private static float ResolveLineLength()
        {
            Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
            if (bounds == Rectangle.Empty || bounds.Width <= 8)
                return DefaultHalfArenaLength;

            return MathF.Max(600f, bounds.Width * 8f);   // 8px = 半个 tile 宽度 → 半个场地
        }

        /// <summary>8 条紫色射线走 LaserBeam.fx（软边 + 流动噪声 + 两端收尖），不再用 MagicPixel 硬矩形。</summary>
        private static bool TryDrawShaderLines(Vector2 center, float aim, float length, float alpha, float time)
        {
            Effect effect = LuxShader.LaserBeam;
            Texture2D noise = LuxNoiseTextures.Soft;
            if (effect is not { IsDisposed: false } || noise is null || noise.IsDisposed || length < 32f)
                return false;

            Main.spriteBatch.End();

            var points = new Vector2[3];
            LuxTrailBridge.Begin(effect, noise, time);
            for (int i = 0; i < 8; i++)
            {
                Vector2 direction = (aim + MathHelper.PiOver4 * i).ToRotationVector2();
                points[0] = center;
                points[1] = center + direction * (length * 0.5f);
                points[2] = center + direction * length;

                LuxTrailBridge.Draw(points, -Main.screenPosition,
                    t => MathHelper.Lerp(4.2f, 1.4f, t),
                    t => new Color(178, 96, 255) * (alpha * 0.52f * (1f - 0.35f * t)),
                    effect, noise, time, 26, false);
            }
            LuxTrailBridge.End();

            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
            return true;
        }

        /// <summary>Shader 缺失时的兜底：旧的 MagicPixel 硬边线。</summary>
        private static void DrawPixelFallback(Vector2 centerWorld, float aim, float length, float alpha, float time)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            if (pixel is null || pixel.IsDisposed)
                return;

            Vector2 center = centerWorld - Main.screenPosition;
            float pulse = 0.85f + 0.15f * MathF.Sin(time * 26f);

            SpriteBatch spriteBatch = Main.spriteBatch;
            Matrix view = Main.GameViewMatrix.TransformationMatrix;

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, view);

            Vector2 origin = new(0.5f, 0.5f);
            for (int i = 0; i < 8; i++)
            {
                Vector2 direction = (aim + MathHelper.PiOver4 * i).ToRotationVector2();
                float rotation = direction.ToRotation();
                Vector2 mid = center + direction * (length * 0.5f);

                spriteBatch.Draw(pixel, mid, null, new Color(96, 36, 176) * (0.15f * alpha * pulse),
                    rotation, origin, new Vector2(length, 7f), SpriteEffects.None, 0f);
                spriteBatch.Draw(pixel, mid, null, new Color(212, 128, 255) * (0.48f * alpha * pulse),
                    rotation, origin, new Vector2(length, 2.2f), SpriteEffects.None, 0f);
            }

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }
    }
}
