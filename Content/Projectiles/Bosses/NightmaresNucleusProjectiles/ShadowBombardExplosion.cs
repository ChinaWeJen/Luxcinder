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

        /// <summary>三种爆炸花纹的主/辅色（0=环爆 1=星芒 2=涡旋）。</summary>
        private static readonly Color[] PatternPrimary =
        {
            new(224, 132, 255),
            new(255, 96, 224),
            new(120, 180, 255)
        };

        private static readonly Color[] PatternSecondary =
        {
            new(120, 60, 200),
            new(255, 170, 255),
            new(80, 220, 255)
        };

        private int PatternIndex => Math.Clamp((int)Projectile.ai[2], 0, 2);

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
                int pattern = PatternIndex;
                EmitBurstDust(radius, healedFlowers, pattern);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.42f, PitchVariance = 0.16f }, Projectile.Center);
                    ScreenShakeSystem.ShakeAt(Projectile.Center, 2.8f + pattern * 0.8f, 900f);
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

        /// <summary>Shader 版爆炸（BombardBurst.fx）：白热核 + 双圈串珠 + 火星。</summary>
        private bool TryDrawShaderBurst(float progress, float radius, int healedFlowers)
        {
            Effect effect = LuxShader.BombardBurst;
            Texture2D noise = LuxNoiseTextures.Soft;
            if (effect is null || effect.IsDisposed || noise is null || noise.IsDisposed)
                return false;

            if (_whitePixel is null || _whitePixel.IsDisposed)
            {
                _whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
                _whitePixel.SetData(new[] { Color.White });
            }

            const float margin = 40f;
            // 1.5 倍余量：shader 里的外圈珠 + 火星必须落在四边形内，否则边缘会切出直边
            float sizePx = (radius * 2.05f + margin) * 1.5f;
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
                ? new Color(150, 255, 180).ToVector3()
                : new Color(224, 132, 255).ToVector3();
            Vector3 secondary = healedFlowers > 0
                ? new Color(40, 160, 90).ToVector3()
                : new Color(122, 62, 200).ToVector3();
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

        private void EmitBurstDust(float radius, int healedFlowers, int pattern)
        {
            if (Main.dedServ)
                return;

            // 主爆碎屑：数量按花纹略变
            int count = pattern == 1 ? 30 : 26;
            for (int i = 0; i < count; i++)
            {
                Vector2 dir = Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2();
                Vector2 pos = Projectile.Center + dir * Main.rand.NextFloat(radius * 0.12f, radius * 0.95f);
                Vector2 vel = dir * Main.rand.NextFloat(1.4f, 5.2f) + new Vector2(0f, -1.6f);

                int type = pattern switch
                {
                    1 => Main.rand.NextBool(3) ? DustID.Shadowflame : DustID.PurpleTorch,
                    2 => Main.rand.NextBool(4) ? DustID.Corruption : DustID.PurpleTorch,
                    _ => Main.rand.NextBool(3) ? DustID.Corruption : DustID.PurpleTorch
                };

                Dust dust = Dust.NewDustPerfect(pos, type, vel, 90, default, Main.rand.NextFloat(0.9f, 1.55f));
                dust.noGravity = true;
            }

            // 慢速余烬：更大、更飘
            for (int i = 0; i < 10; i++)
            {
                Vector2 dir = Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2();
                Vector2 pos = Projectile.Center + dir * Main.rand.NextFloat(radius * 0.3f, radius * 1.05f);
                Vector2 vel = dir * Main.rand.NextFloat(0.5f, 1.6f) + new Vector2(0f, -0.8f);
                Dust dust = Dust.NewDustPerfect(pos, DustID.Shadowflame, vel, 70, default, Main.rand.NextFloat(1.1f, 1.8f));
                dust.noGravity = true;
            }

            if (healedFlowers <= 0)
                return;

            for (int i = 0; i < 14; i++)
            {
                Vector2 dir = Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2();
                Vector2 pos = Projectile.Center + dir * Main.rand.NextFloat(radius * 0.55f, radius * 1.15f);
                Vector2 vel = dir * Main.rand.NextFloat(0.6f, 2.0f) + new Vector2(0f, -1.2f);
                Dust dust = Dust.NewDustPerfect(pos, DustID.GreenTorch, vel, 70, default, Main.rand.NextFloat(0.8f, 1.3f));
                dust.noGravity = true;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            float radius = Projectile.ai[0] > 0f ? Projectile.ai[0] : ShadowBombardStrike.RadiusPx;
            int healedFlowers = (int)Projectile.ai[1];

            // shader 版负责「白热核 + 双圈串珠」；拿不到 shader 时才退回贴图拼的珠环
            bool shaderDrawn = TryDrawShaderBurst(Progress, radius, healedFlowers);
            if (!shaderDrawn)
                DrawFallbackBurst(radius, healedFlowers);

            DrawExtras(radius, healedFlowers, shaderDrawn);
            return false;
        }

        /// <summary>每发爆炸的花纹：0=环爆、1=星芒、2=涡旋；由轮次决定。</summary>
        private void DrawExtras(float radius, int healedFlowers, bool skipRings)
        {
            float t = Progress;
            float fade = 1f - t;
            if (fade <= 0.02f)
                return;

            Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
            Texture2D pixel = ProceduralNoises.PixelationNoise;
            Texture2D star = KiraStar;
            if (bloom is not { IsDisposed: false } || pixel is not { IsDisposed: false })
                return;

            int pattern = PatternIndex;
            Color primary = healedFlowers > 0 ? HealColor : PatternPrimary[pattern];
            Color secondary = healedFlowers > 0 ? new Color(190, 255, 210) : PatternSecondary[pattern];

            Vector2 screen = Projectile.Center - Main.screenPosition;
            SpriteBatch spriteBatch = Main.spriteBatch;
            Matrix view = Main.GameViewMatrix.TransformationMatrix;

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, view);

            // 公共白热核：大晕 → 中核 → 极亮小核（shader 已画核，这里只在兜底时补）
            float flash = MathHelper.Clamp(1f - t * 3.2f, 0f, 1f);
            if (!skipRings && flash > 0.01f)
            {
                spriteBatch.Draw(bloom, screen, null, primary * (0.45f * flash), 0f,
                    bloom.Size() * 0.5f, radius * 1.35f / bloom.Width, SpriteEffects.None, 0f);
                spriteBatch.Draw(bloom, screen, null, Color.White * (0.85f * flash), 0f,
                    bloom.Size() * 0.5f, radius * 0.55f / bloom.Width, SpriteEffects.None, 0f);
                spriteBatch.Draw(bloom, screen, null, Color.White * (0.95f * flash), 0f,
                    bloom.Size() * 0.5f, radius * 0.24f / bloom.Width, SpriteEffects.None, 0f);
            }

            float time = Main.GlobalTimeWrappedHourly;

            switch (pattern)
            {
                case 0:
                    DrawRingPattern(spriteBatch, bloom, pixel, star, screen, radius, t, fade, primary, secondary, time, skipRings);
                    break;
                case 1:
                    DrawRayPattern(spriteBatch, bloom, pixel, star, screen, radius, t, fade, primary, secondary, time, skipRings);
                    break;
                default:
                    DrawVortexPattern(spriteBatch, bloom, pixel, star, screen, radius, t, fade, primary, secondary, time, skipRings);
                    break;
            }

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }

        private static float EaseOut(float t, float power)
            => 1f - MathF.Pow(1f - MathHelper.Clamp(t, 0f, 1f), power);

        /// <summary>
        /// 串珠光环：一圈大小不一、各自呼吸发亮的珠子（外晕 + 白热珠 + 偶发星芒），
        /// 参考图里那种"圆不是线，是一串光点"的爆点轮廓。
        /// </summary>
        private static void DrawBeadRing(SpriteBatch sb, Texture2D bloom, Texture2D star, Vector2 center,
            float radius, int count, float beadPx, Color glowColor, Color coreColor, float alpha,
            float time, int seed, float spin, float jitter)
        {
            if (count <= 2 || beadPx <= 0.2f || alpha <= 0.01f)
                return;

            Vector2 bloomOrigin = bloom.Size() * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float angle = MathHelper.TwoPi * i / count + spin;
                float wobble = MathF.Sin(time * 9.3f + i * 2.37f + seed * 0.7f) * jitter;
                Vector2 pos = center + angle.ToRotationVector2() * (radius + wobble);

                float pulse = 0.72f + 0.28f * MathF.Sin(time * 11f + i * 1.73f + seed);
                float bead = beadPx * pulse;

                sb.Draw(bloom, pos, null, glowColor * (alpha * 0.55f), 0f, bloomOrigin,
                    bead * 2.8f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, pos, null, coreColor * (alpha * 0.95f), 0f, bloomOrigin,
                    bead / bloom.Width, SpriteEffects.None, 0f);

                if (star is { IsDisposed: false } && i % 5 == 0)
                {
                    sb.Draw(star, pos, null, coreColor * (alpha * 0.55f), angle + time * 1.6f,
                        star.Size() * 0.5f, bead * 2.2f / star.Width, SpriteEffects.None, 0f);
                }
            }
        }

        /// <summary>花纹 0：多重收缩珠环（shader 在时改由 shader 画）+ 星屑 + 速度线。</summary>
        private void DrawRingPattern(SpriteBatch sb, Texture2D bloom, Texture2D pixel, Texture2D star, Vector2 screen,
            float radius, float t, float fade, Color primary, Color secondary, float time, bool skipRings)
        {
            int seed = Projectile.identity;
            float ease = EaseOut(t, 2.4f);

            for (int i = 0; i < 3 && !skipRings; i++)
            {
                float phase = MathHelper.Clamp(ease - i * 0.14f, 0f, 1f);
                float r = MathHelper.Lerp(radius * 0.22f, radius * (1.05f + i * 0.20f), phase);
                float a = (1f - phase) * (0.62f - i * 0.12f) * fade;
                if (a <= 0.01f)
                    continue;

                int beads = i == 0 ? 40 : i == 1 ? 30 : 22;
                float beadPx = MathHelper.Lerp(5.4f, 2.4f, phase) * (i == 0 ? 1f : 0.78f);
                DrawBeadRing(sb, bloom, star, screen, r, beads, beadPx,
                    secondary, Color.White, a, time, seed, t * 1.1f + i * 0.35f, 1.8f);
            }

            if (star is { IsDisposed: false })
            {
                for (int i = 0; i < 12; i++)
                {
                    float angle = MathHelper.TwoPi * i / 12f + seed * 0.73f + t * 0.5f;
                    Vector2 pos = screen + angle.ToRotationVector2() * radius * (0.35f + 0.95f * ease);
                    float scale = (0.11f + 0.05f * (i % 3)) * (1f - t * 0.35f);
                    sb.Draw(star, pos, null, (i % 2 == 0 ? primary : secondary) * (fade * 0.9f),
                        angle + t * 2.2f, star.Size() * 0.5f, scale, SpriteEffects.None, 0f);
                }
            }

            for (int i = 0; i < 4; i++)
            {
                float angle = MathHelper.TwoPi * i / 4f + seed * 1.31f;
                Vector2 dir = angle.ToRotationVector2();
                Vector2 start = screen + dir * radius * (0.25f + 0.5f * ease);
                DrawLine(sb, pixel, start, start + dir * radius * (0.45f + 0.25f * (1f - t)),
                    secondary * (fade * 0.5f), 1.6f);
            }
        }

        /// <summary>花纹 1：长星芒 + 两道主耀斑 + 一道珠环（shader 在时珠子交给 shader）。</summary>
        private void DrawRayPattern(SpriteBatch sb, Texture2D bloom, Texture2D pixel, Texture2D star,
            Vector2 screen, float radius, float t, float fade, Color primary, Color secondary, float time,
            bool skipRings)
        {
            int seed = Projectile.identity;
            float ease = EaseOut(t, 2.0f);

            for (int k = 0; k < 2; k++)
            {
                float flareAngle = seed * 0.11f + k * MathHelper.PiOver2;
                float flareLen = radius * (2.0f + 0.35f * ease);
                sb.Draw(bloom, screen, null, primary * (fade * 0.35f), flareAngle,
                    bloom.Size() * 0.5f, new Vector2(flareLen, radius * 0.30f) / bloom.Size(),
                    SpriteEffects.None, 0f);
            }

            int rays = 18;
            for (int i = 0; i < rays; i++)
            {
                float angle = MathHelper.TwoPi * i / rays + seed * 0.37f;
                Vector2 dir = angle.ToRotationVector2();
                Vector2 start = screen + dir * (radius * 0.14f);
                Vector2 end = screen + dir * radius * (0.85f + 0.55f * (i % 3)) * (0.45f + 0.55f * ease);
                Color col = (i % 3 == 0 ? primary : secondary) * (fade * 0.8f);
                DrawLine(sb, pixel, start, end, col, i % 3 == 0 ? 2.6f : 1.4f);
            }

            if (star is { IsDisposed: false })
            {
                for (int i = 0; i < 10; i++)
                {
                    float angle = MathHelper.TwoPi * i / 10f + seed * 0.91f;
                    Vector2 tip = screen + angle.ToRotationVector2()
                        * radius * (1.1f + 0.4f * (i % 2)) * (0.5f + 0.5f * ease);
                    sb.Draw(star, tip, null, primary * (fade * 0.85f), angle + t * 3.1f,
                        star.Size() * 0.5f, 0.16f + 0.05f * (i % 3), SpriteEffects.None, 0f);
                }
            }

            if (!skipRings)
            {
                DrawBeadRing(sb, bloom, star, screen,
                    radius * MathHelper.Lerp(0.7f, 1.25f, ease), 34, 4.2f * (1f - ease * 0.35f),
                    secondary, Color.White, fade * 0.75f, time, seed, t * 1.4f, 1.6f);
            }
        }

        /// <summary>花纹 2：三臂旋涡 + 双珠环（shader 在时珠子交给 shader）+ 旋转星。</summary>
        private void DrawVortexPattern(SpriteBatch sb, Texture2D bloom, Texture2D pixel, Texture2D star, Vector2 screen,
            float radius, float t, float fade, Color primary, Color secondary, float time, bool skipRings)
        {
            int seed = Projectile.identity;
            float ease = EaseOut(t, 2.2f);

            for (int arm = 0; arm < 3; arm++)
            {
                for (int seg = 0; seg < 8; seg++)
                {
                    float a1 = arm * MathHelper.TwoPi / 3f + seg * 0.26f + t * 2.4f;
                    float r = radius * (0.16f + 0.12f * seg) * (0.45f + 0.55f * ease);
                    Vector2 p1 = screen + a1.ToRotationVector2() * r;
                    float a2 = a1 + 0.22f;
                    Vector2 p2 = screen + a2.ToRotationVector2() * (r + radius * 0.10f);
                    Color col = (seg % 2 == 0 ? secondary : primary) * (fade * 0.55f);
                    DrawLine(sb, pixel, p1, p2, col, 2.4f);

                    if (star is { IsDisposed: false } && seg % 3 == 0)
                    {
                        sb.Draw(star, p2, null, primary * (fade * 0.55f), a2,
                            star.Size() * 0.5f, 0.08f + 0.02f * (seg % 3), SpriteEffects.None, 0f);
                    }
                }
            }

            if (!skipRings)
            {
                float ringR = radius * MathHelper.Lerp(0.55f, 1.15f, ease);
                DrawBeadRing(sb, bloom, star, screen, ringR, 36, 4.4f * (1f - ease * 0.3f),
                    secondary, Color.White, fade * 0.8f, time, seed, -t * 1.6f, 1.7f);
                DrawBeadRing(sb, bloom, star, screen, ringR * 0.62f, 24, 3.0f * (1f - ease * 0.3f),
                    primary, Color.White, fade * 0.6f, time, seed + 7, t * 1.2f, 1.2f);
            }
        }

            if (star is { IsDisposed: false })
            {
                float spin = t * 4.5f + seed * 0.4f;
                sb.Draw(star, screen, null, Color.White * (fade * 0.85f), spin,
                    star.Size() * 0.5f, 0.30f + 0.18f * fade, SpriteEffects.None, 0f);
            }
        }

        private static void DrawLine(SpriteBatch sb, Texture2D pixel, Vector2 a, Vector2 b, Color color, float thickness)
        {
            Vector2 diff = b - a;
            if (diff.LengthSquared() < 0.01f)
                return;

            sb.Draw(pixel, a, null, color, diff.ToRotation(), new Vector2(0f, 0.5f),
                new Vector2(diff.Length(), thickness), SpriteEffects.None, 0f);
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
