using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.GameContent;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    public class DecayedProjectile1 : ModProjectile, INightmaresNucleusOwnedProjectile
    {
        private const int FrameCount = 4;
        private const int FrameTicks = 6;
        private const int BaseWidth = 64;
        private const int BaseHeight = 80;
        private const float StartScale = 0.3f;
        private const float EndScale = 1f;
        private const float FallbackTravelTicks = 60f;
        private const float FallbackPauseTicks = 72f;
        private const float ImpactSpeed = 6.5f;
        private const float TravelDecel = 0.99f;

        public int SourceBossId => (int)Projectile.ai[2] - 1;

        public void BindToBoss(int bossId)
        {
            Projectile.ai[2] = bossId + 1;
            Projectile.netUpdate = true;
        }

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = FrameCount;
    }

        public override void SetDefaults()
        {
            Projectile.width = BaseWidth;
            Projectile.height = BaseHeight;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 600;
            Projectile.aiStyle = 0;
            Projectile.scale = StartScale;
        }

        public override void AI()
        {
            Animate();

            float travelTicks = Projectile.ai[0] > 0f ? Projectile.ai[0] : FallbackTravelTicks;
            float pauseTicks = Projectile.ai[1] > 0f ? Projectile.ai[1] : FallbackPauseTicks;

            if (Projectile.localAI[1] == 0f)
            {
                Projectile.localAI[0] += 1f;
                Projectile.velocity *= TravelDecel;
                float t = MathHelper.Clamp(Projectile.localAI[0] / travelTicks, 0f, 1f);
                Projectile.scale = MathHelper.Lerp(StartScale, EndScale, t);
                UpdateHitbox();
                if (Projectile.localAI[0] >= travelTicks)
                {
                    Projectile.localAI[0] = 0f;
                    Projectile.localAI[1] = 1f;
                    Projectile.velocity = Vector2.Zero;
                    Projectile.netUpdate = true;
                }
                return;
            }

            UpdateHitbox();
            Projectile.localAI[0] += 1f;
            if (Projectile.localAI[0] < pauseTicks)
                return;

            if (Main.netMode != NetmodeID.MultiplayerClient)
                SpawnImpactProjectile();

            Projectile.Kill();
        }

        private void SpawnImpactProjectile()
        {
            int idx = Player.FindClosest(Projectile.Center, 1, 1);
            Vector2 dir = Vector2.UnitY;
            if (idx >= 0 && idx < Main.maxPlayers)
            {
                Player target = Main.player[idx];
                if (target != null && target.active)
                    dir = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY);
            }

            Vector2 velocity = dir * ImpactSpeed;
            var proj = Projectile.NewProjectileDirect(
                Projectile.GetSource_FromThis(),
                Projectile.Center,
                velocity,
                ModContent.ProjectileType<DecayedProjectile2>(),
                Projectile.damage,
                0f);
            if (proj.ModProjectile is INightmaresNucleusOwnedProjectile owned)
                owned.BindToBoss(SourceBossId);
            proj.netUpdate = true;
        }

        private void Animate()
        {
            Projectile.frameCounter++;
            if (Projectile.frameCounter >= FrameTicks)
            {
                Projectile.frameCounter = 0;
                Projectile.frame = (Projectile.frame + 1) % FrameCount;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = TextureAssets.Projectile[Type].Value;
            int frameWidth = texture.Width / FrameCount;
            Rectangle source = new Rectangle(frameWidth * Projectile.frame, 0, frameWidth, texture.Height);
            Vector2 origin = new Vector2(frameWidth, texture.Height) * 0.5f;
            Main.EntitySpriteDraw(
                texture,
                Projectile.Center - Main.screenPosition,
                source,
                Projectile.GetAlpha(lightColor),
                Projectile.rotation,
                origin,
                Projectile.scale,
                SpriteEffects.None,
                0);
            return false;
        }

        private void UpdateHitbox()
        {
            int width = Math.Max(2, (int)MathF.Round(BaseWidth * Projectile.scale));
            int height = Math.Max(2, (int)MathF.Round(BaseHeight * Projectile.scale));
            Vector2 center = Projectile.Center;
            Projectile.width = width;
            Projectile.height = height;
            Projectile.Center = center;
        }
    }
}
