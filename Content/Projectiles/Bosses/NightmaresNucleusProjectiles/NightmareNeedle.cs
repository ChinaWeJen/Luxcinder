using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

/// <summary>被扫射到的花反击：细针形弹幕（直线飞行）。</summary>
public sealed class NightmareNeedle : ModProjectile
{
    public override string Texture => "Luxcinder/Assets/Textures/Particles/Particle_SharpTearClean";

    public override void SetDefaults()
    {
        Projectile.width = 10;
        Projectile.height = 10;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.ignoreWater = true;
        Projectile.aiStyle = -1;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        Lighting.AddLight(Projectile.Center, 0.30f, 0.05f, 0.42f);

        if (Main.rand.NextBool(3))
        {
            Dust dust = Dust.NewDustPerfect(
                Projectile.Center,
                DustID.PurpleTorch,
                -Projectile.velocity * 0.12f + Main.rand.NextVector2Circular(0.6f, 0.6f),
                120,
                default,
                0.9f);
            dust.noGravity = true;
        }
    }

    public override void OnKill(int timeLeft)
    {
        for (int i = 0; i < 6; i++)
        {
            Dust dust = Dust.NewDustPerfect(
                Projectile.Center,
                DustID.PurpleTorch,
                Main.rand.NextVector2Circular(2.4f, 2.4f),
                100,
                default,
                1.1f);
            dust.noGravity = true;
        }
    }
}
