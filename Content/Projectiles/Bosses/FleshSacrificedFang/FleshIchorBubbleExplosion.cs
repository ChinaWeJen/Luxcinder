#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;

public class FleshIchorBubbleExplosion : ModProjectile
{
    private bool _initialized;

    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.None;

    public override void SetDefaults()
    {
        Projectile.width = 10;
        Projectile.height = 10;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 2;
        Projectile.alpha = 255;
    }

    public override void AI()
    {
        if (!_initialized)
        {
            _initialized = true;

            float radiusPx = MathHelper.Clamp(Projectile.ai[0], 16f, 30f * 16f);
            int w = (int)MathF.Round(radiusPx * 2f);
            Vector2 c = Projectile.Center;
            Projectile.width = w;
            Projectile.height = w;
            Projectile.Center = c;

            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item14, Projectile.Center);

            // 视觉口径：红黄两层装饰粒子
            // - 红：数量多、爆炸感、向外扩散、衰减快（BC）
            // - 黄：范围不超过贴图本身大小（<= 命中半径），更“停留”一点
            float yellowRadius = radiusPx;
            float redRadius = yellowRadius * 1.0f;

            // 黄：内层“脓/亮焰”
            for (int i = 0; i < 56; i++)
            {
                Vector2 spawn = Projectile.Center + Main.rand.NextVector2Circular(yellowRadius, yellowRadius);
                Vector2 v = Main.rand.NextVector2Circular(1f, 1f) * Main.rand.NextFloat(0.02f, 0.50f);
                int type = Main.rand.NextBool(4) ? DustID.IchorTorch : DustID.GoldFlame;
                Dust d = Dust.NewDustPerfect(spawn, type, v, Alpha: 0, Scale: Main.rand.NextFloat(2.2f, 3.8f));
                d.noGravity = true;
                d.noLight = false;
                d.velocity *= 0.35f;
                d.color = new Color(255, 200, 70, 255);
                d.fadeIn = Main.rand.NextFloat(1.2f, 2.0f);
                FleshIchorBubbleDustSystem.SetFx(d, ticksLeft: Main.rand.Next(26, 40), scaleMulPerTick: 0.985f);
            }

            // 红：参考“猫咪之刃剑气”——中心出生 + 一圈扩散 + 越扩越慢
            // 口径：
            // - 半径用“速度场”形成，而不是在环上生成
            // - 粒子尺寸逐步变小
            // - 允许下落，但不要出现拖很久的大红圈
            int redCount = 46;
            Vector2 spinning = Terraria.Utils.RotatedByRandom(new Vector2(0f, -8.5f), MathHelper.Pi);
            Vector2 stretch = new Vector2(1.05f, 1.0f);

            for (int i = 0; i < redCount; i++)
            {
                float radians = MathHelper.TwoPi * (i / (float)redCount);
                Vector2 v = spinning.RotatedBy(radians) * stretch * Main.rand.NextFloat(0.90f, 1.35f);

                Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.Firework_Red, v, Alpha: 0, Scale: Main.rand.NextFloat(1.55f, 2.20f));
                d.noGravity = true;
                d.noLight = false;
                d.color = new Color(255, 35, 35, 255);

                // 越扩越慢：速度阻尼；“粒子半径变小”：缩放衰减；下落一点：少量额外重力
                FleshIchorBubbleDustSystem.SetFx(
                    d,
                    // 不截断生命周期：只做动力学/缩放，不用自定义 TTL 强行砍死
                    ticksLeft: -1,
                    velocityMulPerTick: 0.94f,
                    scaleMulPerTick: 0.99f,
                    extraGravityPerTick: 0f
                );
            }
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        int seconds = (int)MathHelper.Clamp(Projectile.ai[1], 0f, 60f);
        if (seconds > 0)
            target.AddBuff(BuffID.Ichor, seconds * 60);
    }
}
