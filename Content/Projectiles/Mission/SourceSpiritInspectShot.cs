using System;
using Luxcinder.Common.Graphics.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Mission
{
    /// <summary>
    /// 源灵之弓 · 检视视觉弹：左键子弹外观，无伤害、无碰撞箱（friendly=false / damage=0 / tileCollide=false）。
    /// 向前飞 10 格（160px）后悬停 2 秒，随后化为星尘消散（星尘随风飘散）。
    /// </summary>
    public class SourceSpiritInspectShot : ModProjectile
    {
        private const float TravelDistance = 160f; // 10 格
        private const int HoverFrames = 120;       // 2 秒

        private static readonly Color GoldColor = new(255, 205, 110);

        public override string Texture => "Luxcinder/Assets/Textures/Particles/Particle_ShinyOrb";

        private ref float Traveled => ref Projectile.localAI[0];
        private ref float Hovering => ref Projectile.localAI[1];
        private ref float HoverTimer => ref Projectile.localAI[2];
        private ref float TrailTimer => ref Projectile.localAI[3];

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
            Projectile.scale = 0.16f;
        }

        // 金色自发光：不吃场景光
        public override Color? GetAlpha(Color lightColor) => Color.White * Projectile.Opacity;

        public override void AI()
        {
            Lighting.AddLight(Projectile.Center, 0.55f, 0.42f, 0.18f);

            if (Hovering == 0f)
            {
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
                // 悬停呼吸
                Projectile.scale = 0.16f + 0.015f * MathF.Sin(HoverTimer * 0.12f);
                if (HoverTimer >= HoverFrames)
                {
                    // 化为星尘（受风向影响）
                    SourceSpiritInspectVfx.SpawnStarDust(Projectile.Center, 18, 6f);
                    Projectile.Kill();
                    return;
                }
            }

            // 尾迹：每 2 帧撒一粒小光点
            if ((int)TrailTimer++ % 2 == 0)
            {
                new ShinyOrbParticle(
                    Projectile.Center - Projectile.velocity * 0.6f,
                    Main.rand.NextVector2Circular(0.3f, 0.3f),
                    GoldColor,
                    16,
                    0.18f).Spawn();
            }
        }
    }
}
