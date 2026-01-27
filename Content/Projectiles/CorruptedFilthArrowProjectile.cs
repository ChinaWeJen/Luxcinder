using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.ID;
using Luxcinder.Content.Projectiles.NightmareCore;

namespace Luxcinder.Content.Projectiles
{
    /// <summary>
    /// 污魇箭射弹 - 命中敌人造成溃烂debuff
    /// </summary>
    public class CorruptedFilthArrowProjectile : ModProjectile
    {
        // 存储武器伤害用于溃烂计算
        public int WeaponDamage { get => (int)Projectile.ai[0]; set => Projectile.ai[0] = value; }

        public override void SetStaticDefaults()
        {
            Main.projFrames[Projectile.type] = 1;
        }

        public override void SetDefaults()
        {
            Projectile.width = 10;
            Projectile.height = 10;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Ranged;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 600;
            Projectile.ignoreWater = false;
            Projectile.tileCollide = true;
            Projectile.aiStyle = 1; // 箭矢AI
            Projectile.arrow = true;
            AIType = ProjectileID.WoodenArrowFriendly;
        }

        public override void AI()
        {
            // 朝向速度方向（贴图朝右，ToRotation() 直接使用即可）
            Projectile.rotation = Projectile.velocity.ToRotation();

            // 紫色拖尾粒子
            if (Main.rand.NextBool(2))
            {
                Dust dust = Dust.NewDustDirect(
                    Projectile.position,
                    Projectile.width,
                    Projectile.height,
                    DustID.Corruption,
                    Projectile.velocity.X * 0.2f,
                    Projectile.velocity.Y * 0.2f,
                    150,
                    default,
                    0.9f
                );
                dust.noGravity = true;
                dust.velocity *= 0.3f;
            }
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            // 获取溃烂系统
            var decaySystem = target.GetGlobalNPC<DecaySystemGlobalNPC>();

            // 使用存储的武器伤害，如果没有则使用命中伤害
            int weaponDmg = WeaponDamage > 0 ? WeaponDamage : hit.SourceDamage;

            // 应用溃烂
            decaySystem.ApplyDecay(target, weaponDmg, Projectile.owner);
        }

        public override void OnKill(int timeLeft)
        {
            // 消失时的粒子效果
            for (int i = 0; i < 6; i++)
            {
                Dust dust = Dust.NewDustDirect(
                    Projectile.position,
                    Projectile.width,
                    Projectile.height,
                    DustID.Corruption,
                    Main.rand.NextFloat(-2f, 2f),
                    Main.rand.NextFloat(-2f, 2f),
                    100,
                    default,
                    1.2f
                );
                dust.noGravity = true;
            }
        }

        public override Color? GetAlpha(Color lightColor)
        {
            // 轻微的紫色调
            return new Color(200, 180, 255, 200);
        }
    }
}
