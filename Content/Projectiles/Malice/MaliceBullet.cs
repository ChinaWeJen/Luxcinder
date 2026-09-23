using System;
using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ID;
using Terraria.Audio;
using Terraria.GameContent;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Particles;
using Luxcinder.Content.Effects;
using ReLogic.Content;
using Terraria.DataStructures;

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

        public override void OnSpawn(IEntitySource source)
        {
            for (int i = 0; i < Projectile.oldPos.Length; i++)
                Projectile.oldPos[i] = Projectile.position;
            base.OnSpawn(source);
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
            Lighting.AddLight(Projectile.Center, new Color(150, 80, 255).ToVector3() * 0.7f);

            if (Main.rand.NextBool(2))
            {
                Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height,
                    DustID.PurpleTorch, Projectile.velocity.X * 0.15f, Projectile.velocity.Y * 0.15f, 130, default, 1.1f);
                dust.noGravity = true;
                dust.velocity *= 0.2f;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Effect trailEffect = LuxShader.MaliceTrail;
            if (trailEffect is null || trailEffect.IsDisposed)
                return true;

            Texture2D noise = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise", AssetRequestMode.ImmediateLoad).Value;
            float age = 300f - Projectile.timeLeft;
            float enter = Utils.GetLerpValue(0f, 12f, age, true);
            LuxPrimitiveTrail trail = new(
                completionRatio => MathHelper.SmoothStep(16f, 2f, completionRatio) * (0.2f + 0.8f * enter),
                completionRatio => Color.Lerp(new Color(190, 110, 255), new Color(60, 10, 120), MathHelper.Clamp(completionRatio * 1.2f, 0f, 1f)) * enter,
                trailEffect);

            SpriteBatch spriteBatch = Main.spriteBatch;
            spriteBatch.End();
            trail.Draw(Projectile.oldPos, Projectile.Size * 0.5f - Main.screenPosition, noise, (float)Main.time * 0.5f + Projectile.whoAmI * 0.37f);
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

            Texture2D bodyTex = TextureAssets.Projectile[Type].Value;
            Vector2 origin = bodyTex.Size() / 2f;
            Vector2 center = Projectile.Center - Main.screenPosition;
            Color rim = new Color(190, 110, 255, 160) * Projectile.Opacity;
            Vector2[] rimOffsets = {
                new Vector2(2f, 0f), new Vector2(-2f, 0f), new Vector2(0f, 2f), new Vector2(0f, -2f),
                new Vector2(1.4f, 1.4f), new Vector2(-1.4f, 1.4f), new Vector2(1.4f, -1.4f), new Vector2(-1.4f, -1.4f)
            };
            foreach (Vector2 off in rimOffsets)
                Main.EntitySpriteDraw(bodyTex, center + off * Projectile.scale, null, rim, Projectile.rotation, origin, Projectile.scale, SpriteEffects.None, 0);
            int ghostLen = Projectile.oldPos.Length;
            int[] steps = { ghostLen / 4, ghostLen / 2, ghostLen * 3 / 4 };
            float[] alphas = { 0.30f, 0.20f, 0.12f };
            for (int k = 0; k < steps.Length; k++)
            {
                int i = steps[k];
                if (i <= 0 || i >= ghostLen || Projectile.oldPos[i] == Vector2.Zero) continue;
                Color ghostBase = Color.Lerp(new Color(190, 110, 255), new Color(60, 10, 120), MathHelper.Clamp(i / (float)ghostLen * 1.2f, 0f, 1f));
                ghostBase.A = 130;
                Color ghost = ghostBase * alphas[k] * Projectile.Opacity;
                Main.EntitySpriteDraw(bodyTex, Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition, null,
                    ghost, Projectile.oldRot[i], origin, Projectile.scale, SpriteEffects.None, 0);
            }
            Main.EntitySpriteDraw(bodyTex, center, null,
                new Color(235, 200, 255, 255) * Projectile.Opacity, Projectile.rotation, origin, Projectile.scale, SpriteEffects.None, 0);
            return false;
        }

        public override Color? GetAlpha(Color lightColor)
        {
            return Color.White * Projectile.Opacity;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.2f }, Projectile.Center);

            for (int i = 0; i < 12; i++)
            {
                Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.PurpleTorch,
                    Main.rand.NextVector2CircularEdge(1f, 1f) * 5f, 120, default, 1.8f);
                dust.noGravity = true;
            }

            new MaliceHitImpactParticle(Projectile.Center).Spawn();
            for (int i = 0; i < 4; i++)
            {
                new ShinyOrbParticle(Projectile.Center, Main.rand.NextVector2Unit() * Main.rand.NextFloat(2f, 5f),
                    new Color(240, 200, 255), Main.rand.Next(10, 16), Main.rand.NextFloat(0.4f, 0.7f)).Spawn();
            }
            ScreenShakeSystem.ShakeAt(Projectile.Center, 10f, 900f);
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