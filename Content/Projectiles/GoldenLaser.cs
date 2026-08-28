using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles;

public sealed class GoldenLaser : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = false;
        Projectile.hostile = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = true;
        Projectile.light = 0.5f;
        Projectile.alpha = 96;
    }

    public override void AI()
    {
        Lighting.AddLight(Projectile.Center, 0.8f, 0.6f, 0.2f);
        if (Main.rand.NextBool(2))
        {
            Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.GoldFlame);
            dust.noGravity = true;
            dust.velocity = Projectile.velocity * 0.15f;
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override void OnKill(int timeLeft)
    {
        for (int i = 0; i < 8; i++)
        {
            Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.GoldFlame);
            dust.noGravity = true;
            dust.velocity = Main.rand.NextVector2Circular(2.5f, 2.5f);
        }
    }
}
