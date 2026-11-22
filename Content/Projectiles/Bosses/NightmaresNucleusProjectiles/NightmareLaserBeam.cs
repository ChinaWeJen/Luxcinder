using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;
using Luxcinder.Content.Effects;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    public class NightmareLaserBeam : ModProjectile, IRottingFearLaser
    {
        private const int LaserDurationTicks = 210; // 3.5 seconds
        private const int LaserGrowTicks = 45;
        private const float LaserMaxLength = 3600f;
        private const float BeamCollisionWidth = 18f;
        private const float ConvergeSpeedMultiplier = 5.2f;
        private const float BaseConvergeSpeedMultiplier = 0.7f;
        private const float BaseRotateSpeedMultiplier = BaseConvergeSpeedMultiplier * 0.9f;
        private const float LaserEaseOutWindow = 0.2f;
        private const int TailFrameCount = 4;
        private const int TailFrameTicks = 6;
        private const int OriginRingDustCount = 18;
        private const int OriginRingFadeOutTicks = 20;
        private const float OriginRingRadiusFallback = 90f;
        public const float ConvergeGapDegrees = 30f;
        private const float FadeStartLength = 1200f;
        private const string TailTexturePath = "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser2";
        public const int FixedThreeCutMode = -2;
        public const int FixedStaticMode = -1;
        private static readonly float ThreeCutDeltaRadians = MathHelper.ToRadians(90f - ConvergeGapDegrees * 0.5f);
        private static readonly float RotationSpeedRadiansPerTick = ThreeCutDeltaRadians / (LaserDurationTicks / ConvergeSpeedMultiplier);

        private int _sourceBossId = -1;
        private bool _emitOriginRing;
        private bool _empowered;
        private bool _staticPatternBeam;
        private bool _playedEmpoweredEffects;
        private int _growTicksOverride;
        private int _rotationStartTimeLeft;

        public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DontAttachHideToAlpha[Type] = true;
        }

        private int BeamIndex => (int)Projectile.ai[1];
        private bool IsRotatingMode => Projectile.ai[2] > 0f;
        private bool IsStaticMode => (int)Projectile.ai[2] == FixedStaticMode;

        public bool IsOwnedBy(int bossId) => _sourceBossId == bossId;

        public bool IsStaticBeam => IsStaticMode || _staticPatternBeam;
        public bool IsEmpowered => _empowered;

        public void BindToBoss(
            int bossId,
            bool emitOriginRing,
            bool empowered = false,
            int growTicksOverride = 0,
            bool staticPatternBeam = false)
        {
            _sourceBossId = bossId;
            _emitOriginRing = emitOriginRing;
            _empowered = empowered;
            _growTicksOverride = growTicksOverride;
            _staticPatternBeam = staticPatternBeam;
            Projectile.scale = empowered ? 1.25f : 1f;
            _rotationStartTimeLeft = Projectile.timeLeft;
            Projectile.netUpdate = true;
        }

        public void ReconfigureRotation(float startAngle, float rotateDegrees, float speedMultiplier, int timeLeft)
        {
            Projectile.ai[0] = startAngle;
            Projectile.ai[1] = rotateDegrees;
            Projectile.ai[2] = speedMultiplier;
            Projectile.timeLeft = Math.Max(Projectile.timeLeft, timeLeft);
            _rotationStartTimeLeft = Projectile.timeLeft;
            Projectile.netUpdate = true;
        }

        public static int GetRotationTicks(float degrees)
        {
            return GetRotationTicks(degrees, 1f);
        }

        public static int GetRotationTicks(float degrees, float speedMultiplier)
        {
            float totalRad = MathHelper.ToRadians(Math.Abs(degrees));
            float speed = RotationSpeedRadiansPerTick * Math.Max(0.1f, speedMultiplier) * BaseRotateSpeedMultiplier;
            int ticks = (int)Math.Ceiling(totalRad / speed);
            return Math.Max(1, ticks);
        }

        public override void SetDefaults()
        {
            Projectile.width = 32;
            Projectile.height = 32;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.penetrate = -1;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = LaserDurationTicks;
            Projectile.aiStyle = 0;
            Projectile.hide = true;
        }

        public override void SendExtraAI(BinaryWriter writer)
        {
            writer.Write((short)_sourceBossId);
            writer.Write(_emitOriginRing);
            writer.Write(_empowered);
            writer.Write(_staticPatternBeam);
            writer.Write((byte)Math.Clamp(_growTicksOverride, 0, byte.MaxValue));
            writer.Write(_rotationStartTimeLeft);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _sourceBossId = reader.ReadInt16();
            _emitOriginRing = reader.ReadBoolean();
            _empowered = reader.ReadBoolean();
            _staticPatternBeam = reader.ReadBoolean();
            _growTicksOverride = reader.ReadByte();
            Projectile.scale = _empowered ? 1.25f : 1f;
            _rotationStartTimeLeft = reader.ReadInt32();
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && !HasActiveSourceBoss())
            {
                Projectile.Kill();
                return;
            }

            PlayEmpoweredOpeningEffects();
            int visualAge = (int)Projectile.localAI[0]++;

            bool rotateMode = IsRotatingMode;
            int age;
            float rotation;

            if (rotateMode)
            {
                float ageTicks = Math.Max(0, _rotationStartTimeLeft - Projectile.timeLeft);
                float totalDeg = Math.Abs(Projectile.ai[1]);
                float totalRad = MathHelper.ToRadians(totalDeg);
                float direction = Math.Sign(Projectile.ai[1]);
                if (direction == 0f)
                    direction = 1f;
                float speedMultiplier = Math.Max(0.1f, Projectile.ai[2]);
                int totalTicks = GetRotationTicks(totalDeg, speedMultiplier);
                float t = totalTicks <= 1 ? 1f : MathHelper.Clamp(ageTicks / totalTicks, 0f, 1f);
                float eased = ApplyEaseOutWindow(t, LaserEaseOutWindow);
                rotation = Projectile.ai[0] + direction * (totalRad * eased);
                age = (int)ageTicks;
            }
            else
            {
                age = IsStaticMode
                    ? Math.Max(0, _rotationStartTimeLeft - Projectile.timeLeft)
                    : LaserDurationTicks - Projectile.timeLeft;
                float progress = MathHelper.Clamp(age / (float)LaserDurationTicks, 0f, 1f);
                float middleAngle = Projectile.ai[0];

                if (IsStaticMode)
                {
                    rotation = middleAngle;
                }
                else
                {
                    float gapHalf = MathHelper.ToRadians(ConvergeGapDegrees * 0.5f);
                    float targetAngle = BeamIndex switch
                    {
                        0 => middleAngle - gapHalf,
                        2 => middleAngle + gapHalf,
                        _ => middleAngle
                    };
                    float startAngle = BeamIndex switch
                    {
                        0 => middleAngle - MathHelper.PiOver2,
                        2 => middleAngle + MathHelper.PiOver2,
                        _ => targetAngle
                    };

                    float moveSpeed = ConvergeSpeedMultiplier * 0.45f * BaseConvergeSpeedMultiplier;
                    float convergeProgress = BeamIndex == 1 ? progress : MathHelper.Clamp(progress * moveSpeed, 0f, 1f);
                    float easedProgress = BeamIndex == 1 ? convergeProgress : ApplyEaseOutWindow(convergeProgress, LaserEaseOutWindow);
                    rotation = BeamIndex == 1 ? targetAngle : Utils.AngleLerp(startAngle, targetAngle, easedProgress);
                }
            }

            Projectile.rotation = rotation;

            Vector2 unit = Projectile.rotation.ToRotationVector2();
            int growTicks = _growTicksOverride > 0
                ? _growTicksOverride
                : IsStaticMode ? 8 : LaserGrowTicks;
            float grow = MathHelper.Clamp(visualAge / (float)growTicks, 0f, 1f);
            float desiredLength = LaserMaxLength * grow;

            float length = desiredLength;
            Projectile.localAI[1] = length;

            Projectile.frameCounter++;
            if (Projectile.frameCounter >= TailFrameTicks)
            {
                Projectile.frameCounter = 0;
                Projectile.frame = (Projectile.frame + 1) % TailFrameCount;
            }

            EmitLaserVfx(unit, length);
            EmitOriginRingVfx();
        }

        private void PlayEmpoweredOpeningEffects()
        {
            if (!_empowered || _playedEmpoweredEffects || Main.netMode == NetmodeID.Server)
                return;

            _playedEmpoweredEffects = true;
            SoundEngine.PlaySound(
                NightmaresNucleusSounds.LaserFire with { Volume = 1.25f, Pitch = -0.16f },
                Projectile.Center);
            ScreenShakeSystem.ShakeAt(Projectile.Center, 7f, 1800f);
        }

        private static float ApplyEaseOutWindow(float t, float window)
        {
            t = MathHelper.Clamp(t, 0f, 1f);
            window = MathHelper.Clamp(window, 0f, 1f);
            if (window <= 0f)
                return t;

            float start = 1f - window;
            if (t <= start)
                return t;

            float local = (t - start) / window;
            float eased = 1f - (1f - local) * (1f - local);
            return start + eased * window;
        }

        private void EmitLaserVfx(Vector2 unit, float length)
        {
            if (Main.netMode == NetmodeID.Server)
                return;

            Vector2 start = Projectile.Center;
            Vector2 mid = start + unit * Math.Min(240f, length * 0.5f);
            Vector2 end = start + unit * length;

            float intensity = _empowered ? 1.55f : 1f;
            Lighting.AddLight(start, 1.1f * intensity, 0.25f * intensity, 1.25f * intensity);
            Lighting.AddLight(mid, 0.65f * intensity, 0.15f * intensity, 0.75f * intensity);
            Lighting.AddLight(end, 0.35f * intensity, 0.08f * intensity, 0.4f * intensity);

            if (_empowered || Main.rand.NextBool(2))
            {
                Vector2 v = Main.rand.NextVector2Circular(2.5f, 2.5f);
                float scale = _empowered ? 1.65f : 1.2f;
                Dust d = Dust.NewDustPerfect(start + Main.rand.NextVector2Circular(8f, 8f), DustID.PurpleTorch, v, 120, default, scale);
                d.noGravity = true;
            }

            if ((_empowered && Main.rand.NextBool(2)) || Main.rand.NextBool(3))
            {
                Vector2 v = Main.rand.NextVector2Circular(1.8f, 1.8f);
                float scale = _empowered ? 1.5f : 1.1f;
                Dust d = Dust.NewDustPerfect(start + Main.rand.NextVector2Circular(10f, 10f), DustID.Shadowflame, v, 150, default, scale);
                d.noGravity = true;
            }

            if (length > FadeStartLength && Main.rand.NextBool(3))
            {
                float t = Main.rand.NextFloat(0.45f, 0.95f);
                Vector2 p = start + unit * (length * t) + Main.rand.NextVector2Circular(6f, 6f);
                Dust d = Dust.NewDustPerfect(p, DustID.PurpleTorch, Vector2.Zero, 160, default, 0.9f);
                d.noGravity = true;
            }
        }

        private void EmitOriginRingVfx()
        {
            if (Main.netMode == NetmodeID.Server)
                return;

            if (!_emitOriginRing)
                return;

            float fade = GetOriginRingFade();
            if (fade <= 0f)
                return;

            int dustCount = (int)Math.Max(6f, Math.Round(OriginRingDustCount * fade));
            float radius = GetOriginRingRadius();
            Vector2 center = Projectile.Center;
            int alpha = (int)MathHelper.Lerp(160f, 40f, fade);
            float scale = MathHelper.Lerp(0.7f, 1.15f, fade);

            for (int i = 0; i < dustCount; i++)
            {
                float angle = MathHelper.TwoPi * (i / (float)dustCount);
                Vector2 unit = angle.ToRotationVector2();
                float jitter = Main.rand.NextFloat(-2.5f, 2.5f);
                Vector2 pos = center + unit * (radius + jitter);
                Vector2 vel = Vector2.Zero;
                Dust d = Dust.NewDustPerfect(pos, DustID.PurpleTorch, vel, alpha, default, scale);
                d.noGravity = true;
            }
        }

        private float GetOriginRingFade()
        {
            if (Projectile.timeLeft <= OriginRingFadeOutTicks)
                return MathHelper.Clamp(Projectile.timeLeft / (float)OriginRingFadeOutTicks, 0f, 1f);

            return 1f;
        }

        private float GetOriginRingRadius()
        {
            if (_sourceBossId >= 0 && _sourceBossId < Main.maxNPCs)
            {
                NPC boss = Main.npc[_sourceBossId];
                if (boss.active && boss.type == ModContent.NPCType<NightmaresNucleus>())
                    return boss.width * 0.5f * boss.scale;
            }

            return OriginRingRadiusFallback;
        }

        private bool HasActiveSourceBoss()
        {
            if (_sourceBossId < 0 || _sourceBossId >= Main.maxNPCs)
                return false;

            NPC boss = Main.npc[_sourceBossId];
            return boss.active && boss.type == ModContent.NPCType<NightmaresNucleus>();
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            float length = Projectile.localAI[1];
            Vector2 unit = Projectile.rotation.ToRotationVector2();
            Vector2 start = Projectile.Center;
            Vector2 end = start + unit * length;
            float collisionPoint = 0f;
            float collisionWidth = BeamCollisionWidth * (_empowered ? 1.25f : 1f);
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, collisionWidth, ref collisionPoint);
        }

        public override void DrawBehind(int index, System.Collections.Generic.List<int> behindNPCsAndTiles, System.Collections.Generic.List<int> behindNPCs, System.Collections.Generic.List<int> behindProjectiles, System.Collections.Generic.List<int> overPlayers, System.Collections.Generic.List<int> overWiresUI)
        {
            // Tile-piercing attacks must remain visible across solid arena decorations.
            behindProjectiles.Add(index);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            // The beam is an emissive attack; environment lighting applies only to its surroundings.
            DrawBeam(Projectile, Color.White);
            return false;
        }

        private static void DrawBeam(Projectile projectile, Color lightColor)
        {
            Texture2D bodyTexture = TextureAssets.Projectile[projectile.type].Value;
            Texture2D tailTexture = ModContent.Request<Texture2D>(TailTexturePath).Value;

            float length = projectile.localAI[1];
            Vector2 unit = projectile.rotation.ToRotationVector2();
            Vector2 start = projectile.Center - Main.screenPosition;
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
                Color c = ApplyDistanceFade(lightColor, dist, length);
                Main.spriteBatch.Draw(bodyTexture, pos, null, projectile.GetAlpha(c), drawRotation, origin, projectile.scale, SpriteEffects.None, 0f);
            }

            if (remainder > 1f)
            {
                float dist = length - remainder * 0.5f;
                Vector2 pos = start + unit * dist;
                Vector2 origin = new Vector2(bodyTexture.Width, bodyTexture.Height) * 0.5f;
                Color c = ApplyDistanceFade(lightColor, dist, length);
                Vector2 scale = new Vector2(1f, remainder / bodySegmentLength) * projectile.scale;
                Main.spriteBatch.Draw(bodyTexture, pos, null, projectile.GetAlpha(c), drawRotation, origin, scale, SpriteEffects.None, 0f);
            }

            if (length > bodySegmentLength)
            {
                float dist = length - bodySegmentLength * 0.5f;
                Vector2 pos = start + unit * dist;
                Vector2 origin = new Vector2(bodyTexture.Width, bodyTexture.Height) * 0.5f;
                Color c = ApplyDistanceFade(lightColor, dist, length);
                Main.spriteBatch.Draw(bodyTexture, pos, null, projectile.GetAlpha(c), drawRotation, origin, projectile.scale, SpriteEffects.None, 0f);
            }

            int tailFrameWidth = tailTexture.Width / TailFrameCount;
            Rectangle tailRect = new Rectangle(tailFrameWidth * projectile.frame, 0, tailFrameWidth, tailTexture.Height);
            Vector2 tailOrigin = new Vector2(tailRect.Width, tailRect.Height) * 0.5f;
            Vector2 tailPos = start + unit * length;
            Color tailColor = ApplyDistanceFade(lightColor, length, length);
            Main.spriteBatch.Draw(tailTexture, tailPos, tailRect, projectile.GetAlpha(tailColor), drawRotation, tailOrigin, projectile.scale, SpriteEffects.FlipVertically, 0f);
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