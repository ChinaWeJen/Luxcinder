using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;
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
        /// <summary>光束**视觉本体**宽度：Calc 时按这个宽度采样，避免斜块/半砖把线埋进去。</summary>
        private const float BeamStopWidth = 44f;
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
        public const int FixedSweepMode = -3;
        private static readonly float ThreeCutDeltaRadians = MathHelper.ToRadians(90f - ConvergeGapDegrees * 0.5f);
        private static readonly float RotationSpeedRadiansPerTick = ThreeCutDeltaRadians / (LaserDurationTicks / ConvergeSpeedMultiplier);

        private int _sourceBossId = -1;
        private static bool _loggedFallback;
        private bool _emitOriginRing;
        private bool _empowered;
        private bool _staticPatternBeam;
        private bool _playedEmpoweredEffects;
        private int _growTicksOverride;
        private int _rotationStartTimeLeft;
        private int _blockedSoundCooldown;

        public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DontAttachHideToAlpha[Type] = true;
        }

        private int BeamIndex => (int)Projectile.ai[1];
        private bool IsRotatingMode => Projectile.ai[2] > 0f;
        private bool IsStaticMode => (int)Projectile.ai[2] == FixedStaticMode;
        private bool IsSweepMode => (int)Projectile.ai[2] == FixedSweepMode;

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

        /// <summary>120° 加速扫射（角速度 ω ∝ t²，即角度 ∝ t³）。totalDegrees 带方向符号。</summary>
        public void BindSweep(float startAngle, float totalDegrees, int durationTicks)
        {
            Projectile.ai[0] = startAngle;
            Projectile.ai[1] = totalDegrees;
            Projectile.ai[2] = FixedSweepMode;
            Projectile.timeLeft = Math.Max(10, durationTicks);
            _rotationStartTimeLeft = Projectile.timeLeft;
            Projectile.netUpdate = true;
        }

        public void ReconfigureRotation(float startAngle, float rotateDegrees, float speedMultiplier, int timeLeft)        {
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

            if (IsSweepMode)
            {
                float ageTicks = Math.Max(0f, _rotationStartTimeLeft - Projectile.timeLeft);
                float duration = Math.Max(1f, _rotationStartTimeLeft);
                float t = MathHelper.Clamp(ageTicks / duration, 0f, 1f);
                rotation = Projectile.ai[0] + MathHelper.ToRadians(Projectile.ai[1]) * t * t * t;
                age = (int)ageTicks;
            }
            else if (rotateMode)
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
            // 被普通实心块挡住（平台和制动器虚化块无视）
            length = MathF.Min(length, GetSolidBlockLength(Projectile.Center, unit, length));
            Projectile.localAI[1] = length;

            // 激光扫过的实心块留下紫色灼烧
            // 沿光束末端丢大岩浆团（Infernum SCal 的做法）：靠重叠发光连成一条，不会出缝
            LaserScorchSystem.TraceSweepPoint(Projectile.Center, unit, length);

            // 被挡反馈：命中点标记 + 火花/尘 + 嘶声
            bool blocked = length < desiredLength - 0.5f && desiredLength > 8f;
            Projectile.localAI[2] = blocked ? 1f : 0f;
            if (blocked)
            {
                EmitBlockedImpactFeedback(unit, length);
                LaserScorchSystem.MeltImpact(Projectile.Center + unit * length, unit);
            }
            else
                _blockedSoundCooldown = 0;

            Projectile.frameCounter++;
            if (Projectile.frameCounter >= TailFrameTicks)
            {
                Projectile.frameCounter = 0;
                Projectile.frame = (Projectile.frame + 1) % TailFrameCount;
            }

            EmitLaserVfx(unit, length);
            EmitOriginRingVfx();
        }

        /// <summary>激光被实心块挡住时的反馈：命中点火花 + 嘶声（每 16t 一次）。</summary>
        private void EmitBlockedImpactFeedback(Vector2 unit, float length)
        {
            if (Main.netMode == NetmodeID.Server)
                return;

            Vector2 hitPoint = Projectile.Center + unit * length;
            Vector2 normal = unit.RotatedBy(MathHelper.PiOver2);

            // 反向飞溅 + 沿命中表面扩散（4 颗/帧，不再是单方向的圆形光点）
            for (int i = 0; i < 4; i++)
            {
                float side = Main.rand.NextFloat(-1f, 1f);
                Vector2 velocity = (-unit * Main.rand.NextFloat(1.2f, 4.2f))
                    + normal * side * Main.rand.NextFloat(0.6f, 2.8f)
                    + Main.rand.NextVector2Circular(0.5f, 0.5f);

                Dust dust = Dust.NewDustPerfect(
                    hitPoint + Main.rand.NextVector2Circular(5f, 5f),
                    Main.rand.NextBool(4) ? DustID.PurpleTorch : DustID.Shadowflame,
                    velocity,
                    110,
                    default,
                    Main.rand.NextFloat(0.85f, 1.45f));
                dust.noGravity = true;
            }

            // 火焰舌：沿命中面法线向上舔
            for (int i = 0; i < 3; i++)
            {
                Vector2 flameVelocity = (-unit).RotatedByRandom(0.55f) * Main.rand.NextFloat(1.4f, 3.6f)
                    - Vector2.UnitY * Main.rand.NextFloat(0.4f, 1.2f);
                Dust flame = Dust.NewDustPerfect(
                    hitPoint + Main.rand.NextVector2Circular(8f, 8f),
                    Main.rand.NextBool(3) ? DustID.PurpleTorch : DustID.Shadowflame,
                    flameVelocity,
                    70,
                    default,
                    Main.rand.NextFloat(1.2f, 2.1f));
                flame.noGravity = true;
            }

            // 贴面火星：沿命中面横飞
            if (Main.rand.NextBool(3))
            {
                Vector2 emberVelocity = normal * Main.rand.NextFloat(-2.4f, 2.4f)
                    - Vector2.UnitY * Main.rand.NextFloat(0.6f, 1.8f);
                Dust ember = Dust.NewDustPerfect(
                    hitPoint + Main.rand.NextVector2Circular(4f, 4f),
                    DustID.Shadowflame,
                    emberVelocity,
                    100,
                    default,
                    Main.rand.NextFloat(0.6f, 1.0f));
                ember.noGravity = true;
            }

            if (_blockedSoundCooldown > 0)
            {
                _blockedSoundCooldown--;
                return;
            }

            _blockedSoundCooldown = 16;
            SoundEngine.PlaySound(SoundID.Item15 with { Volume = 0.45f, Pitch = -0.4f }, hitPoint);
        }

        private void PlayEmpoweredOpeningEffects()        {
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

        /// <summary>
        /// 沿光束找第一块**普通实心物块**（非平台、未被制动器虚化）。
        /// 用一条 44×4 的横向采样盒按 <see cref="Collision.TileCollision"/> 前进——
        /// 这条路径会处理**斜块/半砖的真实表面**；平台通过 fallThrough=true 忽略。
        /// </summary>
        internal static float GetSolidBlockLength(Vector2 start, Vector2 unit, float maxLength)
        {
            const float step = 8f;
            const int boxWidth = (int)BeamStopWidth;
            const int boxHeight = 4;

            Vector2 pos = start - new Vector2(boxWidth * 0.5f, boxHeight * 0.5f);
            float traveled = 0f;

            while (traveled < maxLength)
            {
                Vector2 velocityStep = unit * step;
                Vector2 adjusted = Collision.TileCollision(pos, velocityStep, boxWidth, boxHeight, true, true, 1);
                float moved = adjusted.Length();

                if (moved < velocityStep.Length() - 0.01f)
                    return MathHelper.Clamp(traveled + moved - 2f, 0f, maxLength);

                pos += adjusted;
                traveled += moved;
            }

            return maxLength;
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
            behindNPCsAndTiles.Add(index);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            DrawBeam(Projectile, lightColor);
            return false;
        }

        private static void DrawBeam(Projectile projectile, Color lightColor)
        {
            Texture2D tailTexture = ModContent.Request<Texture2D>(TailTexturePath).Value;

            float length = projectile.localAI[1];
            Vector2 unit = projectile.rotation.ToRotationVector2();
            Vector2 startWorld = projectile.Center;
            Vector2 start = startWorld - Main.screenPosition;
            float drawRotation = projectile.rotation + MathHelper.PiOver2;

            bool drewShader = TryDrawShaderBeam(projectile, startWorld, unit, length);
            if (!drewShader)
                DrawSpriteBody(projectile, lightColor, start, unit, drawRotation, length);

            // 尾焰贴图：两条路径共用；被实心块挡住时不画（否则火焰会插进墙里）
            if (projectile.localAI[2] < 0.5f)
            {
                int tailFrameWidth = tailTexture.Width / TailFrameCount;
                Rectangle tailRect = new Rectangle(tailFrameWidth * projectile.frame, 0, tailFrameWidth, tailTexture.Height);
                Vector2 tailOrigin = new Vector2(tailRect.Width, tailRect.Height) * 0.5f;
                Vector2 tailPos = start + unit * length;
                Color tailColor = ApplyDistanceFade(lightColor, length, length);
                Main.spriteBatch.Draw(tailTexture, tailPos, tailRect, projectile.GetAlpha(tailColor), drawRotation, tailOrigin, projectile.scale, SpriteEffects.FlipVertically, 0f);
            }

            // 被实心块挡住：命中点爆闪
            if (projectile.localAI[2] > 0.5f)
                DrawBlockedImpact(projectile, start, unit, length);

            // 末端过曝闪光：直接强行盖住"光柱平切 / 扫射留缝"这些接缝（观感优先，不管物理）
            if (length > 8f)
                DrawTipFlash(projectile, start, unit, length);
        }

        /// <summary>
        /// 末端过曝闪光：三层加法椭圆（沿光束方向拉长、横向压扁），把接缝糊住。
        /// 旋转跟着 unit 走，所以椭圆长轴永远贴着光柱。
        /// </summary>
        private static void DrawTipFlash(Projectile projectile, Vector2 start, Vector2 unit, float length)
        {
            Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
            if (bloom is null || bloom.IsDisposed)
                return;

            Vector2 tip = start + unit * length;
            float scale = projectile.scale;
            float pulse = 0.94f + 0.06f * MathF.Sin(Main.GlobalTimeWrappedHourly * 19f + projectile.identity);
            Vector2 origin = bloom.Size() * 0.5f;
            Vector2 texSize = bloom.Size();
            float rotation = unit.ToRotation();

            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

            // 长轴沿光束、短轴压扁 ⇒ 明显的椭圆
            Main.spriteBatch.Draw(bloom, tip, null, new Color(150, 70, 255) * pulse, rotation, origin,
                new Vector2(1680f, 720f) * scale / texSize, SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(bloom, tip, null, new Color(215, 130, 255) * pulse, rotation, origin,
                new Vector2(990f, 430f) * scale / texSize, SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(bloom, tip, null, Color.White * pulse, rotation, origin,
                new Vector2(525f, 225f) * scale / texSize, SpriteEffects.None, 0f);

            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }

        /// <summary>
        /// 命中点：参考 Infernum SCal 的激光反馈——命中面糊一大团熔岩（外焰/中层/白热核三层加法），
        /// 再加反向飞散的余烬火舌。不再用单个星芒，也不是圆形光点。
        /// </summary>
        private static void DrawBlockedImpact(Projectile projectile, Vector2 start, Vector2 unit, float length)
        {
            Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
            if (bloom is null || bloom.IsDisposed)
                return;

            Vector2 hit = start + unit * length;
            float rot = unit.ToRotation();
            float pulse = 0.90f + 0.10f * MathF.Sin(Main.GlobalTimeWrappedHourly * 23f + projectile.identity);
            float scale = projectile.scale;
            Vector2 origin = bloom.Size() * 0.5f;

            // 尺寸按**像素**算：贴图是 512×512，直接传倍数会变成上千 px 的白团
            Vector2 outerSize = new Vector2(560f, 420f) * scale / bloom.Size();
            Vector2 midSize = new Vector2(340f, 250f) * scale / bloom.Size();
            Vector2 coreSize = new Vector2(170f, 122f) * scale / bloom.Size();

            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

            // 熔岩团换成本 Boss 的紫罗兰：外焰 → 中层 → 白紫热核（这一团负责盖住焦痕段的空隙）
            Main.spriteBatch.Draw(bloom, hit, null, new Color(104, 36, 200) * (0.78f * pulse), rot, origin,
                outerSize, SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(bloom, hit, null, new Color(196, 88, 255) * (0.70f * pulse), rot, origin,
                midSize, SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(bloom, hit, null, new Color(250, 226, 255) * (0.80f * pulse), rot, origin,
                coreSize, SpriteEffects.None, 0f);

            // 反向飞散余烬：沿 -unit 拉长的火舌，越远越暗
            for (int i = 0; i < 5; i++)
            {
                float spread = MathHelper.Lerp(-0.55f, 0.55f, i / 4f);
                Vector2 dir = (-unit).RotatedBy(spread);
                float distance = (18f + i * 11f) * scale;
                float fade = 0.45f - i * 0.06f;
                Main.spriteBatch.Draw(bloom, hit + dir * distance, null, new Color(176, 96, 255) * (fade * pulse),
                    dir.ToRotation(), origin, new Vector2(110f, 34f) * scale / bloom.Size(), SpriteEffects.None, 0f);
            }

            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }

        /// <summary>
        /// Shader 版光束（LaserBeam.fx，primitive 带）：外层紫光 + 内层白芯。
        /// 失败（xnb 缺失/长度过短）返回 false，由贴图版兜底。
        /// </summary>
        private static bool TryDrawShaderBeam(Projectile projectile, Vector2 startWorld, Vector2 unit, float length)
        {
            Effect laserEffect = LuxShader.LaserBeam;
            Texture2D noise = LuxNoiseTextures.Soft;
            if (length <= 8f)
                return false;

            if (laserEffect is not { IsDisposed: false } || noise is null || noise.IsDisposed)
            {
                if (!_loggedFallback)
                {
                    _loggedFallback = true;
                    ModLoader.GetMod("Luxcinder")?.Logger.Warn(
                        $"[LaserBeam] shader fallback effect={(laserEffect is null ? "null" : laserEffect.IsDisposed ? "disposed" : "ok")} " +
                        $"noise={(noise is null ? "null" : noise.IsDisposed ? "disposed" : "ok")}");
                }
                return false;
            }

            const int SampleCount = 5;
            var points = new Vector2[SampleCount];
            for (int i = 0; i < SampleCount; i++)
            {
                float t = i / (float)(SampleCount - 1);
                points[i] = startWorld + unit * (length * t);
            }

            Main.spriteBatch.End();

            float time = Main.GlobalTimeWrappedHourly;
            float scale = projectile.scale;

            // 宽度成长包络：释放时细→宽（20t），结束时宽→细（最后 26t）
            int visualAge = (int)projectile.localAI[0];
            float widthGrow = MathHelper.Clamp(visualAge / 20f, 0f, 1f);
            float widthClosing = MathHelper.Clamp(projectile.timeLeft / 26f, 0f, 1f);
            float widthEnv = 0.22f + 0.78f
                * MathHelper.SmoothStep(0f, 1f, widthGrow)
                * MathHelper.SmoothStep(0f, 1f, widthClosing);

            // 三层：外焰（暗紫）→ 主体（洋红）→ 热芯（热粉，不是纯白，避免加法削顶成白）
            // 宽度/亮度沿全长保持不变（Infernum 的激光从头到尾同宽）
            var outer = new LuxPrimitiveTrail(
                t => 38f * scale * widthEnv,
                t => new Color(110, 45, 200) * 0.50f,
                laserEffect, 26, true);
            outer.Draw(points, -Main.screenPosition, noise, time);

            var body = new LuxPrimitiveTrail(
                t => 21f * scale * widthEnv,
                t => new Color(205, 80, 255) * 0.60f,
                laserEffect, 26, true);
            body.Draw(points, -Main.screenPosition, noise, time);

            var core = new LuxPrimitiveTrail(
                t => 5f * scale * widthEnv,
                t => new Color(255, 150, 255) * 0.20f,
                laserEffect, 26, true);
            core.Draw(points, -Main.screenPosition, noise, time);

            // 源点白热光球（参考图里的那颗发光球）
            Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
            if (bloom is { IsDisposed: false })
            {
                float pulse = 0.85f + 0.15f * MathF.Sin(time * 9f + projectile.identity);
                Vector2 originScreen = startWorld - Main.screenPosition;

                Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
                    DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
                Vector2 originGlow = new Vector2(96f, 96f) * scale / bloom.Size();
                Main.spriteBatch.Draw(bloom, originScreen, null, new Color(190, 90, 255) * 0.35f, 0f,
                    bloom.Size() * 0.5f, originGlow, SpriteEffects.None, 0f);
                Main.spriteBatch.Draw(bloom, originScreen, null, new Color(255, 230, 255) * 0.55f, 0f,
                    bloom.Size() * 0.5f, originGlow * 0.52f, SpriteEffects.None, 0f);
                Main.spriteBatch.End();
            }

            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
            return true;
        }

        /// <summary>贴图版光束（旧实现，作为 shader 缺失时的兜底）。</summary>
        private static void DrawSpriteBody(Projectile projectile, Color lightColor, Vector2 start, Vector2 unit, float drawRotation, float length)
        {
            Texture2D bodyTexture = TextureAssets.Projectile[projectile.type].Value;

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
                Vector2 scale = new Vector2(remainder / bodySegmentLength, 1f) * projectile.scale;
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
