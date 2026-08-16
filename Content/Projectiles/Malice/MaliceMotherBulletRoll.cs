using System;
using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.ID;

namespace Luxcinder.Content.Projectiles.Malice
{
    public class MaliceMotherBulletRoll : ModProjectile
    {
        public override string Texture => "Luxcinder/Content/Projectiles/Malice/MaliceMotherBullet";

        public override void SetDefaults()
        {
            Projectile.width = 10;
            Projectile.height = 10;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 240;
            Projectile.ignoreWater = false;
            Projectile.tileCollide = true;
            Projectile.scale = 0.9f;
        }

        public override void AI()
        {
            Projectile.velocity.Y += 0.35f;

            Projectile.rotation += Projectile.velocity.X * 0.05f;

            if (Projectile.localAI[0] == 1f)
            {
                Projectile.velocity.X *= 0.88f;
                if (Math.Abs(Projectile.velocity.X) < 0.4f)
                {
                    Projectile.velocity.X = 0f;
                    Projectile.alpha += 6;
                    if (Projectile.alpha >= 255)
                        Projectile.Kill();
                }
            }

            if (Projectile.localAI[0] == 1f && Projectile.velocity.X != 0f && Main.rand.NextBool(4))
            {
                Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height,
                    DustID.Smoke, -Projectile.velocity.X * 0.2f, 0f, 100, default, 0.5f);
            }
        }
//fahhhhhhhhhhhhhhh
        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            if (oldVelocity.Y != Projectile.velocity.Y)
                Projectile.velocity.Y = 0f;
            if (oldVelocity.X != Projectile.velocity.X)
                Projectile.velocity.X *= 0.7f;
            Projectile.localAI[0] = 1f;
            return false;
        }
    }
}
