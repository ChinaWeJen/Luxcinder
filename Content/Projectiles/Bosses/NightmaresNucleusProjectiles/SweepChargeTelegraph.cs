using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    /// <summary>
    /// 120° 加速扫射的**长条粒子蓄力**（纯预警，无伤害、无碰撞）：
    /// 沿正式光束的起始方向拉一条由 shader 生成的长条，粒子向原点收束、颜色由冷紫转热品红，
    /// 进度满后才由本体生成真正的扫射光束。
    /// </summary>
    public class SweepChargeTelegraph : ModProjectile
    {
        /// <summary>蓄力时长（本体与弹幕共用，保持两侧进度一致）。</summary>
        public const int TelegraphTicks = 45;

        private const float MaxLength = 3600f;

        public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DontAttachHideToAlpha[Type] = true;
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3000;
        }

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.hostile = false;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.penetrate = -1;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = TelegraphTicks;
            Projectile.aiStyle = 0;
            Projectile.hide = true;
        }

        public override bool ShouldUpdatePosition() => false;

        /// <summary>ai[0] = 起始角度，ai[1] = 本体 whoAmI。</summary>
        private int SourceBossId => (int)Projectile.ai[1];

        public override void AI()
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && !HasActiveSourceBoss())
            {
                Projectile.Kill();
                return;
            }

            Projectile.rotation = Projectile.ai[0];
            Vector2 unit = Projectile.rotation.ToRotationVector2();
            Projectile.localAI[1] = NightmareLaserBeam.GetSolidBlockLength(Projectile.Center, unit, MaxLength);

            if (Main.netMode != NetmodeID.Server)
                EmitChargeDust(unit);
        }

        private bool HasActiveSourceBoss()
        {
            int bossId = SourceBossId;
            if (bossId < 0 || bossId >= Main.maxNPCs)
                return false;

            NPC boss = Main.npc[bossId];
            return boss.active && boss.type == ModContent.NPCType<NightmaresNucleus>();
        }

        /// <summary>补一点吸入尘，让长条和场景有交界（主力仍是 shader）。</summary>
        private void EmitChargeDust(Vector2 unit)
        {
            float length = Projectile.localAI[1];
            if (length <= 16f)
                return;

            int count = Main.rand.NextBool(2) ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                float dist = Main.rand.NextFloat(16f, Math.Min(length, 900f));
                Vector2 pos = Projectile.Center + unit * dist + Main.rand.NextVector2Circular(10f, 10f);
                Vector2 vel = (Projectile.Center - pos).SafeNormalize(-unit) * Main.rand.NextFloat(0.6f, 2.2f);
                Dust dust = Dust.NewDustPerfect(pos, DustID.PurpleTorch, vel, 130, default,
                    Main.rand.NextFloat(0.7f, 1.15f));
                dust.noGravity = true;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            DrawChargeStrip();
            return false;
        }

        public override void DrawBehind(int index, System.Collections.Generic.List<int> behindNPCsAndTiles,
            System.Collections.Generic.List<int> behindNPCs, System.Collections.Generic.List<int> behindProjectiles,
            System.Collections.Generic.List<int> overPlayers, System.Collections.Generic.List<int> overWiresUI)
        {
            behindNPCsAndTiles.Add(index);
        }

        private void DrawChargeStrip()
        {
            float length = Projectile.localAI[1];
            if (length <= 8f)
                return;

            Effect effect = LuxShader.SweepCharge;
            Texture2D noise = LuxNoiseTextures.Soft;
            if (effect is not { IsDisposed: false } || noise is null || noise.IsDisposed)
                return;

            float progress = 1f - MathHelper.Clamp(Projectile.timeLeft / (float)TelegraphTicks, 0f, 1f);
            Vector2 unit = Projectile.rotation.ToRotationVector2();
            Vector2 start = Projectile.Center;

            const int sampleCount = 5;
            var points = new Vector2[sampleCount];
            for (int i = 0; i < sampleCount; i++)
                points[i] = start + unit * (length * (i / (sampleCount - 1f)));

            float widthStart = MathHelper.Lerp(10f, 34f, progress);
            float widthEnd = MathHelper.Lerp(2f, 12f, progress);

            var trail = new LuxPrimitiveTrail(
                t => MathHelper.Lerp(widthStart, widthEnd, t),
                _ => Color.White * (0.35f + 0.65f * progress),
                effect, 26, true);

            effect.Parameters["uProgress"]?.SetValue(progress);
            effect.Parameters["uColdColor"]?.SetValue(new Vector3(0.52f, 0.32f, 1f));
            effect.Parameters["uHotColor"]?.SetValue(new Vector3(1f, 0.45f, 0.95f));
            effect.Parameters["uCoreColor"]?.SetValue(new Vector3(1f, 0.94f, 1f));

            Main.spriteBatch.End();
            trail.Draw(points, -Main.screenPosition, noise, Main.GlobalTimeWrappedHourly);
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }
    }
}
