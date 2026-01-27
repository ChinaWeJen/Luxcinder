using System;
using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.ID;
using Luxcinder.Content.Projectiles.NightmareCore;

namespace Luxcinder.Content.Projectiles
{
    /// <summary>
    /// 强化污魇箭射弹 - 蓄力发射，低重力、追踪、10倍溃烂结算
    /// </summary>
    public class EnhancedCorruptedFilthArrow : ModProjectile
    {
        // 存储武器伤害用于溃烂计算
        public int WeaponDamage { get => (int)Projectile.ai[0]; set => Projectile.ai[0] = value; }

        public override string Texture => "Luxcinder/Content/Projectiles/CorruptedFilthArrowProjectile";

        public override void SetStaticDefaults()
        {
            Main.projFrames[Projectile.type] = 1;
        }

        public override void SetDefaults()
        {
            Projectile.width = 12;
            Projectile.height = 12;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Ranged;
            Projectile.penetrate = 3; // 可穿透3个敌人
            Projectile.timeLeft = 600;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = true;
            Projectile.extraUpdates = 1; // 更快的更新
        }

        public override void AI()
        {
            // 降低重力影响（Y轴朝下为正，所以正值是向下加速）
            Projectile.velocity.Y += 0.03f; // 正常箭矢是0.1f左右

            // 朝向速度方向（贴图朝右，ToRotation() 直接使用即可）
            Projectile.rotation = Projectile.velocity.ToRotation();

            // 轻微追踪逻辑 - 追踪强度随距离增加而减弱
            float maxDetectRadius = 400f;
            float baseLerpFactor = 0.05f; // 基础转向强度

            NPC closestNPC = FindClosestNPC(maxDetectRadius);
            if (closestNPC != null)
            {
                float distance = Vector2.Distance(closestNPC.Center, Projectile.Center);

                // 距离越远，追踪强度越弱（使用反比例关系）
                // 距离50像素时：lerpFactor ≈ 0.05
                // 距离200像素时：lerpFactor ≈ 0.0125
                // 距离400像素时：lerpFactor ≈ 0.00625
                float distanceFactor = 50f / Math.Max(50f, distance);
                float lerpFactor = baseLerpFactor * distanceFactor;

                float projSpeed = Projectile.velocity.Length();
                Vector2 desiredVelocity = (closestNPC.Center - Projectile.Center).SafeNormalize(Vector2.Zero) * projSpeed;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desiredVelocity, lerpFactor);
            }

            // 紫色拖尾粒子 - 更强烈
            if (Main.rand.NextBool(1))
            {
                Dust dust = Dust.NewDustDirect(
                    Projectile.position,
                    Projectile.width,
                    Projectile.height,
                    DustID.PurpleTorch,
                    Projectile.velocity.X * 0.1f,
                    Projectile.velocity.Y * 0.1f,
                    100,
                    default,
                    1.3f
                );
                dust.noGravity = true;
                dust.velocity *= 0.2f;
            }

            // 额外腐化粒子
            if (Main.rand.NextBool(3))
            {
                Dust dust2 = Dust.NewDustDirect(
                    Projectile.position,
                    Projectile.width,
                    Projectile.height,
                    DustID.Corruption,
                    0,
                    0,
                    150,
                    default,
                    1.1f
                );
                dust2.noGravity = true;
            }
        }

        private NPC FindClosestNPC(float maxDetectDistance)
        {
            NPC closestNPC = null;
            float sqrMaxDetectDistance = maxDetectDistance * maxDetectDistance;

            for (int k = 0; k < Main.maxNPCs; k++)
            {
                NPC target = Main.npc[k];
                if (target.CanBeChasedBy())
                {
                    float sqrDistanceToTarget = Vector2.DistanceSquared(target.Center, Projectile.Center);

                    if (sqrDistanceToTarget < sqrMaxDetectDistance)
                    {
                        sqrMaxDetectDistance = sqrDistanceToTarget;
                        closestNPC = target;
                    }
                }
            }

            return closestNPC;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            // 获取溃烂系统
            var decaySystem = target.GetGlobalNPC<DecaySystemGlobalNPC>();

            // 使用存储的武器伤害
            int weaponDmg = WeaponDamage > 0 ? WeaponDamage : hit.SourceDamage;

            // 检查是否已有溃烂
            if (decaySystem.HasDecay())
            {
                // 10倍结算伤害并清除溃烂
                decaySystem.TriggerEnhancedSettlement(target);
            }
            else
            {
                // 没有溃烂，正常添加
                decaySystem.ApplyDecay(target, weaponDmg, Projectile.owner);
            }
        }

        public override void OnKill(int timeLeft)
        {
            // 消失时的强力粒子效果
            for (int i = 0; i < 12; i++)
            {
                Dust dust = Dust.NewDustDirect(
                    Projectile.position,
                    Projectile.width,
                    Projectile.height,
                    DustID.PurpleTorch,
                    Main.rand.NextFloat(-3f, 3f),
                    Main.rand.NextFloat(-3f, 3f),
                    100,
                    default,
                    1.5f
                );
                dust.noGravity = true;
            }
        }

        public override Color? GetAlpha(Color lightColor)
        {
            // 更强烈的紫色调
            return new Color(220, 150, 255, 180);
        }
    }
}
