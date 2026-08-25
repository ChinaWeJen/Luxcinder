using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.LightEclipseEyeProjectiles
{
    public sealed class EclipseEnergyBolt : ModProjectile
    {
        public const int GoldVariant = 0;
        public const int PurpleVariant = 1;

        private int Variant => (int)Projectile.ai[0];

        public override string Texture => "Luxcinder/Content/Projectiles/LightEclipseEye/LightEclipseBolt";

        public override void SetDefaults()
        {
            Projectile.width = 18;
            Projectile.height = 18;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 240;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
        }

        public override void AI()
        {
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            if (Variant == PurpleVariant)
                Projectile.velocity = Projectile.velocity.RotatedBy(0.0025f * System.Math.Sign(Projectile.velocity.X == 0f ? 1f : Projectile.velocity.X));

            Color light = Variant == GoldVariant ? new Color(255, 190, 45) : new Color(150, 55, 255);
            Lighting.AddLight(Projectile.Center, light.ToVector3() * 0.8f);

            if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(2))
            {
                int dustType = Variant == GoldVariant ? DustID.GoldFlame : DustID.PurpleTorch;
                Dust dust = Dust.NewDustPerfect(Projectile.Center, dustType, -Projectile.velocity * 0.08f, 90, default, Main.rand.NextFloat(0.8f, 1.25f));
                dust.noGravity = true;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = TextureAssets.Projectile[Type].Value;
            Color outer = Variant == GoldVariant ? new Color(255, 165, 25, 0) : new Color(135, 45, 255, 0);
            Color inner = Variant == GoldVariant ? new Color(255, 235, 150, 0) : new Color(225, 160, 255, 0);
            Vector2 position = Projectile.Center - Main.screenPosition;
            Main.EntitySpriteDraw(texture, position, null, outer * 0.55f, Projectile.rotation, texture.Size() * 0.5f, 2.2f, SpriteEffects.None);
            Main.EntitySpriteDraw(texture, position, null, inner, Projectile.rotation, texture.Size() * 0.5f, 1.15f, SpriteEffects.None);
            return false;
        }
    }
}
