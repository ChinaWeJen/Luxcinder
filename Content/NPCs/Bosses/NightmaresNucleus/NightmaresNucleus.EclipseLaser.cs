using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

/// <summary>
/// 二阶段 · 本体激光（策划 2026-11-24 定案）：
/// 1. 本体 360° 假激光预警：从正上方顺时针，每个 90° 象限前 45° 重色（会打），后 45° 淡色（安全）；此阶段本体可受击；
/// 2. 预警期间 4 只虚影飞到四个角落；
/// 3. 按 **左下 → 左上 → 右上 → 右下** 顺序，每只虚影扫一个 45° 重色扇区（游戏角度）：
///    左下 -90~-45、左上 0~45、右上 90~135、右下 180~225；其余 45° 是安全区。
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
    /// <summary>360° 预警再平缓一档（接近匀速）。</summary>
    private const float EclipseWarningCurve = 1.5f;

    /// <summary>攻击顺序：左下(3) → 左上(0) → 右上(1) → 右下(2)。</summary>
    private static readonly int[] EclipseCornerOrder = { 3, 0, 1, 2 };

    /// <summary>每个角负责的扇区起始角（游戏角度：0=右，+90=下）。</summary>
    private static readonly float[] EclipseSectorStarts =
    {
        -MathHelper.PiOver2,   // -90° → -45°（左下）
        0f,                    // 0°   → 45°（左上）
        MathHelper.PiOver2,    // 90°  → 135°（右上）
        MathHelper.Pi           // 180° → 225°（右下）
    };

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
            var preview = Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                origin,
                Vector2.Zero,
                beamType,
                0,
                0f);
            preview.ai[0] = EclipseSectorStarts[step];
            preview.ai[2] = NightmareLaserBeam.FixedStaticMode;
            preview.timeLeft = EclipseBlinkTicks;

            if (preview.ModProjectile is NightmareLaserBeam previewBeam)
            {
                previewBeam.BindToBoss(NPC.whoAmI, emitOriginRing: false);
                previewBeam.BindPreview();
                previewBeam.BindPreviewSector(MathHelper.ToRadians(EclipseSectorDegrees));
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

    /// <summary>第 <paramref name="step"/> 步：对应角落扫 90°（前 45° 真激光，后 45° 无伤、alpha 0.8 的安全区）。</summary>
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
            beam.BindSweep(EclipseSectorStarts[step], EclipseSectorDegrees * 2f, EclipseSweepTicks, EclipseSweepCurve);
            beam.BindSafeTail(EclipseSectorDegrees, 0.4f);   // 后半段进入安全区：无伤、alpha 40%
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
