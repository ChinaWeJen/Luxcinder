using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    /// <summary>
    /// 腐影轰击的落点（设计案 §2-一 / §9.2-14）：
    /// 60f 圆环预警 → 半径 48px（3 格）圆形判定 → 命中花圃里的花回 100 血。
    /// 伤害不走 Projectile 的矩形碰撞，自己按圆算（含玩家碰撞箱最近点），服务器结算。
    /// </summary>
    public class ShadowBombardStrike : ModProjectile, INightmaresNucleusOwnedProjectile
    {
        // 20f 太短（玩家反应不过来）；60f ≈ 1 秒，配合收缩环/刻度能看到锁定过程
        public const int TelegraphTicks = 60;
        /// <summary>判定半径：策划要求覆盖面积 ×4 ⇒ 半径 ×2（48 → 96px ≈ 6 格）。</summary>
        public const float RadiusPx = 96f;
        public const int FlowerHealAmount = 100;

        private static readonly Color CoreColor = new(148, 92, 238);
        private static readonly Color RimColor = new(228, 196, 255);

        private bool _exploded;

        // 全程自绘（PreDraw 返回 false），这里只是给 tML 一个存在的贴图锚点
        public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

        public int SourceBossId => (int)Projectile.ai[2] - 1;

        public void BindToBoss(int bossId)
        {
            Projectile.ai[2] = bossId + 1;
            Projectile.netUpdate = true;
        }

        public override void SetDefaults()
        {
            int size = (int)(RadiusPx * 2f);
            Projectile.width = size;
            Projectile.height = size;
            Projectile.hostile = false;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = TelegraphTicks + 2;
            Projectile.aiStyle = 0;
            Projectile.hide = false;
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            Projectile.velocity = Vector2.Zero;

            if (!HasActiveSourceBoss())
            {
                Projectile.Kill();
                return;
            }

            if (Projectile.localAI[0] < TelegraphTicks)
                Projectile.localAI[0] += 1f;

            if (Projectile.localAI[0] >= TelegraphTicks)
                Explode();
        }

        private static Texture2D _whitePixel;

        /// <summary>Shader 版预警环（RadialPulse.fx）：收缩环 + 噪声丝 + 慢转刻度。</summary>
        private bool TryDrawShaderPulse(float progress)
        {
            Effect effect = LuxShader.RadialPulse;
            Texture2D noise = LuxNoiseTextures.Soft;
            if (effect is null || effect.IsDisposed || noise is null || noise.IsDisposed)
                return false;

            if (_whitePixel is null || _whitePixel.IsDisposed)
            {
                _whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
                _whitePixel.SetData(new[] { Color.White });
            }

            const float margin = 96f;
            float sizePx = RadiusPx * 2f + margin;
            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            Vector2 zoom = Main.GameViewMatrix.Zoom;
            Vector2 worldSize = new Vector2(sizePx) * zoom;

            Matrix view = Main.GameViewMatrix.TransformationMatrix;
            Matrix projection = Matrix.CreateOrthographicOffCenter(
                0f,
                Main.instance.GraphicsDevice.Viewport.Width,
                Main.instance.GraphicsDevice.Viewport.Height,
                0f,
                0f,
                1f);

            Vector3 main = new Color(64, 24, 96).ToVector3();
            Vector3 secondary = new Color(214, 140, 255).ToVector3();
            float time = Main.GlobalTimeWrappedHourly;

            SpriteBatch sb = Main.spriteBatch;
            sb.End();
            sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearWrap,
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
                sb.Draw(_whitePixel, drawPos, null, Color.White, 0f, new Vector2(0.5f),
                    new Vector2(sizePx), SpriteEffects.None, 0f);
            }

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, view);
            return true;
        }

        private bool HasActiveSourceBoss()
        {
            int bossId = SourceBossId;
            if (bossId < 0 || bossId >= Main.maxNPCs)
                return false;

            NPC boss = Main.npc[bossId];
            return boss.active && boss.type == ModContent.NPCType<NightmaresNucleus>();
        }

        private void Explode()
        {
            if (_exploded)
                return;

            _exploded = true;
            Projectile.Kill();

            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            DamagePlayersInCircle();
            int healed = NightmareFlower.HealInRadius(Projectile.Center, RadiusPx + 8f, FlowerHealAmount);
            SpawnExplosionEffect(healed);
        }

        private void DamagePlayersInCircle()
        {
            int bossId = SourceBossId;
            if (bossId < 0 || bossId >= Main.maxNPCs)
                return;

            float radiusSq = RadiusPx * RadiusPx;
            PlayerDeathReason reason = PlayerDeathReason.ByNPC(bossId);

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player player = Main.player[i];
                if (player is null || !player.active || player.dead || player.ghost)
                    continue;

                // 圆 × 矩形：取玩家碰撞箱离圆心最近的点比较，贴边站位也算命中
                Vector2 closest = new(
                    MathHelper.Clamp(Projectile.Center.X, player.Hitbox.Left, player.Hitbox.Right),
                    MathHelper.Clamp(Projectile.Center.Y, player.Hitbox.Top, player.Hitbox.Bottom));

                if (Vector2.DistanceSquared(closest, Projectile.Center) > radiusSq)
                    continue;

                int hitDirection = player.Center.X < Projectile.Center.X ? -1 : 1;
                player.Hurt(reason, Projectile.damage, hitDirection);
            }
        }

        private void SpawnExplosionEffect(int healedFlowers)
        {
            Projectile.NewProjectileDirect(
                Projectile.GetSource_FromThis(),
                Projectile.Center,
                Vector2.Zero,
                ModContent.ProjectileType<ShadowBombardExplosion>(),
                0,
                0f,
                ai0: RadiusPx,
                ai1: healedFlowers,
                ai2: (int)Projectile.ai[0]);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            float telegraphProgress = MathHelper.Clamp(Projectile.localAI[0] / TelegraphTicks, 0f, 1f);
            if (TryDrawShaderPulse(telegraphProgress))
                return false;

            Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
            Texture2D pixel = ProceduralNoises.PixelationNoise;
            if (bloom is null || bloom.IsDisposed || pixel is null || pixel.IsDisposed)
                return false;

            float age = Projectile.localAI[0];
            float progress = MathHelper.Clamp(age / TelegraphTicks, 0f, 1f);
            float fadeIn = MathHelper.Clamp(age / 4f, 0f, 1f);
            float pulse = 0.9f + 0.1f * MathF.Sin(Main.GlobalTimeWrappedHourly * 18f + Projectile.identity * 1.7f);

            Vector2 screen = Projectile.Center - Main.screenPosition;

            SpriteBatch spriteBatch = Main.spriteBatch;
            Matrix view = Main.GameViewMatrix.TransformationMatrix;
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, view);

            // 1) 内部充能盘：越接近落点越亮越大
            float fillRadius = RadiusPx * MathHelper.Lerp(0.42f, 0.92f, progress);
            float fillScale = fillRadius * 2f / bloom.Width;
            spriteBatch.Draw(bloom, screen, null, CoreColor * ((0.10f + 0.24f * progress) * fadeIn),
                0f, bloom.Size() * 0.5f, fillScale, SpriteEffects.None, 0f);

            // 2) 收缩环：从外缘往里收，读倒计时
            float shrinkRadius = RadiusPx * MathHelper.Lerp(1f, 0.05f, progress);
            PrimitiveRings.DrawCircle(pixel, screen, shrinkRadius, RimColor * ((0.35f + 0.6f * progress) * fadeIn), 3.1f);

            // 3) 固定外环：确定判定范围
            PrimitiveRings.DrawCircle(pixel, screen, RadiusPx, RimColor * ((0.2f + 0.45f * progress) * fadeIn * pulse), 1.7f);

            // 4) 慢转刻度：让它看起来在「锁定」
            float spin = Main.GlobalTimeWrappedHourly * 0.9f + Projectile.identity;
            for (int i = 0; i < 6; i++)
            {
                float angle = spin + MathHelper.TwoPi * i / 6f;
                Vector2 dir = angle.ToRotationVector2();
                Vector2 a = screen + dir * (RadiusPx - 9f);
                Vector2 b = screen + dir * (RadiusPx + 4f);
                Vector2 diff = b - a;
                if (diff.LengthSquared() < 0.01f)
                    continue;

                spriteBatch.Draw(pixel, a, null, CoreColor * (0.55f * fadeIn), diff.ToRotation(),
                    Vector2.Zero, new Vector2(diff.Length(), 2f), SpriteEffects.None, 0f);
            }

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, view);
            return false;
        }
    }
}
