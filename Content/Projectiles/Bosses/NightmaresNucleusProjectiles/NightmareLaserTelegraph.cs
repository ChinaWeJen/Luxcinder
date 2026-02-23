using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    public class NightmareLaserTelegraph : ModProjectile
    {
        private static int _manualDrawFrame = -1;
        private const int TelegraphTicks = 60; // 1 second
        private const float LaserMaxLength = 3600f;
        private const float TileScanWidth = 4f;
        private const int TailFrameCount = 4;
        private const int TailFrameTicks = 6;
        private const float FadeStartLength = 1200f;
        private const string TailTexturePath = "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser2";
        public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.hostile = false;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.penetrate = -1;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = TelegraphTicks;
            Projectile.aiStyle = 0;
            Projectile.hide = true;
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            float rotation = Projectile.ai[0];
            if (Math.Abs(Projectile.ai[1]) > 0.01f)
            {
                float ageTicks = Projectile.localAI[0];
                Projectile.localAI[0] = ageTicks + 1f;
                float totalRad = MathHelper.ToRadians(Math.Abs(Projectile.ai[1]));
                float dir = Math.Sign(Projectile.ai[1]);
                if (dir == 0f)
                    dir = 1f;
                float speedMultiplier = Math.Max(0.1f, Projectile.ai[2]);
                float rotated = Math.Min(totalRad, ageTicks * NightmareLaserBeam.RotationSpeedRadiansPerTick * speedMultiplier);
                rotation = Projectile.ai[0] + dir * rotated;
            }

            Projectile.rotation = rotation;
            Vector2 unit = rotation.ToRotationVector2();
            Projectile.localAI[1] = GetTileHitLength(unit);

            Projectile.frameCounter++;
            if (Projectile.frameCounter >= TailFrameTicks)
            {
                Projectile.frameCounter = 0;
                Projectile.frame = (Projectile.frame + 1) % TailFrameCount;
            }

            float length = Projectile.localAI[1];
            float alpha = GetTelegraphAlpha();
            float visibleLength = GetTelegraphVisibleLength(length);
            EmitTelegraphDust(unit, length, visibleLength, alpha);
        }

        private float GetTileHitLength(Vector2 unit)
        {
            float[] samples = new float[3];
            Collision.LaserScan(Projectile.Center, unit, TileScanWidth, LaserMaxLength, samples);
            return (samples[0] + samples[1] + samples[2]) / 3f;
        }

        private void EmitTelegraphDust(Vector2 unit, float length, float visibleLength, float alpha)
        {
            if (Main.netMode == NetmodeID.Server)
                return;

            Vector2 start = Projectile.Center;
            int count = (int)MathHelper.Clamp(visibleLength / 120f, 6f, 18f);
            for (int i = 0; i < count; i++)
            {
                float dist = Main.rand.NextFloat(0f, Math.Max(8f, visibleLength));
                Vector2 pos = start + unit * dist + Main.rand.NextVector2Circular(6f, 6f);
                Vector2 vel = unit * Main.rand.NextFloat(0.2f, 0.8f);
                float scale = MathHelper.Lerp(0.35f, 1.1f, alpha);
                Dust d = Dust.NewDustPerfect(pos, DustID.PurpleTorch, vel, 150, default, scale);
                d.noGravity = true;
            }
        }

        private float GetTelegraphAlpha()
        {
            float progress = 1f - (Projectile.timeLeft / (float)TelegraphTicks);
            progress = MathHelper.Clamp(progress, 0f, 1f);
            return MathHelper.Lerp(0.05f, 1f, progress);
        }

        private float GetTelegraphVisibleLength(float length)
        {
            float progress = 1f - (Projectile.timeLeft / (float)TelegraphTicks);
            progress = MathHelper.Clamp(progress, 0f, 1f);
            float ratio = MathHelper.Lerp(0.33f, 0.5f, progress);
            return length * ratio;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            DrawBeam(Projectile, lightColor);
            return false;
        }

        public static void DrawManualTelegraphs()
        {
            int frame = (int)Main.GameUpdateCount;
            if (_manualDrawFrame == frame)
                return;

            _manualDrawFrame = frame;
            int type = ModContent.ProjectileType<NightmareLaserTelegraph>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile proj = Main.projectile[i];
                if (!proj.active || proj.type != type)
                    continue;

                Color lightColor = Lighting.GetColor((int)(proj.Center.X / 16f), (int)(proj.Center.Y / 16f));
                DrawBeam(proj, lightColor);
            }
        }

        private static void DrawBeam(Projectile projectile, Color lightColor)
        {
            Texture2D bodyTexture = TextureAssets.Projectile[projectile.type].Value;
            Texture2D tailTexture = ModContent.Request<Texture2D>(TailTexturePath).Value;

            float length = projectile.localAI[1];
            Vector2 unit = projectile.rotation.ToRotationVector2();
            Vector2 start = projectile.Center - Main.screenPosition;
            float drawRotation = projectile.rotation + MathHelper.PiOver2;

            float alpha = 1f;
            float visibleLength = length;
            if (projectile.ModProjectile is NightmareLaserTelegraph telegraph)
            {
                alpha = telegraph.GetTelegraphAlpha();
                visibleLength = telegraph.GetTelegraphVisibleLength(length);
            }

            int bodySegmentLength = bodyTexture.Width;
            float fullSegments = (float)Math.Floor(length / bodySegmentLength);
            float remainder = length - fullSegments * bodySegmentLength;
            float halfSegment = bodySegmentLength * 0.5f;

            for (int i = 0; i < (int)fullSegments; i++)
            {
                float dist = halfSegment + i * bodySegmentLength;
                Vector2 pos = start + unit * dist;
                Vector2 origin = new Vector2(bodyTexture.Width, bodyTexture.Height) * 0.5f;
                float extraAlpha = GetTelegraphLengthAlpha(dist, length, visibleLength);
                Color c = ApplyDistanceFade(lightColor, dist, length) * alpha * extraAlpha;
                Main.spriteBatch.Draw(bodyTexture, pos, null, projectile.GetAlpha(c), drawRotation, origin, projectile.scale, SpriteEffects.None, 0f);
            }

            if (remainder > 1f)
            {
                float dist = length - remainder * 0.5f;
                Vector2 pos = start + unit * dist;
                Vector2 origin = new Vector2(bodyTexture.Width, bodyTexture.Height) * 0.5f;
                float extraAlpha = GetTelegraphLengthAlpha(dist, length, visibleLength);
                Color c = ApplyDistanceFade(lightColor, dist, length) * alpha * extraAlpha;
                Vector2 scale = new Vector2(remainder / bodySegmentLength, 1f) * projectile.scale;
                Main.spriteBatch.Draw(bodyTexture, pos, null, projectile.GetAlpha(c), drawRotation, origin, scale, SpriteEffects.None, 0f);
            }

            if (length > bodySegmentLength)
            {
                float dist = length - bodySegmentLength * 0.5f;
                Vector2 pos = start + unit * dist;
                Vector2 origin = new Vector2(bodyTexture.Width, bodyTexture.Height) * 0.5f;
                float extraAlpha = GetTelegraphLengthAlpha(dist, length, visibleLength);
                Color c = ApplyDistanceFade(lightColor, dist, length) * alpha * extraAlpha;
                Main.spriteBatch.Draw(bodyTexture, pos, null, projectile.GetAlpha(c), drawRotation, origin, projectile.scale, SpriteEffects.None, 0f);
            }

            int tailFrameWidth = tailTexture.Width / TailFrameCount;
            Rectangle tailRect = new Rectangle(tailFrameWidth * projectile.frame, 0, tailFrameWidth, tailTexture.Height);
            Vector2 tailOrigin = new Vector2(tailRect.Width, tailRect.Height) * 0.5f;
            Vector2 tailPos = start + unit * length;
            float tailExtra = GetTelegraphLengthAlpha(length, length, visibleLength);
            Color tailColor = ApplyDistanceFade(lightColor, length, length) * alpha * tailExtra;
            Main.spriteBatch.Draw(tailTexture, tailPos, tailRect, projectile.GetAlpha(tailColor), drawRotation, tailOrigin, projectile.scale, SpriteEffects.FlipVertically, 0f);
        }

        private static float GetTelegraphLengthAlpha(float dist, float length, float visibleLength)
        {
            if (length <= visibleLength + 0.01f)
                return 1f;
            if (dist <= visibleLength)
                return 1f;
            float t = (dist - visibleLength) / Math.Max(1f, length - visibleLength);
            return 1f - MathHelper.Clamp(t, 0f, 1f);
        }

        private static Color ApplyDistanceFade(Color baseColor, float dist, float length)
        {
            if (length <= FadeStartLength)
                return baseColor;

            float fadeStart = length * 0.5f;
            if (dist <= fadeStart)
                return baseColor;

            float t = (dist - fadeStart) / Math.Max(1f, length - fadeStart);
            t = MathHelper.Clamp(t, 0f, 1f);
            return baseColor * (1f - t);
        }
    }
}
