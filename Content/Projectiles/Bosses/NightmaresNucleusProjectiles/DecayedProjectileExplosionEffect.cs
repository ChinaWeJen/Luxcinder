using Terraria;
using Terraria.ModLoader;
using Terraria.GameContent;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    public class DecayedProjectileExplosionEffect : ModProjectile
    {
        private const int FrameCount = 7;
        private const int FrameTicks = 4;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = FrameCount;
    }

        public override void SetDefaults()
        {
            Projectile.width = 176;
            Projectile.height = 48;
            Projectile.hostile = false;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = FrameCount * FrameTicks + 2;
            Projectile.aiStyle = 0;
        }

        public override void AI()
        {
            if (Projectile.localAI[0] == 0f)
            {
                Vector2 dir = new Vector2(Projectile.ai[0], Projectile.ai[1]);
                if (dir.LengthSquared() < 0.001f)
                    dir = Vector2.UnitY;
                dir = dir.SafeNormalize(Vector2.UnitY);

                float rot;
                if (Math.Abs(dir.X) >= Math.Abs(dir.Y))
                    rot = dir.X > 0f ? -MathHelper.PiOver2 : MathHelper.PiOver2;
                else
                    rot = dir.Y > 0f ? 0f : MathHelper.Pi;

                Projectile.rotation = rot;
                Projectile.localAI[0] = 1f;
            }

            Animate();
        }

        private void Animate()
        {
            Projectile.frameCounter++;
            if (Projectile.frameCounter < FrameTicks)
                return;

            Projectile.frameCounter = 0;
            Projectile.frame++;
            if (Projectile.frame >= FrameCount)
                Projectile.Kill();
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
