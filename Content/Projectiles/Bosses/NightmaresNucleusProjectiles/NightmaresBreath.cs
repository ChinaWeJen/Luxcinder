using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    public class NightmaresBreath : ModProjectile
    {
        private const int FrameCount = 5;
        private const int FrameTicks = 8;
        private const float FadeStartDistance = 900f;
        private const float FadeEndDistance = 1200f;
        private const int FadeStep = 12;
        private const float SpeedStartMultiplier = 0.5f;
        private const float SpeedEndMultiplier = 2f;
        private const int SpeedRampTicks = 60;

        public override void SetStaticDefaults()
        {
            Main.projFrames[Type] = FrameCount;
        }

        public override void SetDefaults()
        {
            Projectile.width = 88;
            Projectile.height = 24;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.penetrate = 1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 360;
            Projectile.aiStyle = 0;
        }

        public override void AI()
        {
            Animate();
            UpdateSpeedRamp();

            if (Projectile.velocity.LengthSquared() > 0.001f)
                Projectile.rotation = Projectile.velocity.ToRotation();

            FadeIfFarFromPlayer();
        }

        private void Animate()
        {
            Projectile.frameCounter++;
            if (Projectile.frameCounter >= FrameTicks)
            {
                Projectile.frameCounter = 0;
                Projectile.frame = (Projectile.frame + 1) % FrameCount;
            }
        }

        private void FadeIfFarFromPlayer()
        {
            int idx = Player.FindClosest(Projectile.Center, 1, 1);
            if (idx < 0 || idx >= Main.maxPlayers)
            {
                FadeOut();
                return;
            }

            Player target = Main.player[idx];
            if (target == null || !target.active)
            {
                FadeOut();
                return;
            }

            float dist = Vector2.Distance(Projectile.Center, target.Center);
            if (dist <= FadeStartDistance)
                return;

            float t = (dist - FadeStartDistance) / (FadeEndDistance - FadeStartDistance);
            t = MathHelper.Clamp(t, 0f, 1f);
            int targetAlpha = (int)(t * 255f);
            if (Projectile.alpha < targetAlpha)
                Projectile.alpha = targetAlpha;

            if (Projectile.alpha >= 255)
                Projectile.Kill();
        }

        private void FadeOut()
        {
            Projectile.alpha = Math.Min(255, Projectile.alpha + FadeStep);
            if (Projectile.alpha >= 255)
                Projectile.Kill();
        }

        private void UpdateSpeedRamp()
        {
            if (Projectile.localAI[0] == 0f)
            {
                float baseSpeed = Projectile.velocity.Length();
                if (baseSpeed < 0.01f)
                    baseSpeed = 0.01f;

                Projectile.localAI[0] = baseSpeed;
                Projectile.localAI[1] = 0f;
            }

            Projectile.localAI[1] += 1f;
            float t = MathHelper.Clamp(Projectile.localAI[1] / SpeedRampTicks, 0f, 1f);
            float speed = Projectile.localAI[0] * MathHelper.Lerp(SpeedStartMultiplier, SpeedEndMultiplier, t);
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitY);
            Projectile.velocity = dir * speed;
        }
    }
}
