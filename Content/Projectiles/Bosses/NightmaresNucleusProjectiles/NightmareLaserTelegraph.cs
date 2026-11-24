using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    public class NightmareLaserTelegraph : ModProjectile
    {
        private const int TelegraphTicks = 60; // 1 second
        private const float LaserMaxLength = 3600f;
        private const int TailFrameCount = 4;
        private const int TailFrameTicks = 6;
        private const float FadeStartLength = 1200f;
        private const string TailTexturePath = "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser2";
        private int _sourceBossId = -1;
        private bool _isDecoy;
        private int _initialTimeLeft;

        public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DontAttachHideToAlpha[Type] = true;
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4000;   // 预警线从屏幕外的角落射进来时也要画
        }

        public bool IsOwnedBy(int bossId) => _sourceBossId == bossId;
        public bool IsDecoy => _isDecoy;

        public void BindToBoss(int bossId, bool isDecoy = false)
        {
            _sourceBossId = bossId;
            _isDecoy = isDecoy;
            _initialTimeLeft = Projectile.timeLeft;
            Projectile.netUpdate = true;
        }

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

        public override void SendExtraAI(BinaryWriter writer)
        {
            writer.Write((short)_sourceBossId);
            writer.Write(_isDecoy);
            writer.Write(_initialTimeLeft);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _sourceBossId = reader.ReadInt16();
            _isDecoy = reader.ReadBoolean();
            _initialTimeLeft = reader.ReadInt32();
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && !HasActiveSourceBoss())
            {
                Projectile.Kill();
                return;
            }

            float rotation = Projectile.ai[0];
            Projectile.rotation = rotation;
            Vector2 unit = rotation.ToRotationVector2();
            Projectile.localAI[1] = NightmareLaserBeam.GetSolidBlockLength(Projectile.Center, unit, LaserMaxLength);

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

        private bool HasActiveSourceBoss()
        {
            if (_sourceBossId < 0 || _sourceBossId >= Main.maxNPCs)
                return false;

            NPC boss = Main.npc[_sourceBossId];
            return boss.active && boss.type == ModContent.NPCType<NightmaresNucleus>();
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
                float scale = MathHelper.Lerp(0.35f, 1.1f, alpha) * (_isDecoy ? 0.82f : 1f);
                Dust d = Dust.NewDustPerfect(pos, DustID.PurpleTorch, vel, _isDecoy ? 175 : 150, default, scale);
                d.noGravity = true;
            }
        }

        internal float GetTelegraphAlpha()
        {
            int initialTimeLeft = Math.Max(1, _initialTimeLeft);
            float age = Math.Max(0f, initialTimeLeft - Projectile.timeLeft);
            if (_isDecoy)
            {
                float fadeIn = MathHelper.Clamp(age / 18f, 0f, 1f);
                float pulse = 0.92f + MathF.Sin(age * 0.18f + Projectile.identity) * 0.08f;
                return MathHelper.Lerp(0.08f, 0.7f, fadeIn) * pulse;
            }

            float progress = age / Math.Max(1f, Math.Min(TelegraphTicks, initialTimeLeft));
            progress = MathHelper.Clamp(progress, 0f, 1f);
            return MathHelper.Lerp(0.05f, 1f, progress);
        }

        internal float GetTelegraphVisibleLength(float length)
        {
            int initialTimeLeft = Math.Max(1, _initialTimeLeft);
            float age = Math.Max(0f, initialTimeLeft - Projectile.timeLeft);
            float duration = _isDecoy ? 18f : Math.Max(1f, Math.Min(TelegraphTicks, initialTimeLeft));
            float progress = age / duration;
            progress = MathHelper.Clamp(progress, 0f, 1f);
            float ratio = _isDecoy
                ? MathHelper.Lerp(0.4f, 0.52f, progress)
                : MathHelper.Lerp(0.33f, 0.5f, progress);
            return length * ratio;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            DrawBeam(Projectile, lightColor);
            return false;
        }

        public override void DrawBehind(int index, System.Collections.Generic.List<int> behindNPCsAndTiles, System.Collections.Generic.List<int> behindNPCs, System.Collections.Generic.List<int> behindProjectiles, System.Collections.Generic.List<int> overPlayers, System.Collections.Generic.List<int> overWiresUI)
        {
            behindNPCsAndTiles.Add(index);
        }

        private static void DrawBeam(Projectile projectile, Color lightColor)
        {
            float length = projectile.localAI[1];
            Vector2 unit = projectile.rotation.ToRotationVector2();
            Vector2 startWorld = projectile.Center;

            float alpha = 1f;
            float visibleLength = length;
            bool decoy = false;
            if (projectile.ModProjectile is NightmareLaserTelegraph telegraph)
            {
                alpha = telegraph.GetTelegraphAlpha();
                visibleLength = telegraph.GetTelegraphVisibleLength(length);
                decoy = telegraph.IsDecoy;
            }

            if (TryDrawShaderTelegraph(projectile, startWorld, unit, length, alpha, visibleLength, decoy))
                return;

            DrawSpriteBeam(projectile, lightColor, startWorld, unit, length, alpha, visibleLength);
        }

        /// <summary>
        /// Shader 版预警线（复用 LaserBeam.fx）：细线 + 沿长噪声，蓄力时从 33% 扫到 50%。
        /// 诱饵线（decoy）用更暗的灰紫 + 更细的线宽。
        /// </summary>
        private static bool TryDrawShaderTelegraph(
            Projectile projectile,
            Vector2 startWorld,
            Vector2 unit,
            float length,
            float alpha,
            float visibleLength,
            bool decoy)
        {
            Effect laserEffect = LuxShader.LaserBeam;
            Texture2D noise = LuxNoiseTextures.Soft;
            if (laserEffect is not { IsDisposed: false } || noise is null || noise.IsDisposed || length <= 8f)
                return false;

            const int SampleCount = 5;
            var points = new Vector2[SampleCount];
            for (int i = 0; i < SampleCount; i++)
            {
                float t = i / (float)(SampleCount - 1);
                points[i] = startWorld + unit * (length * t);
            }

            float halfWidth = (decoy ? 3.2f : 4.6f) * projectile.scale;
            Color baseColor = decoy ? new Color(150, 120, 200) : new Color(214, 168, 255);

            var trail = new LuxPrimitiveTrail(
                _ => halfWidth,
                t =>
                {
                    float dist = t * length;
                    return baseColor * (alpha * GetTelegraphLengthAlpha(dist, length, visibleLength));
                },
                laserEffect, 26, true);

            Main.spriteBatch.End();
            trail.Draw(points, -Main.screenPosition, noise, Main.GlobalTimeWrappedHourly);
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
            return true;
        }

        /// <summary>贴图版预警线（旧实现，作为 shader 缺失时的兜底）。</summary>
        private static void DrawSpriteBeam(
            Projectile projectile,
            Color lightColor,
            Vector2 startWorld,
            Vector2 unit,
            float length,
            float alpha,
            float visibleLength)
        {
            Texture2D bodyTexture = TextureAssets.Projectile[projectile.type].Value;
            Texture2D tailTexture = ModContent.Request<Texture2D>(TailTexturePath).Value;

            Vector2 start = startWorld - Main.screenPosition;
            float drawRotation = projectile.rotation + MathHelper.PiOver2;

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
