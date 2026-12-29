using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using ReLogic.Content;
using Luxcinder.Assets.Register;
using Luxcinder.Content.Players;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Particles;

namespace Luxcinder.Content.Projectiles.Mission
{
    /// <summary>
    /// 源灵之箭 - 无 png，纯程序绘制的金白灵光箭。
    /// 蓄力比例从 ai[0] 读入（0 ~ 1），用来决定亮度/长度/穿透档位。
    /// </summary>
    public class SourceSpiritArrow : ModProjectile
    {
        public override string Texture => "Luxcinder/Common/Empty"; // 空贴图：本体完全程序绘制

        /// <summary>归一化蓄力比例（0 = 轻点，1 = 满蓄）。</summary>
        /// <remarks>
        /// 读取 localAI[1]：OnSpawn 时从 ai[0] 播种一次，之后不受箭矢 AI 改动影响。
        /// </remarks>
        public float ChargeRatio => MathHelper.Clamp(Projectile.localAI[1], 0f, 1f);

        private bool IsFullCharge => ChargeRatio > 0.75f;

        /// <summary>拖尾头部收尖长度（占全长的比例）：0 处宽度/亮度为 0，快速展开成椭圆拖尾。</summary>
        private const float TrailHeadFraction = 0.05f;

        private static float TrailHeadGrow(float completionRatio)
            => MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(completionRatio / TrailHeadFraction, 0f, 1f));

        private static readonly SoundStyle BurstHitSound = new("Luxcinder/Assets/Sounds/Weapons/SourceSpiritHit")
        {
            Volume = 0.7f,
            PitchVariance = 0.08f,
            MaxInstances = 3
        };

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.TrailCacheLength[Type] = 20;
            ProjectileID.Sets.TrailingMode[Type] = 2;
        }

        public override void OnSpawn(IEntitySource source)
        {
            // 播种轨迹：否则带子从世界原点甩过来（教材 MaliceBullet.cs:46-51）
            for (int i = 0; i < Projectile.oldPos.Length; i++)
                Projectile.oldPos[i] = Projectile.position;

            // 播种蓄力档位（ai[0] 由 SourceSpiritCharge 传入）
            Projectile.localAI[1] = MathHelper.Clamp(Projectile.ai[0], 0f, 1f);

            // 三连发：命中即止，不穿透（charge == 0 就是左键那路；蓄力箭保留穿透）
            if (Projectile.localAI[1] <= 0f)
                Projectile.penetrate = 1;

            // 射程统一 100 格 = 1600px。
            // 寿命按弹速换算：timeLeft = 距离 ÷ 每帧速度 × 每帧 Update 次数(extraUpdates+1 = 2)
            //   三连发 15px/帧 → 1600 ÷ 15 × 2 ≈ 214
            //   蓄力箭 40px/帧 → 1600 ÷ 40 × 2 = 80
            // 三连发的 charge 传 0，蓄力箭最低 0.35，用这一点区分两种箭。
            Projectile.timeLeft = Projectile.localAI[1] > 0f ? 80 : 214;

            base.OnSpawn(source);
        }

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Ranged;
            Projectile.aiStyle = 0;             // 无 AI：灵箭直线飞行，不吃箭矢 AI 的抛物线重力
            Projectile.penetrate = 2;
            Projectile.timeLeft = 120;          // 兜底值，实际寿命在 OnSpawn 里按射手类型换算（100 格）
            Projectile.tileCollide = true;
            // 高速弹体：每帧跑 2 个子步（单步位移 ≤ 20px），否则 40px/帧会直接穿过一格厚的墙
            // （vanilla 的 Collision.TileCollision 只扫当前位置 ±1 格，不做扫掠检测）。
            // 速度在 SourceSpiritCharge.ReleaseSpiritArrow 里按子步数折半传入。
            Projectile.extraUpdates = 1;
        }

        public override void AI()
        {
            Projectile.localAI[0]++; // 存活帧数，供出场淡入使用
            Projectile.rotation = Projectile.velocity.ToRotation(); // aiStyle 0 不再替我们转朝向

            float ratio = ChargeRatio;
            float lightStrength = 0.45f + 0.75f * ratio;
            Lighting.AddLight(Projectile.Center,
                SourceSpiritColors.Primary.ToVector3() * lightStrength);

            //  满蓄附加：穿透 +1
            if (IsFullCharge)
                Projectile.penetrate = Math.Max(Projectile.penetrate, 3);

            //  金色尘尾
            if (Main.rand.NextBool(2))
            {
                Vector2 back = -Projectile.velocity.SafeNormalize(Vector2.UnitX);
                Dust d = Dust.NewDustPerfect(
                    Projectile.Center + back * Main.rand.NextFloat(2f, 12f) + Main.rand.NextVector2Circular(3f, 3f),
                    DustID.GoldCoin,
                    back * Main.rand.NextFloat(0.4f, 1.4f),
                    100,
                    SourceSpiritColors.Soft,
                    Main.rand.NextFloat(0.6f, 1.1f) * (0.6f + 0.4f * ratio));
                d.noGravity = true;
            }

            //  满蓄轻微追踪
            if (IsFullCharge)
            {
                NPC target = FindClosestNPC(300f);
                if (target is not null)
                {
                    float speed = Projectile.velocity.Length();
                    Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.Zero) * speed;
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.011f);
                }
            }
        }

        private NPC FindClosestNPC(float maxDetectDistance)
        {
            NPC closest = null;
            float best = maxDetectDistance * maxDetectDistance;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.CanBeChasedBy())
                    continue;

                float dist = Vector2.DistanceSquared(npc.Center, Projectile.Center);
                if (dist >= best)
                    continue;

                best = dist;
                closest = npc;
            }

            return closest;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D flare = LuxTexture.Particle_FusableBall.Value;
            Texture2D orb = LuxTexture.Particle_ShinyOrb.Value;
            if (flare is null || flare.IsDisposed)
                return false;

            float ratio = ChargeRatio;
            float enter = Utils.GetLerpValue(0f, 20f, Projectile.localAI[0], true); // extraUpdates=1，1 帧跑 2 次
            Vector2 center = Projectile.Center - Main.screenPosition;
            float rot = Projectile.velocity.ToRotation();

            SpriteBatch sb = Main.spriteBatch;
            sb.End();

            // 拖尾带子
            Effect trailEffect = LuxShader.FilthArrow;
            if (trailEffect is { IsDisposed: false })
            {
                Texture2D noise = TextureCache.Get("Luxcinder/Assets/Textures/SoftNoise");

                // 头部从 0 宽/0 亮在极短比例内展开，避免 FilthArrow 在子弹中心留下平头切口
                LuxPrimitiveTrail trail = new(
                    completionRatio => MathHelper.SmoothStep(11f, 2f, completionRatio) * TrailHeadGrow(completionRatio)
                        * (0.25f + 0.75f * enter) * (0.8f + 0.5f * ratio),
                    completionRatio => Color.Lerp(SourceSpiritColors.Primary, SourceSpiritColors.Core, 1f - completionRatio)
                        * ((1f - completionRatio * 0.85f) * enter * TrailHeadGrow(completionRatio)),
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

            //  外层光晕椭圆（纹理横轴天然朝右，直接对准飞行方向，不需要 +PiOver2）
            float grow = 0.85f + 0.35f * ratio;
            sb.Draw(flare, center, null,
                SourceSpiritColors.Primary * (0.55f + 0.35f * ratio) * enter,
                rot, flare.Size() * 0.5f,
                new Vector2(0.35f, 0.09f) * grow, SpriteEffects.None, 0f);

            // 内层白芯
            sb.Draw(flare, center, null,
                SourceSpiritColors.Core * (0.65f + 0.30f * ratio) * enter,
                rot, flare.Size() * 0.5f,
                new Vector2(0.24f, 0.045f) * grow, SpriteEffects.None, 0f);

            // 箭尖高光（收尖的"引灵"点）
            if (orb is { IsDisposed: false })
            {
                Vector2 tip = center + rot.ToRotationVector2() * 16f;
                float tipScale = 0.10f + 0.10f * ratio;
                sb.Draw(orb, tip, null,
                    SourceSpiritColors.Core * (0.75f * enter),
                    0f, orb.Size() * 0.5f, tipScale, SpriteEffects.None, 0f);
            }

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

            return false;
        }

        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            if (ChargeRatio > 0f)   // 蓄力箭不吃衰减
                return;

            SourceSpiritFocusPlayer focus = Main.player[Projectile.owner].GetModPlayer<SourceSpiritFocusPlayer>();
            modifiers.FinalDamage *= focus.GetDamageMultiplier(target.whoAmI);
            focus.RegisterHit(target.whoAmI);
        }

        private void SpawnImpactBurst(Vector2 position, Vector2 direction, float power)
        {
            int count = (int)MathHelper.Lerp(3f, 8f, power);

            for (int i = 0; i < count; i++)
            {
                new ShinyOrbParticle(
                    position,
                    direction.RotatedByRandom(1.2f) * Main.rand.NextFloat(1.2f, 3.6f),
                    SourceSpiritColors.Soft,
                    Main.rand.Next(10, 16),
                    Main.rand.NextFloat(0.35f, 0.65f)).Spawn();
            }

            for (int i = 0; i < count; i++)
            {
                Vector2 d = Main.rand.NextVector2Unit();
                Dust dust = Dust.NewDustPerfect(
                    position + d * Main.rand.NextFloat(2f, 10f),
                    DustID.GoldCoin,
                    d * Main.rand.NextFloat(1.2f, 3f),
                    100,
                    SourceSpiritColors.Soft,
                    Main.rand.NextFloat(0.6f, 1.1f));
                dust.noGravity = true;
            }

            Lighting.AddLight(position, SourceSpiritColors.Primary.ToVector3() * (0.6f + 0.4f * power));
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            SpawnImpactBurst(Projectile.Center, dir, IsFullCharge ? 1f : 0.45f);
            impactBurstSpawned = true;

            // 左键三连发：每命中一次播一声（charge == 0 就是连射那路）
            if (ChargeRatio <= 0f)
                SoundEngine.PlaySound(BurstHitSound, Projectile.Center);

            if (IsFullCharge)
                SoundEngine.PlaySound(SoundID.Item9 with { Pitch = 0.35f, Volume = 0.6f }, Projectile.Center);
        }
        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            Vector2 dir = oldVelocity.SafeNormalize(Vector2.UnitX);
            SpawnImpactBurst(Projectile.Center, dir, IsFullCharge ? 0.7f : 0.4f);
            impactBurstSpawned = true;
            return true; // 立即消失
        }

        /// <summary>命中/撞墙已经炸过了，OnKill 就不要再来一次。</summary>
        private bool impactBurstSpawned;

        public override void OnKill(int timeLeft)
        {
            if (impactBurstSpawned)
                return;

            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            int count = IsFullCharge ? 4 : 2;

            for (int i = 0; i < count; i++)
            {
                new ShinyOrbParticle(
                    Projectile.Center,
                    dir.RotatedByRandom(1.4f) * Main.rand.NextFloat(1f, 3f),
                    SourceSpiritColors.Soft,
                    Main.rand.Next(10, 15),
                    Main.rand.NextFloat(0.3f, 0.55f)).Spawn();
            }
        }
    }
}
