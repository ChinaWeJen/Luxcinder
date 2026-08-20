using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    public class NightmaresBreath : ModProjectile, INightmaresNucleusOwnedProjectile
    {
        private const int FrameCount = 5;
        private const int FrameTicks = 8;
        private const float FadeStartDistance = 900f;
        private const float FadeEndDistance = 1200f;
        private const int FadeStep = 12;
        private const float SpeedStartMultiplier = 0.5f;
        private const float SpeedEndMultiplier = 2f;
        private const int SpeedRampTicks = 60;
        private bool _playedSpawnSound;

        public int SourceBossId => (int)Projectile.ai[2] - 1;

        public void BindToBoss(int bossId)
        {
            Projectile.ai[2] = bossId + 1;
            Projectile.netUpdate = true;
        }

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
            EmitNightmareEnergy();
            Animate();
            UpdateSpeedRamp();

            if (Projectile.velocity.LengthSquared() > 0.001f)
                Projectile.rotation = Projectile.velocity.ToRotation();

            FadeIfFarFromPlayer();
        }

        private void EmitNightmareEnergy()
        {
            if (Main.netMode == NetmodeID.Server)
                return;

            float visibility = 1f - Projectile.alpha / 255f;
            Lighting.AddLight(Projectile.Center, new Vector3(0.42f, 0.06f, 0.64f) * visibility);

            if (!_playedSpawnSound)
            {
                _playedSpawnSound = true;
                SoundEngine.PlaySound(
                    SoundID.NPCDeath6 with { Volume = 0.58f, Pitch = -0.28f, PitchVariance = 0.1f },
                    Projectile.Center);
            }

            if (Main.rand.NextBool(3))
            {
                Dust dust = Dust.NewDustPerfect(
                    Projectile.Center + Main.rand.NextVector2Circular(20f, 8f),
                    DustID.PurpleTorch,
                    -Projectile.velocity * 0.08f + Main.rand.NextVector2Circular(0.45f, 0.45f),
                    110,
                    default,
                    Main.rand.NextFloat(0.75f, 1.15f));
                dust.noGravity = true;
            }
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
