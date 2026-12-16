using System;
using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ID;
using Terraria.GameContent;

namespace Luxcinder.Content.Projectiles.Malice
{
    public class MaliceSplitBullet : ModProjectile
    {
        public const float Speed = 18f;
        public const float MaxDetectRadius = 1200f;
        public const float HomingLerp = 0.12f;
        public const int HomingDelay = 30;

        public bool Idle { get => Projectile.ai[1] == 1f; set => Projectile.ai[1] = value ? 1f : 0f; }

        /// <summary>生成时指定的优先目标（ai[2] = whoAmI + 1，0 = 没指定）。</summary>
        public int ForcedTarget { get => (int)Projectile.ai[2] - 1; set => Projectile.ai[2] = value + 1; }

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
            if (Projectile.ai[0] == 0f)
            {
                Projectile.ai[0] = 1f;
                if (PreferredTarget() == null)
                {
                    Idle = true;
                    Projectile.velocity = Vector2.Zero;
                }
            }

            if (Idle)
            {
                if (PreferredTarget() != null)
                {
                    Idle = false;
                    Projectile.localAI[0] = 0;
                }
                else
                {
                    Projectile.velocity = Vector2.Zero;
                }
            }

            if (!Idle)
            {
                if (Projectile.localAI[0] < HomingDelay)
                {
                    Projectile.localAI[0]++;
                }
                else
                {
                    NPC closest = PreferredTarget();
                    if (closest != null)
                    {
                        Vector2 desired = (closest.Center - Projectile.Center).SafeNormalize(Vector2.Zero) * Speed;
                        Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, HomingLerp);
                    }
                }

                Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * Speed;
                Projectile.rotation = Projectile.velocity.ToRotation();
            }

            float lightPulse = 0.6f + 0.4f * (float)Math.Sin(Main.timeForVisualEffects * 0.3f);
            Lighting.AddLight(Projectile.Center, new Vector3(0.35f * lightPulse, 0.08f * lightPulse, 0.7f * lightPulse));

            if (Main.rand.NextBool(2))
            {
                Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.PurpleTorch);
                dust.noGravity = true;
                dust.scale = 1.3f;
                dust.velocity *= 0.5f;
            }
        }
//套原版叶绿弹特效罢了（
        public override void PostDraw(Color lightColor)
        {
            Texture2D texture = TextureAssets.Projectile[Projectile.type].Value;
            Vector2 origin = new Vector2(texture.Width / 2f, texture.Height / 2f);
            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            float pulse = 0.5f + 0.5f * (float)Math.Sin(Main.timeForVisualEffects * 0.25f);
            float scale = 1f + pulse * 0.35f;
            Color color = new Color(130, 40, 255) * (0.35f + pulse * 0.4f);

            SpriteBatch spriteBatch = Main.spriteBatch;
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.ZoomMatrix);
            spriteBatch.Draw(texture, drawPos, null, color, Projectile.rotation, origin, scale, SpriteEffects.None, 0f);
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.ZoomMatrix);
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            Projectile.Kill();
            return false;
        }

        /// <summary>优先追生成时指定的目标；目标没了再退回"最近的敌人"。</summary>
        private NPC PreferredTarget()
        {
            int index = ForcedTarget;
            if (index >= 0 && index < Main.maxNPCs)
            {
                NPC npc = Main.npc[index];
                if (npc.active && !npc.friendly && !npc.dontTakeDamage && npc.CanBeChasedBy())
                    return npc;
            }

            return FindClosestNPC(MaxDetectRadius);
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
