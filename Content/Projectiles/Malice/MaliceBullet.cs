using System;
using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ID;
using Terraria.Audio;
using Luxcinder.Assets.Register;

namespace Luxcinder.Content.Projectiles.Malice
{
    public class MaliceBullet : ModProjectile
    {
        public const float Speed = 25f;
        public const float MaxDetectRadius = 600f;
        public const float HomingLerpBase = 0.04f;
        public const int SpawnMotherCount = 3;

        public float WeaponDamage { get => Projectile.ai[0]; set => Projectile.ai[0] = value; }

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.TrailCacheLength[Type] = 20;
            ProjectileID.Sets.TrailingMode[Type] = 2;
        }

        public override void SetDefaults()
        {
            Projectile.width = 30;
            Projectile.height = 26;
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
                float distance = Vector2.Distance(closest.Center, Projectile.Center);
                float distanceFactor = 60f / Math.Max(60f, distance);
                Vector2 desired = (closest.Center - Projectile.Center).SafeNormalize(Vector2.Zero) * Speed;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, HomingLerpBase * distanceFactor);
            }

            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * Speed;
            Projectile.rotation = Projectile.velocity.ToRotation();

            if (Main.rand.NextBool(2))
            {
                Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height,
                    DustID.PurpleTorch, Projectile.velocity.X * 0.15f, Projectile.velocity.Y * 0.15f, 130, default, 1.1f);
                dust.noGravity = true;
                dust.velocity *= 0.2f;
            }
        }

        public override void PostDraw(Color lightColor)
        {
            SpriteBatch spriteBatch = Main.spriteBatch;
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.PointWrap,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.ZoomMatrix);

            MaliceTrailHelper.DrawTrails(Projectile, LuxTexture.Trail_ManaStreak.Texture, new Color(89, 20, 178), 1.15f, 0.9f, 1f, 60f);
            MaliceTrailHelper.DrawTrails(Projectile, LuxTexture.Trail_ManaStreak.Texture, new Color(150, 60, 255), 0.85f, 0.9f, 1f, 60f);
            MaliceTrailHelper.DrawTrails(Projectile, LuxTexture.Trail_ManaStreak.Texture, Color.White, 0.5f, 0.9f, 1f, 60f);

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.ZoomMatrix);
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (Main.myPlayer == Projectile.owner)
            {
                for (int i = 0; i < SpawnMotherCount; i++)
                {
                    Vector2 spawnPos = target.Center + Main.rand.NextVector2Circular(24f, 24f);
                    Projectile mother = Projectile.NewProjectileDirect(Projectile.GetSource_FromThis(), spawnPos, Vector2.Zero,
                        ModContent.ProjectileType<MaliceMotherBullet>(), 0, 0f, Projectile.owner,
                        MaliceMotherBullet.StateAttached, target.whoAmI, MaliceMotherBullet.AttachDuration);
                    mother.localAI[1] = WeaponDamage;
                }
            }

            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.2f }, Projectile.Center);

            for (int i = 0; i < 12; i++)
            {
                Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.PurpleTorch,
                    Main.rand.NextVector2CircularEdge(1f, 1f) * 5f, 120, default, 1.8f);
                dust.noGravity = true;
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
//老大,我们的电脑真的会没事吗...