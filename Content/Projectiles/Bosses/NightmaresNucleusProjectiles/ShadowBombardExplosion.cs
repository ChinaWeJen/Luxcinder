using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.Effects;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    /// <summary>
    /// 腐影轰击的爆炸表现（无伤害，伤害由 <see cref="ShadowBombardStrike"/> 结算）：
    /// 紫黑冲击环 + 中心闪光 + 四散尘；ai[1] &gt; 0 时补一圈绿色治疗波纹（奶到花）。
    /// </summary>
    public class ShadowBombardExplosion : ModProjectile
    {
        private const int LifetimeTicks = 26;

        private static readonly Color CoreColor = new(148, 92, 238);
        private static readonly Color RimColor = new(228, 196, 255);
        private static readonly Color HealColor = new(96, 226, 140);

        // 全程自绘（PreDraw 返回 false），这里只是给 tML 一个存在的贴图锚点
        public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

        public override void SetDefaults()
        {
            Projectile.width = 2;
            Projectile.height = 2;
            Projectile.hostile = false;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = LifetimeTicks;
            Projectile.aiStyle = 0;
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            if (Projectile.localAI[0] == 0f)
            {
                float radius = Projectile.ai[0] > 0f ? Projectile.ai[0] : ShadowBombardStrike.RadiusPx;
                int healedFlowers = (int)Projectile.ai[1];
                EmitBurstDust(radius, healedFlowers);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.42f, PitchVariance = 0.16f }, Projectile.Center);
                    ScreenShakeSystem.ShakeAt(Projectile.Center, 3.2f, 900f);
                }
            }

            Projectile.localAI[0] += 1f;
            if (Projectile.localAI[0] >= LifetimeTicks)
                Projectile.Kill();

            Lighting.AddLight(Projectile.Center, (1f - Progress) * 0.55f, (1f - Progress) * 0.3f, (1f - Progress) * 0.85f);
        }

        private float Progress => MathHelper.Clamp(Projectile.localAI[0] / LifetimeTicks, 0f, 1f);

        private static Texture2D _whitePixel;
        private static Texture2D _kiraStar;

        private static Texture2D KiraStar
        {
            get
            {
                if (_kiraStar is null || _kiraStar.IsDisposed)
                    _kiraStar = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_KiraStar").Value;
                return _kiraStar;
            }
        }

        /// <summary>Shader 版爆炸（复用 ManaAftermathBurst.fx）：外扩冲击环 + 放射噪声丝 + 中心闪光。</summary>
        private bool TryDrawShaderBurst(float progress, float radius, int healedFlowers)
        {
            Effect effect = LuxShader.ManaAftermathBurst;
            Texture2D noise = LuxNoiseTextures.Soft;
            if (effect is null || effect.IsDisposed || noise is null || noise.IsDisposed)
                return false;

            if (_whitePixel is null || _whitePixel.IsDisposed)
            {
                _whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
                _whitePixel.SetData(new[] { Color.White });
            }

            const float margin = 90f;
            float sizePx = radius * 2.6f + margin;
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

            Vector3 main = healedFlowers > 0
                ? new Color(24, 80, 44).ToVector3()
                : new Color(56, 20, 86).ToVector3();
            Vector3 secondary = healedFlowers > 0
                ? new Color(120, 255, 150).ToVector3()
                : new Color(224, 150, 255).ToVector3();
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

        private void EmitBurstDust(float radius, int healedFlowers)
        {
            if (Main.dedServ)
                return;

            for (int i = 0; i < 18; i++)
            {
                Vector2 dir = Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2();
                Vector2 pos = Projectile.Center + dir * Main.rand.NextFloat(radius * 0.15f, radius);
                Vector2 vel = dir * Main.rand.NextFloat(1.2f, 4.2f) + new Vector2(0f, -1.4f);
                int type = Main.rand.NextBool(3) ? DustID.Corruption : DustID.PurpleTorch;
                Dust dust = Dust.NewDustPerfect(pos, type, vel, 90, default, Main.rand.NextFloat(0.8f, 1.4f));
                dust.noGravity = true;
            }

            if (healedFlowers <= 0)
                return;

            for (int i = 0; i < 10; i++)
            {
                Vector2 dir = Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2();
                Vector2 pos = Projectile.Center + dir * Main.rand.NextFloat(radius * 0.6f, radius * 1.1f);
                Vector2 vel = dir * Main.rand.NextFloat(0.6f, 1.8f) + new Vector2(0f, -1.1f);
                Dust dust = Dust.NewDustPerfect(pos, DustID.GreenTorch, vel, 70, default, Main.rand.NextFloat(0.7f, 1.15f));
                dust.noGravity = true;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            float radius = Projectile.ai[0] > 0f ? Projectile.ai[0] : ShadowBombardStrike.RadiusPx;
            int healedFlowers = (int)Projectile.ai[1];

            if (!TryDrawShaderBurst(Progress, radius, healedFlowers))
                DrawFallbackBurst(radius, healedFlowers);

            DrawExtras(radius, healedFlowers);
            return false;
        }

        /// <summary>每发爆炸的"碎屑 + 白闪 + 细环"：让 3×7 个落点不完全一样。</summary>
        private void DrawExtras(float radius, int healedFlowers)
        {
            float t = Progress;
            float fade = 1f - t;
            if (fade <= 0.02f)
                return;

            Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
            Texture2D pixel = ProceduralNoises.PixelationNoise;
            Texture2D star = KiraStar;

            Vector2 screen = Projectile.Center - Main.screenPosition;
            SpriteBatch spriteBatch = Main.spriteBatch;
            Matrix view = Main.GameViewMatrix.TransformationMatrix;

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, view);

            // 白闪：前 ~30% 寿命
            float flash = MathHelper.Clamp(1f - t * 3.5f, 0f, 1f);
            if (flash > 0.01f && bloom is { IsDisposed: false })
            {
                float scale = radius * 0.62f / bloom.Width;
                spriteBatch.Draw(bloom, screen, null, Color.White * (0.8f * flash), 0f,
                    bloom.Size() * 0.5f, scale, SpriteEffects.None, 0f);
            }

            // 星芒碎屑：每发用 identity 做种子，方向和大小不同
            if (star is { IsDisposed: false })
            {
                int seed = Projectile.identity;
                float distEase = 1f - MathF.Pow(1f - t, 2.2f);
                for (int i = 0; i < 10; i++)
                {
                    float angle = MathHelper.TwoPi * i / 10f + seed * 0.73f;
                    Vector2 dir = angle.ToRotationVector2();
                    Vector2 pos = screen + dir * (radius * (0.30f + 0.85f * distEase));
                    float scale = (0.14f + 0.10f * (i % 3)) * (1f - t * 0.45f);
                    Color color = healedFlowers > 0 ? HealColor : (i % 2 == 0 ? RimColor : CoreColor);
                    spriteBatch.Draw(star, pos, null, color * (fade * 0.95f), angle + t * 2.2f,
                        star.Size() * 0.5f, scale, SpriteEffects.None, 0f);
                }

                // 速度线：短、细、只在前半段
                for (int i = 0; i < 4; i++)
                {
                    float angle = MathHelper.TwoPi * i / 4f + seed * 1.31f;
                    Vector2 dir = angle.ToRotationVector2();
                    Vector2 start = screen + dir * radius * (0.25f + 0.5f * distEase);
                    float len = radius * (0.5f + 0.3f * (1f - t));
                    spriteBatch.Draw(pixel, start, null, RimColor * (fade * 0.55f), angle,
                        new Vector2(0.5f), new Vector2(len, 1.6f), SpriteEffects.None, 0f);
                }
            }

            // 第二道细环：相位/半径按 identity 抖动
            if (pixel is { IsDisposed: false })
            {
                float wobble = 1.08f + 0.10f * MathF.Sin(Projectile.identity * 1.7f);
                PrimitiveRings.DrawCircle(pixel, screen, radius * wobble, RimColor * (fade * 0.45f), 1.1f);
            }

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }

        private void DrawFallbackBurst(float radius, int healedFlowers)
        {
            Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
            Texture2D pixel = ProceduralNoises.PixelationNoise;
            if (bloom is null || bloom.IsDisposed || pixel is null || pixel.IsDisposed)
                return;

            float t = Progress;
            float fade = 1f - t;

            Vector2 screen = Projectile.Center - Main.screenPosition;

            SpriteBatch spriteBatch = Main.spriteBatch;
            Matrix view = Main.GameViewMatrix.TransformationMatrix;
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, view);

            // 中心闪光：前 40% 寿命最亮，快速衰减
            float flashFade = MathHelper.Clamp(fade * 1.6f, 0f, 1f);
            float flashScale = radius * 1.75f * MathHelper.Lerp(0.7f, 1.05f, t) / bloom.Width;
            spriteBatch.Draw(bloom, screen, null, CoreColor * (0.55f * flashFade),
                0f, bloom.Size() * 0.5f, flashScale, SpriteEffects.None, 0f);

            // 外扩冲击环（比判定圈略大一点点就够，别让相邻两发糊成一团）
            float ringRadius = MathHelper.Lerp(10f, radius * 1.25f, 1f - fade * fade);
            float ringThickness = MathHelper.Lerp(5.5f, 1.2f, t);
            PrimitiveRings.DrawCircle(pixel, screen, ringRadius, RimColor * (0.85f * fade), ringThickness);
            PrimitiveRings.DrawCircle(pixel, screen, ringRadius * 0.66f, CoreColor * (0.6f * fade), ringThickness * 0.7f);

            if (healedFlowers > 0)
            {
                float healRadius = MathHelper.Lerp(6f, radius * 0.95f, 1f - fade);
                PrimitiveRings.DrawCircle(pixel, screen, healRadius, HealColor * (0.8f * fade), 2.2f);
            }

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }
    }
}
