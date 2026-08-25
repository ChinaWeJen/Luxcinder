using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.GameContent;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    public class DecayedProjectile2 : ModProjectile, INightmaresNucleusOwnedProjectile
    {
        private const int FrameCount = 4;
        private const int FrameTicks = 6;
        private const int FadeInTicks = 16;
        private const int SpeedRampTicks = 36;
        private const float SpeedStartMultiplier = 1.2f;
        private const float SpeedEndMultiplier = 1.8f;
        private bool _exploded;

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
            Projectile.width = 64;
            Projectile.height = 80;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.tileCollide = true;
            Projectile.ignoreWater = true;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 240;
            Projectile.aiStyle = 0;
            Projectile.alpha = 255;
        }

        public override void AI()
        {
            Animate();

            if (Projectile.localAI[0] == 0f)
            {
                float baseSpeed = Projectile.velocity.Length();
                if (baseSpeed < 0.01f)
                    baseSpeed = 1f;
                Projectile.localAI[0] = baseSpeed;
                Projectile.localAI[1] = 0f;
            }

            Projectile.localAI[1] += 1f;
            float fadeT = MathHelper.Clamp(Projectile.localAI[1] / FadeInTicks, 0f, 1f);
            Projectile.alpha = (int)MathHelper.Lerp(255f, 0f, fadeT);

            float speedT = MathHelper.Clamp(Projectile.localAI[1] / SpeedRampTicks, 0f, 1f);
            float speed = Projectile.localAI[0] * MathHelper.Lerp(SpeedStartMultiplier, SpeedEndMultiplier, speedT);
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitY);
            Projectile.velocity = dir * speed;

            if (Projectile.velocity.LengthSquared() > 0.001f)
                Projectile.rotation = Projectile.velocity.ToRotation() - MathHelper.PiOver2;
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            Explode(oldVelocity);
            return true;
        }

        public override void OnHitPlayer(Player target, Player.HurtInfo info)
        {
            Explode(Projectile.velocity);
        }

        private void Explode(Vector2 impactVelocity)
        {
            if (_exploded)
                return;

            _exploded = true;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 dir = GetImpactDirection(impactVelocity);
                Vector2 contact = GetImpactContactPoint();
                var proj = Projectile.NewProjectileDirect(
                    Projectile.GetSource_FromThis(),
                    contact,
                    Vector2.Zero,
                    ModContent.ProjectileType<DecayedProjectileExplosionEffect>(),
                    0,
                    0f);
                proj.ai[0] = dir.X;
                proj.ai[1] = dir.Y;
                proj.netUpdate = true;
            }

            Projectile.Kill();
        }

        private static Vector2 GetImpactDirection(Vector2 velocity)
        {
            if (velocity.LengthSquared() < 0.001f)
                return Vector2.UnitY;

            float ax = Math.Abs(velocity.X);
            float ay = Math.Abs(velocity.Y);
            if (ax >= ay)
                return new Vector2(Math.Sign(velocity.X), 0f);
            return new Vector2(0f, Math.Sign(velocity.Y));
        }

        private Vector2 GetImpactContactPoint()
        {
            Vector2 start = Projectile.oldPosition;
            Vector2 end = Projectile.position;
            Vector2 delta = end - start;
            float dist = delta.Length();
            int steps = Math.Max(1, (int)Math.Ceiling(dist / 2f));
            Vector2 step = delta / steps;

            Vector2 pos = start;
            for (int i = 0; i <= steps; i++)
            {
                if (Collision.SolidCollision(pos, Projectile.width, Projectile.height))
                {
                    return pos + new Vector2(Projectile.width * 0.5f, Projectile.height * 0.5f);
                }

                pos += step;
            }

            return Projectile.Center;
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

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = TextureAssets.Projectile[Type].Value;
            int frameWidth = texture.Width / FrameCount;
            Rectangle source = new Rectangle(frameWidth * Projectile.frame, 0, frameWidth, texture.Height);
            Vector2 origin = new Vector2(frameWidth, texture.Height) * 0.5f;
            Main.EntitySpriteDraw(
                texture,
                Projectile.Center - Main.screenPosition,
                source,
                Projectile.GetAlpha(lightColor),
                Projectile.rotation,
                origin,
                Projectile.scale,
                SpriteEffects.None,
                0);
            return false;
        }
    }
}
