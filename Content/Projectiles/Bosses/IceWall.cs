using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Projectiles.Bosses
{
    public class IceWall : ModProjectile
    {
        public override void SetStaticDefaults()
        {
            Main.projFrames[Projectile.type] = 6;
        }

        public override void SetDefaults()
        {
            Projectile.width = 30;
            Projectile.height = 120;
            Projectile.hostile = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 480; // 8秒持续时间
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.alpha = 50;
        }

        public override void AI()
        {
            // 缓慢上升动画
            Projectile.position.Y -= 0.5f;

            // 帧动画
            if (++Projectile.frameCounter >= 7)
            {
                Projectile.frameCounter = 0;
                if (++Projectile.frame >= Main.projFrames[Projectile.type])
                {
                    Projectile.frame = 0;
                }
            }

            // 消失前闪烁效果
            if (Projectile.timeLeft < 60)
            {
                Projectile.alpha = (int)(255 * (1f - Projectile.timeLeft / 60f));
            }

            // 冰雾粒子效果
            if (Main.rand.NextBool(10))
            {
                Dust.NewDustPerfect(Projectile.Center + new Vector2(0, Main.rand.Next(-50, 50)), 
                    DustID.Cloud, Vector2.UnitY * -Main.rand.NextFloat(0.5f, 1.5f), 
                    150, Color.LightBlue, Main.rand.NextFloat(0.8f, 1.2f));
            }
        }

        [Obsolete]
        public override void OnKill(int timeLeft)
        {
            // 冰墙破碎效果
            for (int i = 0; i < 20; i++)
            {
                Dust.NewDustPerfect(Projectile.Center, DustID.Ice, 
                    Vector2.UnitX.RotatedByRandom(MathHelper.TwoPi) * Main.rand.NextFloat(3f, 6f));
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            // 自定义绘制使冰墙看起来更透明
            lightColor = Color.Lerp(lightColor, Color.White, 0.7f);
            lightColor.A = (byte)(Projectile.alpha * 0.7f);
            return true;
        }
    }
}