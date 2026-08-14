using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.LightEclipseEyeProjectiles
{
    public sealed class EclipsePrism : ModProjectile
    {
        public const int FuseTicks = 72;

        private int Age => (int)Projectile.localAI[0];

        public override string Texture => "Luxcinder/Content/Projectiles/LightEclipseEye/LightEclipseBolt";

        public override void SetDefaults()
        {
            Projectile.width = 38;
            Projectile.height = 38;
            Projectile.hostile = true;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = FuseTicks + 20;
            Projectile.penetrate = -1;
        }

        public override bool? CanDamage() => false;

        public override void AI()
        {
            Projectile.localAI[0]++;
            Projectile.velocity *= 0.965f;
            Projectile.rotation += 0.08f * Projectile.ai[2];
            Lighting.AddLight(Projectile.Center, 0.8f, 0.42f, 0.95f);

            if (Age == FuseTicks)
            {
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    for (int i = 0; i < 16; i++)
                    {
                        float angle = MathHelper.TwoPi * i / 16f + Projectile.rotation;
                        int variant = i % 2;
                        Projectile.NewProjectile(Projectile.GetSource_FromAI(), Projectile.Center, angle.ToRotationVector2() * 10f,
                            ModContent.ProjectileType<EclipseEnergyBolt>(), Projectile.damage, 0f, Main.myPlayer,
                            variant, Projectile.ai[1]);
                    }
                }
                Projectile.Kill();
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = TextureAssets.Projectile[Type].Value;
            float pulse = 1f + 0.2f * (float)System.Math.Sin(Age * 0.3f);
            Vector2 position = Projectile.Center - Main.screenPosition;
            Main.EntitySpriteDraw(texture, position, null, new Color(125, 35, 255, 0) * 0.7f, Projectile.rotation, texture.Size() * 0.5f, 4.2f * pulse, SpriteEffects.None);
            Main.EntitySpriteDraw(texture, position, null, new Color(255, 190, 45, 0), -Projectile.rotation, texture.Size() * 0.5f, 2.5f * pulse, SpriteEffects.None);
            Main.EntitySpriteDraw(texture, position, null, Color.White, Projectile.rotation, texture.Size() * 0.5f, 1.2f, SpriteEffects.None);
            return false;
        }
    }
}
