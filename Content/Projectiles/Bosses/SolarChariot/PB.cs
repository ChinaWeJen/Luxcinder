using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Projectiles.Bosses.SolarChariot
{
    public class PB : ModProjectile
    {
        public override void SetStaticDefaults()
        {
            Main.projFrames[Projectile.type] = 1; // 单帧动画
            ProjectileID.Sets.TrailCacheLength[Projectile.type] = 5; // 拖尾缓存
            ProjectileID.Sets.TrailingMode[Projectile.type] = 0; // 拖尾模式
        }

        public override void SetDefaults()
        {
            Projectile.width = 16; // 弹幕宽度
            Projectile.height = 16; // 弹幕高度
            Projectile.friendly = false; // 对玩家不友好
            Projectile.hostile = true; // 对玩家敌对
            Projectile.penetrate = 1; // 穿透次数
            Projectile.timeLeft = 600; // 存在时间（10秒）
            Projectile.ignoreWater = true; // 忽略水
            Projectile.tileCollide = true; // 与物块碰撞
             Projectile.light = 0.5f; // 柔和发光效果
            Projectile.alpha = 128; // 半透明效果
            Projectile.velocity *= 2.5f; // 提高移动速度
        }

        public override void AI()
        {
                        // 确保不伤害Boss
            if (Projectile.localNPCImmunity[Main.npc[Projectile.owner].whoAmI] == 0)
            {
                Projectile.localNPCImmunity[Main.npc[Projectile.owner].whoAmI] = 1;
            }

            // 金色发光效果
            Lighting.AddLight(Projectile.Center, 1f, 0.8f, 0.1f);

            // 粒子拖尾
            if (Main.rand.NextBool(5))
            {
                Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.GoldFlame, 0f, 0f, 100, default, 1.5f);
                dust.noGravity = true;
                dust.velocity *= 0.5f;
                
            }

            // 旋转效果（可选）
            Projectile.rotation = Projectile.velocity.ToRotation();
        }

        [Obsolete]
        public override void Kill(int timeLeft)
        {
            // 死亡时的小爆炸效果
            for (int i = 0; i < 10; i++)
            {
                Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.GoldFlame, Projectile.velocity.X * 0.1f, Projectile.velocity.Y * 0.1f, 100, default, 1.5f);
            }
        }

        public override Color? GetAlpha(Color lightColor)
        {
            // 金色高亮
            return new Color(255, 215, 0, 0) * 0.8f;
        }
    }
}
