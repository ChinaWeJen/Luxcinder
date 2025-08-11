using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Projectiles.Bosses
{
    public class HomingIceShard : ModProjectile
    {
        public override void SetStaticDefaults()
        {
            Main.projFrames[Projectile.type] = 1;
        }

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.hostile = true;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 300;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
        }

        public override void AI()
        {
            // 追踪玩家逻辑
            if (Projectile.timeLeft > 150) // 前150帧直线飞行
            {
                Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            }
            else // 后150帧开始追踪
            {
                Player target = Main.player[(int)Projectile.ai[0]];
                if (target.active && !target.dead)
                {
                    Vector2 direction = target.Center - Projectile.Center;
                    direction.Normalize();
                    direction *= 8f; // 追踪速度
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, direction, 0.05f);
                    Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
                }

                // 追踪粒子效果
                if (Main.rand.NextBool(3))
                {
                    Dust.NewDustPerfect(Projectile.Center, DustID.Ice, 
                        Projectile.velocity * 0.5f, 0, default, 1.2f);
                }
            }
        }

        [Obsolete]
        public override void OnKill(int timeLeft)
        {
            // 破碎效果
            for (int i = 0; i < 10; i++)
            {
                Dust.NewDustPerfect(Projectile.Center, DustID.Ice, 
                    Vector2.UnitX.RotatedByRandom(MathHelper.TwoPi) * Main.rand.NextFloat(2f, 4f));
            }
        }
    }
}