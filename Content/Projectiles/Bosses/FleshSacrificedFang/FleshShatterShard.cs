#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;

public class FleshShatterShard : ModProjectile
{
    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.BoneArrow;

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;

        int playerIndex = (int)Projectile.ai[0];
        int homingDelay = (int)Projectile.ai[1];
        int age = (int)Projectile.localAI[0]++;

        if (age < homingDelay)
        {
            Projectile.velocity *= 0.99f;
            return;
        }

        if (playerIndex < 0 || playerIndex >= Main.maxPlayers)
            return;

        Player target = Main.player[playerIndex];
        if (!target.active || target.dead)
            return;

        Vector2 to = target.Center - Projectile.Center;
        float dist = to.Length();
        if (dist < 0.001f)
            return;

        float maxSpeed = 16f;
        Vector2 desired = to * (maxSpeed / dist);
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.12f);

        if (Main.rand.NextBool(6))
        {
            Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Bone);
            d.noGravity = true;
            d.velocity *= 0.15f;
        }
    }
}

