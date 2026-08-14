using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.ID;

namespace Luxcinder.Content.Projectiles.Malice
{
    public class MaliceSplitBullet : ModProjectile
    {
        public const float Speed = 18f;
        public const float MaxDetectRadius = 600f;
        public const float HomingLerp = 0.12f;

        public override void SetDefaults()
        {
            Projectile.width = 10;
            Projectile.height = 10;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Ranged;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 300;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = true;
        }

        public override void AI()
        {
            NPC closest = FindClosestNPC(MaxDetectRadius);
            if (closest != null)
            {
                Vector2 desired = (closest.Center - Projectile.Center).SafeNormalize(Vector2.Zero) * Speed;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, HomingLerp);
            }

            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * Speed;
            Projectile.rotation = Projectile.velocity.ToRotation();

            if (Main.rand.NextBool(2))
            {
                Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height,
                    DustID.Corruption, Projectile.velocity.X * 0.1f, Projectile.velocity.Y * 0.1f, 120, default, 0.7f);
                dust.noGravity = true;
                dust.velocity *= 0.2f;
            }
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            Projectile.Kill();
            return false;
        }

        private NPC FindClosestNPC(float maxDetectDistance)
        {
            NPC closest = null;
            float sqrMax = maxDetectDistance * maxDetectDistance;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || !npc.CanBeChasedBy())
                    continue;
                float sqrDist = Vector2.DistanceSquared(npc.Center, Projectile.Center);
                if (sqrDist < sqrMax)
                {
                    sqrMax = sqrDist;
                    closest = npc;
                }
            }
            return closest;
        }
    }
}
