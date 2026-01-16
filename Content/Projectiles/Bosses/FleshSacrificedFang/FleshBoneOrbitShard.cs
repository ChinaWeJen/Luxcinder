#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;

public class FleshBoneOrbitShard : ModProjectile
{
    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.BoneArrow;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 90;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        int bossIndex = (int)Projectile.ai[0];
        if (bossIndex < 0 || bossIndex >= Main.maxNPCs)
        {
            Projectile.Kill();
            return;
        }

        NPC boss = Main.npc[bossIndex];
        if (!boss.active)
        {
            Projectile.Kill();
            return;
        }

        float angle = Projectile.ai[1];
        float radius = Projectile.localAI[0] <= 0f ? 96f : Projectile.localAI[0];
        float angVel = Projectile.localAI[1] == 0f ? 0.18f : Projectile.localAI[1];

        angle += angVel;
        Projectile.ai[1] = angle;

        Projectile.Center = boss.Center + angle.ToRotationVector2() * radius;
        Projectile.rotation = angle + MathHelper.PiOver2;

        if (Projectile.timeLeft < 25)
            Projectile.alpha = Math.Min(255, Projectile.alpha + 10);

        if (Main.rand.NextBool(7))
        {
            Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Bone);
            d.noGravity = true;
            d.velocity *= 0.15f;
        }
    }
}

