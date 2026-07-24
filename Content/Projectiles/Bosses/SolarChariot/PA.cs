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
    /// A: a fast, straight solar lance.  ai[0] is optional: zero means an
    /// unbound projectile, otherwise it stores the parent NPC index + 1.
    /// </summary>
    public sealed class PA : ModProjectile
    {
        private const int ParentIndexOffset = 1;
        private const float MaximumSpeed = 24f;
        private const float Acceleration = 1.012f;

        public override void SetStaticDefaults()
        {
            Main.projFrames[Projectile.type] = 1;
            ProjectileID.Sets.TrailCacheLength[Projectile.type] = 8;
            ProjectileID.Sets.TrailingMode[Projectile.type] = 0;
        }

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.aiStyle = -1;
            Projectile.friendly = false;
            Projectile.hostile = true;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 300;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = true;
            Projectile.light = 0.45f;
            Projectile.alpha = 32;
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
                speed = MathHelper.Clamp(speed * Acceleration, 0f, MaximumSpeed);
                Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * speed;
                Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            }

            if (Projectile.alpha > 0)
                Projectile.alpha = Math.Max(0, Projectile.alpha - 4);

            if (Main.netMode == NetmodeID.Server)
                return;

            Lighting.AddLight(Projectile.Center, 1.0f, 0.58f, 0.08f);
            if (Main.rand.NextBool(4))
            {
                Dust dust = Dust.NewDustPerfect(
                    Projectile.Center - Projectile.velocity * 0.18f,
                    DustID.GoldFlame,
                    -Projectile.velocity * 0.05f,
                    120,
                    default,
                    Main.rand.NextFloat(0.8f, 1.25f));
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

            for (int i = 0; i < 12; i++)
            {
                Vector2 velocity = Main.rand.NextVector2Circular(2.4f, 2.4f);
                Dust dust = Dust.NewDustPerfect(
                    Projectile.Center,
                    DustID.GoldFlame,
                    velocity,
                    100,
                    default,
                    Main.rand.NextFloat(0.9f, 1.45f));
                dust.noGravity = true;
            }
        }

        public override Color? GetAlpha(Color lightColor)
            => new Color(255, 215, 0, 0) * (0.85f * (1f - Projectile.alpha / 255f));

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = TextureAssets.Projectile[Type].Value;
            Vector2 origin = texture.Size() * 0.5f;
            for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
            {
                if (Projectile.oldPos[i] == Vector2.Zero)
                    continue;

                float progress = 1f - i / (float)Projectile.oldPos.Length;
                Color color = new Color(255, 170, 28, 0) * (progress * progress * 0.32f);
                Vector2 position = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
                Main.EntitySpriteDraw(
                    texture,
                    position,
                    null,
                    color,
                    Projectile.oldRot[i],
                    origin,
                    Projectile.scale * (0.75f + progress * 0.20f),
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
