using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.Audio;

namespace Luxcinder.Content.Projectiles.Bosses
{
    public class IceDomain : ModProjectile
    {
        public override void SetStaticDefaults()
        {
            Main.projFrames[Projectile.type] = 1;
        }

        public override void SetDefaults()
        {
            Projectile.width = 100;
            Projectile.height = 100;
            Projectile.hostile = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 300; // 5秒持续时间
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.alpha = 100;
        }

        public override void AI()
        {
            // 随时间扩大
            float scaleFactor = 1f + (1f - Projectile.timeLeft / 300f) * 2f;
            Projectile.scale = scaleFactor;
            Projectile.width = (int)(100 * scaleFactor);
            Projectile.height = (int)(100 * scaleFactor);

            // 华丽粒子效果
            if (Main.rand.NextBool(5))
            {
                Vector2 randomPos = Projectile.Center + 
                    Vector2.UnitX.RotatedByRandom(MathHelper.TwoPi) * 
                    Main.rand.NextFloat(0, Projectile.width * 0.5f);
                
                Dust.NewDustPerfect(randomPos, DustID.IceTorch, 
                    Vector2.Zero, 0, default, Main.rand.NextFloat(1.5f, 2.5f));
            }

            // 领域边缘的冰晶效果
            if (Main.rand.NextBool(10))
            {
                Vector2 edgePos = Projectile.Center + 
                    Vector2.UnitX.RotatedByRandom(MathHelper.TwoPi) * 
                    Projectile.width * 0.5f;
                
                Dust.NewDustPerfect(edgePos, DustID.Ice, 
                    Vector2.UnitY * -Main.rand.NextFloat(1f, 3f), 
                    0, default, Main.rand.NextFloat(1f, 1.5f));
            }
        }

        // public override void OnHitPlayer(Player target, Player.HurtInfo info)
        // {
        //     // 添加减速debuff
        //     target.AddBuff(ModContent.BuffType<Buffs.IceSlow>(), 180);
        // }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            // 圆形碰撞检测
            float radius = Projectile.width * 0.5f;
            Vector2 circleCenter = new Vector2(Projectile.Center.X, Projectile.Center.Y);
            Vector2 rectangleCenter = new Vector2(targetHitbox.X + targetHitbox.Width / 2, targetHitbox.Y + targetHitbox.Height / 2);
            
            // 计算矩形和圆形中心的距离
            float distanceX = Math.Abs(circleCenter.X - rectangleCenter.X);
            float distanceY = Math.Abs(circleCenter.Y - rectangleCenter.Y);

            // 如果圆形中心在矩形内
            if (distanceX <= targetHitbox.Width / 2 && distanceY <= targetHitbox.Height / 2)
                return true;

            // 检查圆形是否与矩形边相交
            if (distanceX > targetHitbox.Width / 2 + radius || distanceY > targetHitbox.Height / 2 + radius)
                return false;

            if (distanceX <= targetHitbox.Width / 2 || distanceY <= targetHitbox.Height / 2)
                return true;

            // 检查圆形是否与矩形角相交
            float cornerDistanceSq = (distanceX - targetHitbox.Width / 2) * (distanceX - targetHitbox.Width / 2) +
                                   (distanceY - targetHitbox.Height / 2) * (distanceY - targetHitbox.Height / 2);

            return cornerDistanceSq <= radius * radius;
        }

        [Obsolete]
        public override void OnKill(int timeLeft)
        {
            // 领域消失音效
            // SoundEngine.PlaySound(new SoundStyle("Luxcinder/Sounds/IceBreak") 
            // {
            //     Volume = 0.8f,
            //     PitchVariance = 0.3f
            // }, Projectile.Center);

            // 大范围破碎效果
            for (int i = 0; i < 50; i++)
            {
                Vector2 velocity = Vector2.UnitX.RotatedByRandom(MathHelper.TwoPi) * 
                    Main.rand.NextFloat(3f, 8f);
                
                Dust.NewDustPerfect(Projectile.Center, DustID.Ice, velocity, 
                    0, default, Main.rand.NextFloat(1.2f, 2f));
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            // 自定义绘制使领域看起来更透明
            lightColor = Color.Lerp(lightColor, Color.White, 0.8f);
            lightColor.A = (byte)(Projectile.alpha * 0.6f);
            return true;
        }
    }
}