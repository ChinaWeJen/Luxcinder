using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.LightEclipseEyeProjectiles
{
    public sealed class EclipseMark : ModProjectile
    {
        public const int FuseTicks = 48;

        private int Age => (int)Projectile.localAI[0];

        public override string Texture => "Luxcinder/Content/Projectiles/LightEclipseEye/LightEclipseBolt";

        public override void SetDefaults()
        {
            Projectile.width = 80;
            Projectile.height = 80;
            Projectile.hostile = true;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = FuseTicks + 12;
            Projectile.penetrate = -1;
        }

        public override bool? CanDamage() => false;
        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            Projectile.localAI[0]++;
            Projectile.rotation += 0.05f * Projectile.ai[2];
            Lighting.AddLight(Projectile.Center, 0.45f, 0.12f, 0.8f);

            if (Age == FuseTicks)
            {
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    for (int i = 0; i < 12; i++)
                    {
                        float angle = MathHelper.TwoPi * i / 12f + Projectile.ai[2] * 0.12f;
                        int variant = i % 2;
                        Projectile.NewProjectile(Projectile.GetSource_FromAI(), Projectile.Center, angle.ToRotationVector2() * 9f,
                            ModContent.ProjectileType<EclipseEnergyBolt>(), Projectile.damage, 0f, Main.myPlayer,
                            variant, Projectile.ai[1]);
                    }
                }
                Projectile.Kill();
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            float progress = MathHelper.Clamp(Age / (float)FuseTicks, 0f, 1f);
            float radius = MathHelper.Lerp(95f, 24f, progress);
            Color purple = new Color(155, 55, 255, 0) * (0.55f + progress * 0.35f);
            Color gold = new Color(255, 205, 70, 0) * progress;
            DrawRing(pixel, radius, purple, 3f);
            DrawRing(pixel, radius * 0.62f, gold, 2f);
            return false;
        }

        private void DrawRing(Texture2D pixel, float radius, Color color, float width)
        {
            const int segments = 36;
            for (int i = 0; i < segments; i++)
            {
                float angle = MathHelper.TwoPi * i / segments + Projectile.rotation;
                Vector2 position = Projectile.Center + angle.ToRotationVector2() * radius - Main.screenPosition;
                Main.EntitySpriteDraw(pixel, position, new Rectangle(0, 0, 1, 1), color, angle + MathHelper.PiOver2, new Vector2(0.5f), new Vector2(width, radius * 0.18f), SpriteEffects.None);
            }
        }
    }
}
