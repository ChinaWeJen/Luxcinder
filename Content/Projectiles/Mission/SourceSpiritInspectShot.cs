using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Mission
{
    /// <summary>
    /// 源灵之弓 · 检视视觉弹：左键子弹同款金白灵光外观（FilthArrow shader 拖尾 + 光晕 + 白芯 + 箭尖光点），
    /// 无伤害、无碰撞箱。向前飞 10 格（160px）后悬停 2 秒，随后化为星尘消散。
    /// </summary>
    public class SourceSpiritInspectShot : ModProjectile
    {
        private const float TravelDistance = 160f; // 10 格
        private const int HoverFrames = 120;       // 2 秒

        /// <summary>拖尾头部收尖长度（占全长的比例）：0 处宽度/亮度为 0，避免平头切口。</summary>
        private const float TrailHeadFraction = 0.05f;

        private static float TrailHeadGrow(float completionRatio)
            => MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(completionRatio / TrailHeadFraction, 0f, 1f));

        public override string Texture => "Luxcinder/Common/Empty"; // 空贴图：本体完全由 PreDraw 程序绘制

        // 注意：Projectile.maxAI = 3（localAI 只有 0~2），不要碰 localAI[3]。
        private ref float Age => ref Projectile.ai[0];
        private ref float Traveled => ref Projectile.localAI[0];
        private ref float Hovering => ref Projectile.localAI[1];
        private ref float HoverTimer => ref Projectile.localAI[2];

        public override void SetStaticDefaults()
        {
            // 拖尾要读 oldPos：与左键箭同款配置
            ProjectileID.Sets.TrailCacheLength[Type] = 20;
            ProjectileID.Sets.TrailingMode[Type] = 2;
        }

        public override void SetDefaults()
        {
            Projectile.width = 10;
            Projectile.height = 10;
            Projectile.aiStyle = -1;
            Projectile.friendly = false;    // 无伤害
            Projectile.hostile = false;
            Projectile.damage = 0;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false; // 无碰撞箱
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 400;      // 兜底
        }

        public override void OnSpawn(IEntitySource source)
        {
            // 播种轨迹：否则拖尾会从世界原点甩过来
            for (int i = 0; i < Projectile.oldPos.Length; i++)
                Projectile.oldPos[i] = Projectile.position;
        }

        public override void AI()
        {
            Age++;

            // 守卫：Center 落在世界外会让 Lighting.AddLight 内部按格索引越界。
            Vector2 center = Projectile.Center;
            int tileX = (int)(center.X / 16f);
            int tileY = (int)(center.Y / 16f);
            if (!float.IsFinite(center.X) || !float.IsFinite(center.Y) || !WorldGen.InWorld(tileX, tileY, 4))
            {
                Projectile.Kill();
                return;
            }

            Lighting.AddLight(center, SourceSpiritColors.Primary.ToVector3() * 0.55f);

            if (Hovering == 0f)
            {
                Projectile.rotation = Projectile.velocity.ToRotation();
                Traveled += Projectile.velocity.Length();
                if (Traveled >= TravelDistance)
                {
                    Projectile.velocity = Vector2.Zero;
                    Hovering = 1f;
                }
            }
            else
            {
                HoverTimer++;

                // 末尾 24 帧开始"化尘"：一边保持本体，一边逐帧散出光尘
                if (HoverTimer > HoverFrames - 24)
                {
                    int count = HoverTimer > HoverFrames - 8 ? 3 : 1;
                    SourceSpiritInspectVfx.SpawnStarDust(Projectile.Center, count, 5f);
                }

                if (HoverTimer >= HoverFrames)
                {
                    // 最后一刻不缩小，直接炸成一团光尘
                    SourceSpiritInspectVfx.SpawnStarDust(Projectile.Center, 26, 9f);
                    Projectile.Kill();
                    return;
                }
            }

            // 尾迹：每 2 帧撒一粒小光点（与 shader 拖尾叠加）
            if ((int)Age % 2 == 0)
            {
                new ShinyOrbParticle(
                    Projectile.Center - Projectile.rotation.ToRotationVector2() * 6f,
                    Main.rand.NextVector2Circular(0.3f, 0.3f),
                    SourceSpiritColors.Primary,
                    16,
                    0.18f).Spawn();
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D flare = LuxTexture.Particle_FusableBall.Value;
            Texture2D orb = LuxTexture.Particle_ShinyOrb.Value;
            if (flare is null || flare.IsDisposed)
                return false;

            float enter = Utils.GetLerpValue(0f, 18f, Age, true);
            float alpha = enter;

            Vector2 center = Projectile.Center - Main.screenPosition;
            float rot = Projectile.rotation;
            SpriteBatch sb = Main.spriteBatch;
            sb.End();

            // —— shader 拖尾带子（与左键箭同配方，蓄力比固定 0）——
            Effect trailEffect = LuxShader.FilthArrow;
            if (trailEffect is { IsDisposed: false })
            {
                Texture2D noise = TextureCache.Get("Luxcinder/Assets/Textures/SoftNoise");

                // 头部从 0 宽/0 亮在极短比例内展开，避免 FilthArrow 在子弹中心留下平头切口
                LuxPrimitiveTrail trail = new(
                    completionRatio => MathHelper.SmoothStep(10f, 2f, completionRatio) * TrailHeadGrow(completionRatio)
                        * (0.25f + 0.75f * enter) * alpha,
                    completionRatio => Color.Lerp(SourceSpiritColors.Primary, SourceSpiritColors.Core, 1f - completionRatio)
                        * ((1f - completionRatio * 0.85f) * alpha * TrailHeadGrow(completionRatio)),
                    trailEffect,
                    useSmoothening: false);

                // oldPos[0] 在 Update 末尾等于当前位置，和 points[0] 重合；从 oldPos[1] 开始取才是上一帧
                Vector2[] points = new Vector2[Projectile.oldPos.Length];
                points[0] = Projectile.position;
                for (int i = 1; i < points.Length; i++)
                    points[i] = Projectile.oldPos[i];

                trail.Draw(points, Projectile.Size * 0.5f - Main.screenPosition, noise,
                    (float)Main.time * 0.5f + Projectile.whoAmI * 0.37f);
            }

            sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, Main.DefaultSamplerState,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

            // 外层光晕椭圆（纹理横轴朝右，对准飞行方向）
            sb.Draw(flare, center, null,
                SourceSpiritColors.Primary * (0.75f * alpha),
                rot, flare.Size() * 0.5f,
                new Vector2(0.35f, 0.09f), SpriteEffects.None, 0f);

            // 内层白芯
            sb.Draw(flare, center, null,
                SourceSpiritColors.Core * (0.85f * alpha),
                rot, flare.Size() * 0.5f,
                new Vector2(0.24f, 0.045f), SpriteEffects.None, 0f);

            // 箭尖光点
            if (orb is { IsDisposed: false })
            {
                Vector2 tip = center + rot.ToRotationVector2() * 16f;
                sb.Draw(orb, tip, null,
                    SourceSpiritColors.Core * (0.75f * alpha),
                    0f, orb.Size() * 0.5f, 0.10f, SpriteEffects.None, 0f);
            }

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

            return false;
        }
    }
}
