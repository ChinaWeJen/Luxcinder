using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

using SolarChariotBoss = Luxcinder.Content.NPCs.Bosses.SolarChariot.SolarChariot;

namespace Luxcinder.Content.Projectiles.Bosses.SolarChariot
{
    /// <summary>
    /// B: a slower solar pulse with a deterministic lateral weave.  ai[0] is
    /// the optional parent NPC index + 1; ai[1] is a phase and ai[2] is the synchronized age.
    /// </summary>
    public sealed class PB : ModProjectile
    {
        private const int ParentIndexOffset = 1;
        private const float MaximumSpeed = 16f;
        private const float WeaveFrequency = 0.105f;
        private const float WeaveAngle = 0.075f;

        public override void SetStaticDefaults()
        {
            Main.projFrames[Projectile.type] = 1;
            ProjectileID.Sets.TrailCacheLength[Projectile.type] = 10;
            ProjectileID.Sets.TrailingMode[Projectile.type] = 0;
        }

        public override void SetDefaults()
        {
            Projectile.width = 18;
            Projectile.height = 18;
            Projectile.aiStyle = -1;
            Projectile.friendly = false;
            Projectile.hostile = true;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 360;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = true;
            Projectile.light = 0.65f;
            Projectile.alpha = 24;
        }

        public override void AI()
        {
            if (IsBoundToParent() && Main.netMode != NetmodeID.MultiplayerClient && !HasLivingParent())
            {
                Projectile.Kill();
                return;
            }

            float speed = Projectile.velocity.Length();
            if (speed > 0.01f)
            {
                float age = Projectile.ai[2]++;
                Vector2 direction = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                float phase = Projectile.ai[1];
                float weave = (float)System.Math.Sin(age * WeaveFrequency + phase) * WeaveAngle;
                Vector2 desiredDirection = direction.RotatedBy(weave);
                float desiredSpeed = MathHelper.Clamp(speed * 1.006f, 0f, MaximumSpeed);
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desiredDirection * desiredSpeed, 0.22f);
                Projectile.rotation = Projectile.velocity.ToRotation();
            }

            if (Projectile.alpha > 0)
                Projectile.alpha = Math.Max(0, Projectile.alpha - 3);

            if (Main.netMode == NetmodeID.Server)
                return;

            Lighting.AddLight(Projectile.Center, 0.95f, 0.30f, 0.95f);
            if (Main.rand.NextBool(5))
            {
                Dust dust = Dust.NewDustPerfect(
                    Projectile.Center - Projectile.velocity * 0.22f,
                    DustID.PurpleTorch,
                    -Projectile.velocity * 0.04f,
                    130,
                    default,
                    Main.rand.NextFloat(0.85f, 1.3f));
                dust.noGravity = true;
            }
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            Projectile.Kill();
            return false;
        }

        public override void OnKill(int timeLeft)
        {
            if (Main.netMode == NetmodeID.Server)
                return;

            for (int i = 0; i < 14; i++)
            {
                Vector2 velocity = Main.rand.NextVector2Circular(2.8f, 2.8f);
                Dust dust = Dust.NewDustPerfect(
                    Projectile.Center,
                    DustID.PurpleTorch,
                    velocity,
                    110,
                    default,
                    Main.rand.NextFloat(0.9f, 1.5f));
                dust.noGravity = true;
            }
        }

        public override Color? GetAlpha(Color lightColor)
            => new Color(235, 145, 255, 0) * (0.82f * (1f - Projectile.alpha / 255f));

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = TextureAssets.Projectile[Type].Value;
            Vector2 origin = texture.Size() * 0.5f;
            for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
            {
                if (Projectile.oldPos[i] == Vector2.Zero)
                    continue;

                float progress = 1f - i / (float)Projectile.oldPos.Length;
                Color color = new Color(205, 95, 255, 0) * (progress * progress * 0.28f);
                Vector2 position = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
                Main.EntitySpriteDraw(
                    texture,
                    position,
                    null,
                    color,
                    Projectile.oldRot[i],
                    origin,
                    Projectile.scale * (0.72f + progress * 0.24f),
                    SpriteEffects.None);
            }

            return true;
        }

        private bool IsBoundToParent()
            => Projectile.ai[0] >= ParentIndexOffset;

        private bool HasLivingParent()
        {
            int parentIndex = (int)Projectile.ai[0] - ParentIndexOffset;
            if ((uint)parentIndex >= Main.maxNPCs)
                return false;

            NPC parent = Main.npc[parentIndex];
            return parent.active && parent.life > 0 && parent.type == ModContent.NPCType<SolarChariotBoss>();
        }
    }
}
