using Luxcinder.Common.Graphics.Particles;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.Projectiles.Mission
{
    /// <summary>
    /// 检视演出的共用视觉工具：星尘爆散。
    /// 视觉弹消散、取消检视时浮弓/星环消散共用同一配方，保证观感一致。
    /// </summary>
    public static class SourceSpiritInspectVfx
    {
        private static readonly Color GoldCore = new(255, 232, 180);
        private static readonly Color GoldWarm = new(255, 205, 110);

        /// <summary>
        /// 在 <paramref name="center"/> 周围撒一圈光尘：初速随机散开 + 当前风向分量。
        /// 粒子走 Vowrose 光尘同款 <see cref="ShinyOrbParticle"/>（Additive + 白芯 + 大 scale，
        /// 整团柔光可见）——旧 StarDustParticle 小 scale 下只剩 ShinyOrb 纹理中心的亮菱形，
        /// 观感是"小正方形"，已弃用。
        /// </summary>
        public static void SpawnStarDust(Vector2 center, int count, float spreadRadius = 8f)
        {
            if (Main.netMode == Terraria.ID.NetmodeID.Server)
                return;

            for (int i = 0; i < count; i++)
            {
                Vector2 offset = Main.rand.NextVector2Circular(spreadRadius, spreadRadius);
                Vector2 vel = Main.rand.NextVector2Circular(1.7f, 1.7f);
                vel.X += Main.WindForVisuals * 1.4f;
                vel.Y -= Main.rand.NextFloat(0.1f, 0.6f);
                Color color = Main.rand.NextBool(3) ? GoldCore : GoldWarm;
                new ShinyOrbParticle(
                    center + offset,
                    vel,
                    color,
                    Main.rand.Next(50, 92),
                    Main.rand.NextFloat(0.32f, 0.55f)).Spawn();
            }
        }
    }
}
