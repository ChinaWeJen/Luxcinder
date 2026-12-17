using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

/// <summary>
/// 二阶段 · 本体激光（策划定案）：
/// 1. 本体 360° 无伤预警：从正上方顺时针按 f(x)=ax² 加速扫一圈，只在每轮选中的 4 个「真伤区」显示
///    （整轮二选一，均以场地对角线为分界：基准图案取对角线之前，变种图案取对角线之后）此阶段本体可受击；
/// 2. 预警期间 4 只虚影飞到四个角落；
/// 3. 按 **左下 → 左上 → 右上 → 右下** 顺序，每只虚影顺时针扫满 90° 象限，以**场地对角线**为分界：
///    基准图案 = 对角线前重色真伤害、到对角线才开始淡色无伤；
///    变种图案（扫射区域相反）= 对角线前淡色无伤、过对角线后重色真伤害；
/// 4. 结束后开 5 秒虚影受击窗，每只虚影只承受 30% 伤害。
/// </summary>
public partial class NightmaresNucleus
{
    private static readonly int EclipseWarningTicks = NightmareLaserBeam.ScaleDurationTicks(90);
    private const int EclipseBlinkCount = 3;      // 紫色预警闪 3 下
    private const int EclipseBlinkInterval = 30;  // 0.5s 一次
    private const int EclipseBlinkTicks = EclipseBlinkCount * EclipseBlinkInterval;
    private const int EclipseBlinkOnTicks = 18;   // 亮 0.3s / 暗 0.2s
    private static readonly int EclipseSweepTicks = NightmareLaserBeam.ScaleDurationTicks(80); // 90° 全程（前 45° 重色 + 后 45° 安全）
    private const int EclipseStepGap = 60;        // 每步之间留 1 秒
    private static readonly int EclipseStepInterval = EclipseSweepTicks + EclipseStepGap;
    private const int EclipseTailTicks = 24;
    private const float EclipseSectorDegrees = 45f;
    /// <summary>扫射曲线：2 = 比默认 t³ 平缓（峰值速度更低）。</summary>
    private const float EclipseSweepCurve = 2f;
    /// <summary>
    /// 360° 预警速率 f(t)=at²（角速度 ∝ t²）⇒ 角度 ∝ t³，对应 BindSweep 的 curvePower=3。
    /// </summary>
    private const float EclipseWarningCurve = 3f;

    /// <summary>攻击顺序：左下(3) → 左上(0) → 右上(1) → 右下(2)（沿用现状：从第 3 象限开始）。</summary>
    private static readonly int[] EclipseCornerOrder = { 3, 0, 1, 2 };

    /// <summary>本轮随机图案：true = 变种（对角线前无伤、对角线后真伤）；false = 基准（对角线前真伤、对角线后无伤）。</summary>
    private bool _eclipseSecondHalf;

    /// <summary>第 <paramref name="step"/> 步对应象限的起始角（游戏角度：0=右，+90=下，从正上方起顺时针）。</summary>
    private static float EclipseQuadrantStart(int step)
        => -MathHelper.PiOver2 + step * MathHelper.PiOver2;

    /// <summary>第 <paramref name="step"/> 步真伤区的起始角（以场地对角线为分界，按本轮图案取前半或后半）。</summary>
    private float EclipseDamageStart(int step, float diagonalDegrees)
        => EclipseQuadrantStart(step) + (_eclipseSecondHalf ? MathHelper.ToRadians(diagonalDegrees) : 0f);

    /// <summary>第 <paramref name="step"/> 步真伤区的角度跨度（基准 = 对角线前，变种 = 对角线后）。</summary>
    private float EclipseDamageSpanDegrees(float diagonalDegrees)
        => _eclipseSecondHalf ? EclipseSectorDegrees * 2f - diagonalDegrees : diagonalDegrees;

    private const int EclipseShadowFadeTicks = 24;
    private float _eclipseShadowLevel;
    private int _eclipseStepSpawned = -1;
    private int _eclipseFiringOrder = -1;
    private bool _eclipseBlinkSpawned;
    private int _eclipseSweepBeamId = -1;
    private readonly float[] _eclipseSweepLengths = new float[4];

    internal int EclipseFiringOrder => _eclipseFiringOrder;

    private void BeginEclipseLaser()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        _eclipseStepSpawned = -1;
        _eclipseFiringOrder = -1;
        _eclipseBlinkSpawned = false;
        _eclipseSweepBeamId = -1;
        _eclipseSecondHalf = Main.rand.NextBool();
        _eclipseShadowLevel = 0f;
        NPC.alpha = 0;
        // 360° 预警期间本体可受击；等预警结束进入四角激光时再关闭受击判定
        NPC.dontTakeDamage = false;
        NPC.netUpdate = true;
        Array.Clear(_eclipseSweepLengths, 0, _eclipseSweepLengths.Length);

        Mod.Logger.Info("[Eclipse] begin 360 warning");

        // 预警期间虚影飞到四个角落
        SetPhantomEclipseCornerAnchor();

        // 360° 假激光预警：从正上方顺时针扫一圈
        var fake = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            GetLaserOrigin(),
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserBeam>(),
            0,
            0f);
        fake.hostile = false;
        fake.friendly = false;
        if (fake.ModProjectile is NightmareLaserBeam fakeBeam)
        {
            fakeBeam.BindToBoss(NPC.whoAmI, emitOriginRing: false);
            fakeBeam.BindSweep(-MathHelper.PiOver2, 360f, EclipseWarningTicks, EclipseWarningCurve);
            fakeBeam.BindPreview(trail: true);
            var quadrantSplits = new float[EclipseCornerOrder.Length];
            for (int step = 0; step < quadrantSplits.Length; step++)
                quadrantSplits[step] = MathHelper.ToRadians(EclipseDiagonalOffsetDegrees(step));
            fakeBeam.BindPreviewHalfMask(_eclipseSecondHalf, quadrantSplits);
        }
        fake.netUpdate = true;
        _eclipseSweepBeamId = fake.whoAmI;
        NPC.netUpdate = true;
    }

    /// <summary>
    /// 记录 360° 扫描线在每个象限跑到的最远距离（localAI[1] 已含挡墙截断），
    /// 供闪烁扇区复用同一个半径。
    /// </summary>
    private void RecordEclipseSweepLength()
    {
        if (_eclipseSweepBeamId < 0 || _eclipseSweepBeamId >= Main.maxProjectiles)
            return;

        Projectile beam = Main.projectile[_eclipseSweepBeamId];
        if (!beam.active || beam.type != ModContent.ProjectileType<NightmareLaserBeam>())
            return;

        float rel = MathHelper.WrapAngle(beam.rotation + MathHelper.PiOver2);
        if (rel < 0f)
            rel += MathHelper.TwoPi;

        int index = (int)(rel / MathHelper.PiOver2);
        if (index < 0 || index >= _eclipseSweepLengths.Length)
            return;

        float length = beam.localAI[1];
        if (length > _eclipseSweepLengths[index])
            _eclipseSweepLengths[index] = length;
    }

    /// <summary>
    /// 每个扇区闪 3 下（0.5s 一次），闪完虚影才开始扫射。
    /// 虚影自身不再单独预警——扇区已经指明了危险方向。
    /// </summary>
    private void SpawnEclipseBlinkPreviews()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int beamType = ModContent.ProjectileType<NightmareLaserBeam>();
        Vector2 origin = GetLaserOrigin();

        for (int step = 0; step < EclipseCornerOrder.Length; step++)
        {
            float diagonalDegrees = EclipseDiagonalOffsetDegrees(step);
            float sectorStart = EclipseDamageStart(step, diagonalDegrees);
            float sectorSpan = MathHelper.ToRadians(EclipseDamageSpanDegrees(diagonalDegrees));

            var preview = Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                origin,
                Vector2.Zero,
                beamType,
                0,
                0f);
            preview.ai[0] = sectorStart;
            preview.ai[2] = NightmareLaserBeam.FixedStaticMode;
            preview.timeLeft = EclipseBlinkTicks;

            if (preview.ModProjectile is NightmareLaserBeam previewBeam)
            {
                previewBeam.BindToBoss(NPC.whoAmI, emitOriginRing: false);
                previewBeam.BindPreview();
                previewBeam.BindPreviewSector(sectorSpan);
                previewBeam.BindPreviewBlink(EclipseBlinkInterval, EclipseBlinkOnTicks);

                // 半径复用当初 360° 扫描线在该象限跑到的最远距离，保证"闪的条和扫的线一样长"
                if (_eclipseSweepLengths[step] > 0f)
                    previewBeam.BindPreviewLength(_eclipseSweepLengths[step]);
            }

            preview.netUpdate = true;
        }
    }

    /// <summary>四角虚影激光开始时本体渐隐进暗影；结束后渐显回来。</summary>
    private void UpdateEclipseShadow(bool hidden)
    {
        float step = 1f / EclipseShadowFadeTicks;
        float target = hidden ? 1f : 0f;
        _eclipseShadowLevel = target > _eclipseShadowLevel
            ? MathF.Min(target, _eclipseShadowLevel + step)
            : MathF.Max(target, _eclipseShadowLevel - step);

        NPC.alpha = (int)MathF.Round(_eclipseShadowLevel * 255f);
    }

    private void UpdateEclipseLaser()
    {
        int timer = _directorTimer;
        int attackStart = EclipseWarningTicks + EclipseBlinkTicks;

        // 360° 预警**扫完之后**才开始闪（闪 3 下 → 虚影才开火），不与扫描重叠
        if (timer < EclipseWarningTicks)
        {
            // 360° 预警阶段：本体保持可见、可受击
            if (NPC.dontTakeDamage)
                NPC.dontTakeDamage = false;
            UpdateEclipseShadow(false);
            RecordEclipseSweepLength();
            return;
        }

        // 360° 预警结束 → 本体渐隐入暗影，关闭受击判定直到本次攻击结束
        if (!NPC.dontTakeDamage)
        {
            NPC.dontTakeDamage = true;
            NPC.netUpdate = true;
        }

        if (!_eclipseBlinkSpawned)
        {
            _eclipseBlinkSpawned = true;
            SpawnEclipseBlinkPreviews();
        }

        if (timer < attackStart)
        {
            // 闪烁预警阶段提前渐隐，和 RelayLaser 的 Gather 一样，正式四角激光开始时本体已经完全隐入暗影
            UpdateEclipseShadow(true);
            return;
        }

        int attackTimer = timer - attackStart;
        int step = attackTimer / EclipseStepInterval;
        int stepOffset = attackTimer % EclipseStepInterval;

        _eclipseFiringOrder = step >= 0 && step < EclipseCornerOrder.Length && stepOffset < EclipseSweepTicks
            ? EclipseCornerOrder[step]
            : -1;

        if (step >= EclipseCornerOrder.Length)
        {
            UpdateEclipseShadow(false);
            if (attackTimer >= EclipseCornerOrder.Length * EclipseStepInterval + EclipseTailTicks)
                CompleteDirectorAttack();
            return;
        }

        // 四角虚影开始扫射：本体进入暗影
        UpdateEclipseShadow(true);

        if (step != _eclipseStepSpawned)
        {
            _eclipseStepSpawned = step;
            SpawnEclipseStepBeam(step);
        }
    }

    /// <summary>
    /// 第 <paramref name="step"/> 步虚影激光从象限起点顺时针扫到「场地对角线」所经过的角度。
    /// 对角线 = 光束起点角落指向场地中心的连线（也就是角落到对角角落的连线），
    /// 所以对角角落会落在象限的 25° 或 65° 附近（场地是 200×104 的宽矩形，不是 45°）。
    /// </summary>
    private float EclipseDiagonalOffsetDegrees(int step)
    {
        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        if (bounds == Rectangle.Empty || bounds.Width <= 8 || bounds.Height <= 8)
            return EclipseSectorDegrees;

        int order = EclipseCornerOrder[step];
        Vector2 origin = GetRelayGuardCorner(NPC, order);
        Vector2 center = new((bounds.Left + bounds.Right) * 8f, (bounds.Top + bounds.Bottom) * 8f);
        float diagonalAngle = (center - origin).SafeNormalize(Vector2.UnitX).ToRotation();
        float offset = MathHelper.ToDegrees(MathHelper.WrapAngle(diagonalAngle - EclipseQuadrantStart(step)));
        if (offset < 0f)
            offset += 360f;

        // 对角线必然落在该象限 90° 内部；夹一下防御异常数据
        return MathHelper.Clamp(offset, 1f, EclipseSectorDegrees * 2f - 1f);
    }

    /// <summary>
    /// 第 <paramref name="step"/> 步：对应角落顺时针扫满 90°。
    /// 以场地对角线为界：前半图案 = 对角线前真伤、到对角线才开始无伤；
    /// 后半图案扫射区域相反 = 对角线前无伤、过对角线后真伤。
    /// </summary>
    private void SpawnEclipseStepBeam(int step)
    {
        int order = EclipseCornerOrder[step];
        Vector2 corner = GetRelayGuardCorner(NPC, order);

        var real = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            corner,
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserBeam>(),
            LaserDamage,
            0f);
        if (real.ModProjectile is NightmareLaserBeam beam)
        {
            beam.BindToBoss(NPC.whoAmI, emitOriginRing: true, growTicksOverride: 8);
            // 两种图案都是从象限起点顺时针扫满 90°，区别只在场地对角线的哪一侧是真伤区
            beam.BindSweep(EclipseQuadrantStart(step), EclipseSectorDegrees * 2f, EclipseSweepTicks, EclipseSweepCurve);
            float diagonalDegrees = EclipseDiagonalOffsetDegrees(step);
            if (_eclipseSecondHalf)
                beam.BindSafeHead(diagonalDegrees, 0.4f);    // 对角线前无伤（alpha 40%），过对角线后恢复真伤害
            else
                beam.BindSafeTail(diagonalDegrees, 0.4f);    // 到场地对角线才开始无伤（alpha 40%）
        }
        real.netUpdate = true;

        NPC.netUpdate = true;
    }

    private void SetPhantomEclipseCornerAnchor()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int type = PhantomType;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != type || (int)candidate.ai[0] != NPC.whoAmI)
                continue;

            candidate.ai[3] = NightmarePhantom.EclipseCornerAnchor;
            candidate.netUpdate = true;
        }
    }

    /// <summary>攻击结束/中断：把临时去角落的虚影收回本体。</summary>
    private void RestorePhantomEclipseAnchor()
    {
        _eclipseFiringOrder = -1;
        _eclipseShadowLevel = 0f;
        NPC.alpha = 0;
        NPC.dontTakeDamage = false;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int type = PhantomType;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != type || (int)candidate.ai[0] != NPC.whoAmI)
                continue;
            if ((int)candidate.ai[3] != (int)NightmarePhantom.EclipseCornerAnchor)
                continue;

            candidate.ai[3] = 0f;
            candidate.netUpdate = true;
        }
    }
}
