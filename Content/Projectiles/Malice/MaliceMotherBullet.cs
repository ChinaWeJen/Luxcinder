using System;
using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ID;
using Terraria.Audio;
using Luxcinder.Content.Items.Weapons;
using Luxcinder.Assets.Register;
using Terraria.DataStructures;

namespace Luxcinder.Content.Projectiles.Malice
{
    public class MaliceMotherBullet : ModProjectile
    {
        public const float Speed = 12f;
        public const int SplitInterval = 20;
        public const int MaxSplitCount = 10;
        public const int AttachDuration = 90;
        public const float ExplosionDamageRatio = 1.25f;
        public const float ExplosionRadius = 160f;
        public const float SplitDamageRatio = 0.25f;

        public const int StateFlight = 0;
        public const int StateAttached = 1;
        public const int StateRolled = 2;

        public int State { get => (int)Projectile.ai[0]; set => Projectile.ai[0] = value; }
        public int AttachedNPC { get => (int)Projectile.ai[1]; set => Projectile.ai[1] = value; }
        public float Timer { get => Projectile.ai[2]; set => Projectile.ai[2] = value; }
        public int SplitCount { get => (int)Projectile.localAI[0]; set => Projectile.localAI[0] = value; }
        public float WeaponDamage { get => Projectile.localAI[1]; set => Projectile.localAI[1] = value; }

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.TrailCacheLength[Type] = 16;
            ProjectileID.Sets.TrailingMode[Type] = 2;
        }

        public override void SetDefaults()
        {
            Projectile.width = 10;
            Projectile.height = 10;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Ranged;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 300;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = true;
        }

        public override void OnSpawn(IEntitySource source)
        {
            for (int i = 0; i < Projectile.oldPos.Length; i++)
                Projectile.oldPos[i] = Projectile.position;
        }

        public override void AI()
        {
            switch (State)
            {
                case StateFlight:
                    AI_Flight();
                    break;
                case StateAttached:
                    AI_Attached();
                    break;
            }
        }

        private void AI_Flight()
        {
            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * Speed;
            Projectile.rotation = Projectile.velocity.ToRotation();

            if (SplitCount < MaxSplitCount)
            {
                Timer++;
                if (Timer >= SplitInterval)
                {
                    Timer = 0;
                    SplitCount++;
                    SpawnSplitBullet();
                }
            }

            if (Main.rand.NextBool(3))
            {
                Dust dust = Dust.NewDustDirect(Projectile.Center - new Vector2(2, 2), 4, 4,
                    DustID.PurpleTorch, Projectile.velocity.X * 0.1f, Projectile.velocity.Y * 0.1f, 120, default, 0.8f);
                dust.noGravity = true;
                dust.velocity *= 0.2f;
            }
        }

        private void SpawnSplitBullet()
        {
            if (Main.myPlayer != Projectile.owner)
                return;

            int splitDamage = Math.Max(1, (int)(WeaponDamage * SplitDamageRatio));

            Vector2 pathDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Vector2 spawnPos = Projectile.Center;

            Projectile.NewProjectile(Projectile.GetSource_FromThis(), spawnPos,
                pathDir * MaliceSplitBullet.Speed, ModContent.ProjectileType<MaliceSplitBullet>(),
                splitDamage, 0f, Projectile.owner);
        }

        private void AI_Attached()
        {
            NPC target = null;
            if (AttachedNPC >= 0 && AttachedNPC < Main.maxNPCs)
                target = Main.npc[AttachedNPC];

            if (target == null || !target.active)
            {
                Explode();
                return;
            }

            Projectile.Center = target.Center + new Vector2(0f, -target.height * 0.25f);
            Projectile.velocity = Vector2.Zero;
            Projectile.damage = 0;

            Timer--;
            if (Timer <= 0f)
            {
                Explode();
            }
        }

        private void Explode()
        {
            if (Main.myPlayer == Projectile.owner)
            {
                int damage = Math.Max(1, (int)(WeaponDamage * ExplosionDamageRatio));
                float radiusSq = ExplosionRadius * ExplosionRadius;
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC target = Main.npc[i];
                    if (!target.active || target.friendly || target.dontTakeDamage)
                        continue;
                    if (Vector2.DistanceSquared(target.Center, Projectile.Center) <= radiusSq)
                    {
                        target.SimpleStrikeNPC(damage, 2, false, 0, null, false, 0, true);
                        target.netUpdate = true;
                    }
                }
            }

            SoundEngine.PlaySound(SoundID.Item14, Projectile.Center);

            for (int i = 0; i < 18; i++)
            {
                Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.PurpleTorch,
                    Main.rand.NextVector2CircularEdge(1f, 1f) * 6f, 100, default, 2f);
                dust.noGravity = true;
            }

            Projectile.Kill();
        }

        public override void PostDraw(Color lightColor)
        {
            if (State != StateFlight)
                return;

            SpriteBatch spriteBatch = Main.spriteBatch;
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.PointWrap,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.ZoomMatrix);

            MaliceTrailHelper.DrawTrails(Projectile, LuxTexture.Trail_ManaStreak.Texture, new Color(89, 20, 178), 1f, 0.9f, 1f, 40f);
            MaliceTrailHelper.DrawTrails(Projectile, LuxTexture.Trail_ManaStreak.Texture, new Color(150, 60, 255), 0.6f, 0.9f, 1f, 40f);
            MaliceTrailHelper.DrawTrails(Projectile, LuxTexture.Trail_ManaStreak.Texture, Color.White, 0.35f, 0.9f, 1f, 40f);

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.ZoomMatrix);
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (State != StateFlight)
                return;

            Vector2 hitDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            if (Main.myPlayer == Projectile.owner)
            {
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), target.Center, Vector2.Zero,
                    ModContent.ProjectileType<MaliceHitStar>(), 0, 0f, Projectile.owner, hitDir.X, hitDir.Y);

                MalicePlayer mp = Main.player[Projectile.owner].GetModPlayer<MalicePlayer>();
                mp.maliceCount++;
                mp.TryStartAutoReload(target.Center);
            }

            State = StateAttached;
            AttachedNPC = target.whoAmI;
            Timer = AttachDuration;
            Projectile.velocity = Vector2.Zero;
            Projectile.timeLeft = 300;
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            if (State == StateFlight)
            {
                SpawnRollVisual(oldVelocity);
                State = StateRolled;
                Projectile.Kill();
            }
            return false;
        }

        public override void OnKill(int timeLeft)
        {
            if (State == StateFlight)
            {
                SpawnRollVisual(Projectile.velocity);
            }
        }

        private void SpawnRollVisual(Vector2 velocity)
        {
            if (Main.myPlayer != Projectile.owner)
                return;

            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, velocity,
                ModContent.ProjectileType<MaliceMotherBulletRoll>(), 0, 0f, Projectile.owner);
        }
    }
}
