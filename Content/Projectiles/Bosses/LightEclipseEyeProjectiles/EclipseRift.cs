using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.LightEclipseEyeProjectiles
{
    public sealed class EclipseRift : ModProjectile
    {
        public const int TelegraphTicks = 45;
        private const int ActiveTicks = 24;
        private const float RiftHalfLength = 700f;
        private const float CollisionWidth = 34f;

        private int Age => (int)Projectile.localAI[0];
        private bool Active => Age >= TelegraphTicks;

        public override string Texture => "Luxcinder/Content/Projectiles/LightEclipseEye/LightEclipseBolt";

        public override void SetDefaults()
        {
            Projectile.width = 2;
            Projectile.height = 2;
            Projectile.hostile = true;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = TelegraphTicks + ActiveTicks;
        }

        public override bool ShouldUpdatePosition() => false;
        public override bool CanHitPlayer(Player target) => Active;

        public override void AI()
        {
            Projectile.localAI[0]++;
            Projectile.rotation = MathHelper.PiOver2 + Projectile.ai[2] * 0.12f;
            if (Active)
                Lighting.AddLight(Projectile.Center, 0.75f, 0.28f, 0.95f);
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            if (!Active)
                return false;

            Vector2 direction = Projectile.rotation.ToRotationVector2();
            float collisionPoint = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                Projectile.Center - direction * RiftHalfLength,
                Projectile.Center + direction * RiftHalfLength,
                CollisionWidth,
                ref collisionPoint);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            float progress = MathHelper.Clamp(Age / (float)TelegraphTicks, 0f, 1f);
            float fade = Active ? MathHelper.Clamp(Projectile.timeLeft / 10f, 0f, 1f) : progress;
            float width = Active ? 26f : MathHelper.Lerp(2f, 8f, progress);
            Color purple = new Color(140, 35, 255, 0) * (0.65f * fade);
            Color gold = new Color(255, 190, 45, 0) * (0.55f * fade);
            Vector2 start = Projectile.Center - Projectile.rotation.ToRotationVector2() * RiftHalfLength - Main.screenPosition;
            Main.EntitySpriteDraw(pixel, start, new Rectangle(0, 0, 1, 1), purple, Projectile.rotation, new Vector2(0f, 0.5f), new Vector2(RiftHalfLength * 2f, width * 1.7f), SpriteEffects.None);
            Main.EntitySpriteDraw(pixel, start, new Rectangle(0, 0, 1, 1), gold, Projectile.rotation, new Vector2(0f, 0.5f), new Vector2(RiftHalfLength * 2f, width * 0.55f), SpriteEffects.None);
            if (Active)
                Main.EntitySpriteDraw(pixel, start, new Rectangle(0, 0, 1, 1), Color.White * fade, Projectile.rotation, new Vector2(0f, 0.5f), new Vector2(RiftHalfLength * 2f, 3f), SpriteEffects.None);
            return false;
        }
    }
}
