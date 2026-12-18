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
        /// <summary>激光角速度 / 扫射全局缩放（2026-12-15：梦魇核心激光速度整体降低 20%）。</summary>
        public const float LaserSpeedScale = 0.8f;

        /// <summary>按全局激光速度倍率换算扫射持续时间（降低速度 → 延长持续时间）。</summary>
        public static int ScaleDurationTicks(int baseTicks)
            => Math.Max(1, (int)MathF.Ceiling(baseTicks / LaserSpeedScale));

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
        private static readonly float RotationSpeedRadiansPerTick =
            ThreeCutDeltaRadians / (LaserDurationTicks / ConvergeSpeedMultiplier) * LaserSpeedScale;

        private int _sourceBossId = -1;
        private static bool _loggedFallback;
        private bool _preview;
        private bool _originVeil;
        private float _previewStrength = 1f;
        private float _previewAlphaOverride = -1f;
        private bool _previewTrail;
        private int _previewBlinkPeriod;
        private int _previewBlinkOnTicks;
        private float _previewSectorRadians;
        private float _previewLengthOverride;
        private bool _emitOriginRing;
        private bool _empowered;
        private bool _staticPatternBeam;
        private bool _playedEmpoweredEffects;
        private int _growTicksOverride;
        private int _rotationStartTimeLeft;
        private int _blockedSoundCooldown;
        private float _sweepPower = 3f;
        private float _safeTailRadians = -1f;
        private float _safeHeadRadians = -1f;
        private float _safeTailAlpha = 0.4f;
        private int _savedDamage = -1;
        private bool _previewHalfMask;
        private bool _previewSecondHalf;
        private bool _previewHidden;
        /// <summary>360° 预警每个象限的分界角（弧度，从象限起点顺时针量到场地对角线）；默认 45°。</summary>
        private readonly float[] _previewSplits =
        {
            MathHelper.PiOver4, MathHelper.PiOver4, MathHelper.PiOver4, MathHelper.PiOver4
        };

        public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DontAttachHideToAlpha[Type] = true;
            // 长激光的“原点”可能远在屏幕外，但光柱本身会横穿屏幕：
            // 原版 DrawProj 只用 Hitbox 和相机矩形求交做剔除，必须放宽检查范围。
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4000;
        }

        private int BeamIndex => (int)Projectile.ai[1];
        private bool IsRotatingMode => Projectile.ai[2] > 0f;
        private bool IsStaticMode => (int)Projectile.ai[2] == FixedStaticMode;
        private bool IsSweepMode => (int)Projectile.ai[2] == FixedSweepMode;

        public bool IsOwnedBy(int bossId) => _sourceBossId == bossId;

        /// <summary>预警用的「假激光」：无伤害、更细更淡，且不留焦痕/火花。</summary>
        public bool IsPreview => _preview;

        /// <summary>预警亮度档位：1 = 重色（真激光会扫），低值 = 淡色（安全区）。</summary>
        public float PreviewStrength => _previewStrength;

        /// <summary>&gt;=0 时直接指定预览 alpha（安全区激光固定 0.8）。</summary>
        public float PreviewAlphaOverride => _previewAlphaOverride;

        /// <summary>360° 预警：要按象限留下自绘残影。</summary>
        public bool PreviewTrail => _previewTrail;

        /// <summary>360° 预警是否只显示每个象限的一半。</summary>
        public bool PreviewHalfMask => _previewHalfMask;

        /// <summary>被选中的是象限后半段（45°~90°）而不是前半段（0°~45°）。</summary>
        public bool PreviewSecondHalf => _previewSecondHalf;

        /// <summary>当前帧不在被选中的 45° 扇区里，整条光束隐藏。</summary>
        public bool PreviewHidden => _previewHidden;

        /// <summary>
        /// 预览闪烁：每 <paramref name="periodTicks"/> 里亮 <paramref name="onTicks"/>、其余压暗，
        /// 用来在正式发射前做「闪 3 下」的倒数提示。0 = 不闪。
        /// </summary>
        public void BindPreviewBlink(int periodTicks, int onTicks)
        {
            _previewBlinkPeriod = Math.Max(0, periodTicks);
            _previewBlinkOnTicks = Math.Clamp(onTicks, 0, Math.Max(0, periodTicks));
            Projectile.netUpdate = true;
        }

        /// <summary>
        /// 扇区预警：从 ai[0] 起铺满 <paramref name="radians"/> 的实心扇形（复用 360° 预警的重色残影绘制），
        /// 而不是只画一条线。配合 <see cref="BindPreviewBlink"/> 做闪烁倒数。
        /// </summary>
        public void BindPreviewSector(float radians)
        {
            _previewSectorRadians = MathHelper.Clamp(radians, 0f, MathHelper.PiOver2);
            Projectile.netUpdate = true;
        }

        /// <summary>当前是否为扇区预警（由 <see cref="BindPreviewSector"/> 开启）。</summary>
        public float PreviewSectorRadians => _previewSectorRadians;

        /// <summary>
        /// 固定预警射程：让扇区闪烁的半径**和当初 360° 扫描线跑到的一样长**（不再按墙单独截断）。
        /// 0 = 关闭，按 <see cref="LaserMaxLength"/> 正常生长。
        /// </summary>
        public void BindPreviewLength(float length)
        {
            _previewLengthOverride = MathHelper.Clamp(length, 0f, LaserMaxLength);
            Projectile.netUpdate = true;
        }

        /// <summary>闪烁亮度系数：亮相位 1，暗相位 0.08（不彻底消失，仍能看清预警位置）。</summary>
        public float PreviewBlinkFactor
        {
            get
            {
                if (_previewBlinkPeriod <= 0 || _previewBlinkOnTicks >= _previewBlinkPeriod)
                    return 1f;

                int age = (int)Projectile.localAI[0];
                return age % _previewBlinkPeriod < _previewBlinkOnTicks ? 1f : 0.08f;
            }
        }

        /// <summary>起点遮罩：在光束起点画一层紫黑涡流（虚影激光用）。</summary>
        public void BindOriginVeil()
        {
            _originVeil = true;
            Projectile.netUpdate = true;
        }

        public void BindPreview(float alphaOverride = -1f, bool trail = false)
        {
            _preview = true;
            _previewAlphaOverride = alphaOverride;
            _previewTrail = trail;
            Projectile.hostile = false;
            Projectile.friendly = false;
            Projectile.damage = 0;
            Projectile.netUpdate = true;
        }

        /// <summary>
        /// 360° 预警只显示每个象限的「真伤区」：<paramref name="quadrantSplits"/> 给出每个象限从起点
        /// 顺时针到场地面角线的分界角（弧度）。<paramref name="secondHalf"/> = false 显示起点~分界
        /// （基准图案），true 显示分界~象限末（变种图案）；其余角度整条光束不绘制。
        /// </summary>
        public void BindPreviewHalfMask(bool secondHalf, float[] quadrantSplits)
        {
            _previewHalfMask = true;
            _previewSecondHalf = secondHalf;
            if (quadrantSplits is { Length: 4 })
            {
                for (int i = 0; i < _previewSplits.Length; i++)
                    _previewSplits[i] = MathHelper.Clamp(quadrantSplits[i], 0.02f, MathHelper.PiOver2 - 0.02f);
            }
            _previewHidden = true;
            Projectile.netUpdate = true;
        }

        /// <summary>第 <paramref name="quadrant"/> 个象限的分界角（弧度，从象限起点顺时针量）。</summary>
        public float PreviewSectorSplit(int quadrant)
            => _previewSplits[Math.Clamp(quadrant, 0, _previewSplits.Length - 1)];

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

        /// <summary>加速扫射：角度 ∝ t^curvePower（默认 3；越小峰值速度越低、曲线越平缓）。totalDegrees 带方向符号。</summary>
        public void BindSweep(float startAngle, float totalDegrees, int durationTicks, float curvePower = 3f)
        {
            Projectile.ai[0] = startAngle;
            Projectile.ai[1] = totalDegrees;
            Projectile.ai[2] = FixedSweepMode;
            _sweepPower = MathHelper.Clamp(curvePower, 0.1f, 8f);
            Projectile.timeLeft = Math.Max(10, durationTicks);
            _rotationStartTimeLeft = Projectile.timeLeft;
            Projectile.netUpdate = true;
        }

        /// <summary>
        /// 安全尾巴：扫过 <paramref name="afterDegrees"/> 后进入无伤、alpha 降低的“安全区”，
        /// 但仍然是同一条光束（避免同时出现两条激光）。</summary>
        public void BindSafeTail(float afterDegrees, float alpha = 0.4f)
        {
            _safeTailRadians = MathHelper.ToRadians(Math.Max(0f, afterDegrees));
            _safeTailAlpha = MathHelper.Clamp(alpha, 0f, 1f);
            Projectile.netUpdate = true;
        }

        /// <summary>
        /// 安全前段：从扫掠起点起 <paramref name="withinDegrees"/> 以内无伤、alpha 降低；
        /// 扫过界线后恢复真伤害（用于「对角线前无伤、对角线后真伤」的相反图案）。
        /// </summary>
        public void BindSafeHead(float withinDegrees, float alpha = 0.4f)
        {
            _safeHeadRadians = MathHelper.ToRadians(Math.Max(0f, withinDegrees));
            _safeTailAlpha = MathHelper.Clamp(alpha, 0f, 1f);
            Projectile.netUpdate = true;
        }

        public bool IsSafeTailActive(float rotation)
        {
            if (_safeTailRadians < 0f && _safeHeadRadians < 0f)
                return false;

            // 支持反向扫掠（ai[1] 为负）：先按方向取绝对值，再判断是否已经扫过安全区界线
            float swept = MathHelper.WrapAngle(rotation - Projectile.ai[0]);
            if (Math.Sign(Projectile.ai[1]) < 0f)
                swept = -swept;
            if (swept < 0f)
                swept += MathHelper.TwoPi;

            if (_safeTailRadians >= 0f && swept >= _safeTailRadians)
                return true;
            return _safeHeadRadians >= 0f && swept < _safeHeadRadians;
        }

        public float SafeTailAlpha => _safeTailAlpha;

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
            writer.Write(_preview);
            writer.Write(_originVeil);
            writer.Write(_previewAlphaOverride);
            writer.Write(_previewTrail);
            writer.Write((byte)Math.Clamp(_previewBlinkPeriod, 0, byte.MaxValue));
            writer.Write((byte)Math.Clamp(_previewBlinkOnTicks, 0, byte.MaxValue));
            writer.Write(_previewSectorRadians);
            writer.Write(_previewLengthOverride);
            writer.Write(_sweepPower);
            writer.Write(_safeTailRadians);
            writer.Write(_safeHeadRadians);
            writer.Write(_safeTailAlpha);
            writer.Write(_previewHalfMask);
            writer.Write(_previewSecondHalf);
            for (int i = 0; i < _previewSplits.Length; i++)
                writer.Write(_previewSplits[i]);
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
            _preview = reader.ReadBoolean();
            _originVeil = reader.ReadBoolean();
            _previewAlphaOverride = reader.ReadSingle();
            _previewTrail = reader.ReadBoolean();
            _previewBlinkPeriod = reader.ReadByte();
            _previewBlinkOnTicks = reader.ReadByte();
            _previewSectorRadians = reader.ReadSingle();
            _previewLengthOverride = reader.ReadSingle();
            _sweepPower = reader.ReadSingle();
            _safeTailRadians = reader.ReadSingle();
            _safeHeadRadians = reader.ReadSingle();
            _safeTailAlpha = reader.ReadSingle();
            _previewHalfMask = reader.ReadBoolean();
            _previewSecondHalf = reader.ReadBoolean();
            for (int i = 0; i < _previewSplits.Length; i++)
                _previewSplits[i] = reader.ReadSingle();
            _previewHidden = _previewHalfMask;
            if (_preview)
            {
                Projectile.hostile = false;
                Projectile.friendly = false;
                Projectile.damage = 0;
            }
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && !HasActiveSourceBoss())
            {
                Projectile.Kill();
                return;
            }

            if (_preview)
            {
                Projectile.hostile = false;
                Projectile.friendly = false;
                Projectile.damage = 0;
            }
            else if (_savedDamage < 0)
            {
                // 记下原始伤害：进入/离开安全区时要在 0 与真伤之间来回切换
                _savedDamage = Projectile.damage;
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
                rotation = Projectile.ai[0] + MathHelper.ToRadians(Projectile.ai[1]) * MathF.Pow(t, _sweepPower);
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
                    // 扇区预警：从中线偏转出扇形跨度，交给 DrawPreviewGhosts 铺满整个扇区
                    if (_preview && _previewSectorRadians > 0f)
                        rotation = middleAngle + _previewSectorRadians;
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

                    float moveSpeed = ConvergeSpeedMultiplier * 0.45f * BaseConvergeSpeedMultiplier * LaserSpeedScale;
                    float convergeProgress = BeamIndex == 1 ? progress : MathHelper.Clamp(progress * moveSpeed, 0f, 1f);
                    float easedProgress = BeamIndex == 1 ? convergeProgress : ApplyEaseOutWindow(convergeProgress, LaserEaseOutWindow);
                    rotation = BeamIndex == 1 ? targetAngle : Utils.AngleLerp(startAngle, targetAngle, easedProgress);
                }
            }

            Projectile.rotation = rotation;

            if (IsSafeTailActive(rotation))
            {
                // 安全区（对角线后或对角线前）：不再伤害，只保留淡色光束
                Projectile.damage = 0;
                Projectile.hostile = false;
                Projectile.friendly = false;
            }
            else if (!_preview && _savedDamage > 0 && Projectile.damage == 0)
            {
                // 离开安全前段（过对角线）：恢复真伤害
                Projectile.damage = _savedDamage;
                Projectile.hostile = true;
                Projectile.friendly = false;
            }

            if (_preview)
            {
                // 以正上方为起点，每 90° 为一个象限；分界角 = 该象限对应角落的场地对角线
                float rel = MathHelper.WrapAngle(rotation + MathHelper.PiOver2);
                if (rel < 0f)
                    rel += MathHelper.TwoPi;

                int quadrant = Math.Clamp((int)(rel / MathHelper.PiOver2), 0, _previewSplits.Length - 1);
                float sector = rel - quadrant * MathHelper.PiOver2;
                bool inSecondHalf = sector >= _previewSplits[quadrant];

                if (_previewHalfMask)
                {
                    // 360° 预警只显示本轮的真伤区（基准=分界前，变种=分界后），其余角度完全隐藏
                    _previewHidden = inSecondHalf != _previewSecondHalf;
                    _previewStrength = _previewHidden ? 0f : 1f;
                }
                else
                {
                    _previewHidden = false;
                    _previewStrength = inSecondHalf ? 0.32f : 1f;
                }
            }

            Vector2 unit = Projectile.rotation.ToRotationVector2();
            int growTicks = _growTicksOverride > 0
                ? _growTicksOverride
                : IsStaticMode ? 8 : LaserGrowTicks;
            float grow = MathHelper.Clamp(visualAge / (float)growTicks, 0f, 1f);
            float desiredLength = LaserMaxLength * grow;

            // 扇区闪烁：射程锁定成当初扫描线跑到的那一段（不按每根射线各自挡墙）
            bool fixedPreviewLength = _preview && _previewLengthOverride > 0f;
            if (fixedPreviewLength)
                desiredLength = _previewLengthOverride * MathHelper.Clamp(grow * 2f, 0f, 1f);

            float length = desiredLength;
            // 被普通实心块挡住（平台和制动器虚化块无视）
            if (!fixedPreviewLength)
                length = MathF.Min(length, GetSolidBlockLength(Projectile.Center, unit, length));
            Projectile.localAI[1] = length;

            // 被挡反馈：命中点标记 + 火花/尘 + 嘶声
            bool blocked = !_preview && length < desiredLength - 0.5f && desiredLength > 8f;
            Projectile.localAI[2] = blocked ? 1f : 0f;
            if (blocked)
            {
                EmitBlockedImpactFeedback(unit, length);
                LaserImpactFeedback.MeltImpact(Projectile.Center + unit * length, unit);
            }
            else
                _blockedSoundCooldown = 0;

            Projectile.frameCounter++;
            if (Projectile.frameCounter >= TailFrameTicks)
            {
                Projectile.frameCounter = 0;
                Projectile.frame = (Projectile.frame + 1) % TailFrameCount;
            }

            if (!_preview)
            {
                EmitLaserVfx(unit, length);
                EmitOriginRingVfx();
            }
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
            if (projectile.ModProjectile is NightmareLaserBeam gate && gate.IsPreview && gate.PreviewHidden)
                return;

            Texture2D tailTexture = ModContent.Request<Texture2D>(TailTexturePath).Value;

            bool preview = projectile.ModProjectile is NightmareLaserBeam previewBeam && previewBeam.IsPreview;
            float length = projectile.localAI[1];
            Vector2 unit = projectile.rotation.ToRotationVector2();
            Vector2 startWorld = projectile.Center;
            Vector2 start = startWorld - Main.screenPosition;
            float drawRotation = projectile.rotation + MathHelper.PiOver2;

            bool drewShader = TryDrawShaderBeam(projectile, startWorld, unit, length);
            if (!drewShader)
                DrawSpriteBody(projectile, lightColor, start, unit, drawRotation, length);

            // 尾焰贴图：两条路径共用；被实心块挡住时不画（否则火焰会插进墙里）
            if (!preview && projectile.localAI[2] < 0.5f)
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
            if (!preview && length > 8f)
                DrawTipFlash(projectile, start, unit, length);
        }

        /// <summary>在光束起点画一层 shader 涡流（LaserOriginVeil.fx），遮住生硬的截断。</summary>
        private static void DrawOriginVeil(Projectile projectile, Vector2 startWorld)
        {
            Effect effect = LuxShader.LaserOriginVeil;
            Texture2D noise = LuxNoiseTextures.Soft;
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            if (effect is not { IsDisposed: false } || noise is null || noise.IsDisposed
                || pixel is null || pixel.IsDisposed)
                return;

            float time = Main.GlobalTimeWrappedHourly;
            float sizePx = 190f * projectile.scale;
            Vector2 drawPos = startWorld - Main.screenPosition;
            Vector2 zoom = Main.GameViewMatrix.Zoom;
            Vector2 worldSize = new Vector2(sizePx) * zoom;
            Matrix view = Main.GameViewMatrix.TransformationMatrix;
            Matrix projection = Matrix.CreateOrthographicOffCenter(
                0f, Main.instance.GraphicsDevice.Viewport.Width,
                Main.instance.GraphicsDevice.Viewport.Height, 0f, 0f, 1f);

            Vector3 main = new Color(28, 10, 46).ToVector3();
            Vector3 secondary = new Color(150, 62, 232).ToVector3();
            float progress = 0.90f + 0.10f * MathF.Sin(time * 6.5f + projectile.identity);

            SpriteBatch spriteBatch = Main.spriteBatch;
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, view);

            if (VfxMaterials.TryConfigureSpriteField(
                    effect,
                    new SpriteFieldMaterial(progress, worldSize, main, secondary),
                    view * projection,
                    time))
            {
                effect.CurrentTechnique.Passes[0].Apply();
                Main.instance.GraphicsDevice.Textures[1] = noise;
                Main.instance.GraphicsDevice.SamplerStates[1] = SamplerState.LinearWrap;
                spriteBatch.Draw(pixel, drawPos, null, Color.White, 0f, new Vector2(0.5f),
                    new Vector2(sizePx), SpriteEffects.None, 0f);
            }

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, view);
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
        /// 扇区闪烁预警（覆盖真伤区）：整片都是重色（品红），起止各拉一条亮边界线。
        /// 若用于 360° 残影则按象限分界角区分重色（真伤区）/淡色（安全区）。
        /// </summary>
        private static void DrawPreviewGhosts(Projectile projectile, Vector2 startWorld, float length,
            Effect effect, Texture2D noise, float time, float scale, float widthEnv, float alphaMul = 1f)
        {
            float start = projectile.ai[0];
            float rel = MathHelper.WrapAngle(projectile.rotation - start);
            if (rel < 0f)
                rel += MathHelper.TwoPi;

            NightmareLaserBeam beam = projectile.ModProjectile as NightmareLaserBeam;
            bool sectorOnly = beam != null && beam.PreviewSectorRadians > 0f && !beam.PreviewHalfMask;

            float quadrantStart = sectorOnly
                ? 0f
                : MathF.Floor(rel / MathHelper.PiOver2) * MathHelper.PiOver2;
            float local = rel - quadrantStart;

            int quadrant = Math.Clamp((int)(rel / MathHelper.PiOver2), 0, 3);
            float split = beam != null && beam.PreviewHalfMask ? beam.PreviewSectorSplit(quadrant) : MathHelper.PiOver4;
            bool damageSecond = beam != null && beam.PreviewHalfMask && beam.PreviewSecondHalf;

            // 象限起点 / 分界（扇区预警则用扇区末端）：两条亮线
            LuxTrailBridge.Begin(effect, noise, time);
            DrawPreviewRay(startWorld, start + quadrantStart, length,
                new Color(255, 170, 255) * (0.30f * alphaMul), effect, noise, time, scale, widthEnv);
            DrawPreviewRay(startWorld, start + quadrantStart + (sectorOnly ? local : split), length,
                new Color(255, 210, 255) * (0.55f * alphaMul), effect, noise, time, scale, widthEnv);

            if (local <= 0.001f)
            {
                LuxTrailBridge.End();
                return;
            }

            const int GhostCount = 16;
            var heavyColor = new Color(255, 92, 255);
            var lightColor = new Color(80, 140, 255);

            for (int i = 0; i < GhostCount; i++)
            {
                float t = (i + 1f) / GhostCount;
                float ghostRel = MathHelper.Lerp(quadrantStart, rel, t);
                float angle = start + ghostRel;
                bool heavy = sectorOnly || (damageSecond
                    ? ghostRel - quadrantStart >= split
                    : ghostRel - quadrantStart < split);
                float alpha = (heavy ? 0.40f : 0.08f) * (0.25f + 0.75f * t) * alphaMul;
                DrawPreviewRay(startWorld, angle, length, (heavy ? heavyColor : lightColor) * alpha,
                    effect, noise, time, scale, widthEnv);
            }

            LuxTrailBridge.End();
        }

        /// <summary>一条预览光线（重色宽度）。</summary>
        private static void DrawPreviewRay(Vector2 startWorld, float angle, float length, Color color,
            Effect effect, Texture2D noise, float time, float scale, float widthEnv)
        {
            Vector2 dir = angle.ToRotationVector2();
            _previewRayPoints[0] = startWorld;
            _previewRayPoints[1] = startWorld + dir * (length * 0.5f);
            _previewRayPoints[2] = startWorld + dir * length;

            float halfWidth = 21f * scale * widthEnv * 0.50f;
            LuxTrailBridge.DrawLinear(_previewRayPoints, -Main.screenPosition,
                halfWidth, halfWidth, color, color, effect, noise, time, 26, false);
        }

        private static readonly Vector2[] _previewRayPoints = new Vector2[3];
        private static readonly Vector2[] _samplePoints = new Vector2[5];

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
            Vector2[] points = _samplePoints;
            for (int i = 0; i < SampleCount; i++)
            {
                float t = i / (float)(SampleCount - 1);
                points[i] = startWorld + unit * (length * t);
            }

            Main.spriteBatch.End();

            float time = Main.GlobalTimeWrappedHourly;
            float scale = projectile.scale;
            NightmareLaserBeam previewBeam = projectile.ModProjectile as NightmareLaserBeam;
            bool preview = previewBeam != null && previewBeam.IsPreview;
            float previewStrength = preview ? previewBeam.PreviewStrength : 1f;
            float previewAlpha = preview ? previewBeam.PreviewAlphaOverride : -1f;
            bool previewTrail = preview && previewBeam.PreviewTrail;
            float widthScale = preview
                ? (previewTrail ? 0.50f : (previewAlpha >= 0f ? 0.5f : MathHelper.Lerp(0.30f, 0.50f, previewStrength)))
                : 1f;
            float alphaScale = preview
                ? (previewTrail ? 0.55f : (previewAlpha >= 0f ? previewAlpha : MathHelper.Lerp(0.16f, 0.55f, previewStrength)))
                : 1f;

            if (preview && previewBeam is not null)
                alphaScale *= previewBeam.PreviewBlinkFactor;

            // 扇区预警（360° 重色扇区的闪烁倒数）：铺满整个扇形，不画单条光柱
            if (preview && previewBeam is { PreviewSectorRadians: > 0f })
            {
                int sectorAge = (int)projectile.localAI[0];
                float sectorGrow = MathHelper.Clamp(sectorAge / 20f, 0f, 1f);
                float sectorClosing = MathHelper.Clamp(projectile.timeLeft / 26f, 0f, 1f);
                float sectorEnv = 0.22f + 0.78f
                    * MathHelper.SmoothStep(0f, 1f, sectorGrow)
                    * MathHelper.SmoothStep(0f, 1f, sectorClosing);

                DrawPreviewGhosts(projectile, startWorld, length, laserEffect, noise, time,
                    scale, sectorEnv, previewBeam.PreviewBlinkFactor);

                Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                    DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
                return true;
            }

            NightmareLaserBeam tailBeam = projectile.ModProjectile as NightmareLaserBeam;
            bool safeTail = tailBeam != null && tailBeam.IsSafeTailActive(projectile.rotation);
            float safeAlphaScale = safeTail ? tailBeam.SafeTailAlpha : 1f;

            // 宽度成长包络：释放时细→宽（20t），结束时宽→细（最后 26t）
            int visualAge = (int)projectile.localAI[0];
            float widthGrow = MathHelper.Clamp(visualAge / 20f, 0f, 1f);
            float widthClosing = MathHelper.Clamp(projectile.timeLeft / 26f, 0f, 1f);
            float widthEnv = 0.22f + 0.78f
                * MathHelper.SmoothStep(0f, 1f, widthGrow)
                * MathHelper.SmoothStep(0f, 1f, widthClosing);

            // 三层：外焰（暗紫）→ 主体（洋红）→ 热芯（热粉，不是纯白，避免加法削顶成白）
            // 宽度/亮度沿全长保持不变（Infernum 的激光从头到尾同宽）
            // 同一 Effect/噪声 → 合并成一次 draw call（LuxSR 无分配批次）
            float layerWidth = widthEnv * widthScale;
            Vector2 offset = -Main.screenPosition;

            LuxTrailBridge.Begin(laserEffect, noise, time);

            Color outerColor = new Color(110, 45, 200) * (0.50f * alphaScale * safeAlphaScale);
            LuxTrailBridge.DrawLinear(points, offset, 38f * scale * layerWidth, 38f * scale * layerWidth,
                outerColor, outerColor, laserEffect, noise, time, 26, true);

            Color bodyColor = new Color(205, 80, 255) * (0.60f * alphaScale * safeAlphaScale);
            LuxTrailBridge.DrawLinear(points, offset, 21f * scale * layerWidth, 21f * scale * layerWidth,
                bodyColor, bodyColor, laserEffect, noise, time, 26, true);

            Color coreColor = new Color(255, 150, 255) * (0.20f * alphaScale * safeAlphaScale);
            LuxTrailBridge.DrawLinear(points, offset, 5f * scale * layerWidth, 5f * scale * layerWidth,
                coreColor, coreColor, laserEffect, noise, time, 26, true);

            LuxTrailBridge.End();

            // 源点白热光球（参考图里的那颗发光球；预警假激光不画）
            Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
            if (!preview && bloom is { IsDisposed: false })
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
