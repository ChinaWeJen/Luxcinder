using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

/// <summary>
/// 二阶段 · 本体激光（策划 2026-11-24 定案）：
/// 1. 本体 360° 假激光预警：从正上方顺时针，每个 90° 象限前 45° 重色（会打），后 45° 淡色（安全）；
/// 2. 预警期间 4 只虚影飞到四个角落；
/// 3. 按 **左下 → 左上 → 右上 → 右下** 顺序，每只虚影扫一个 45° 重色扇区（游戏角度）：
///    左下 -90~-45、左上 0~45、右上 90~135、右下 180~225；其余 45° 是安全区。
/// </summary>
public partial class NightmaresNucleus
{
    private const int EclipseWarningTicks = 90;
    private const int EclipseSweepTicks = 80;     // 90° 全程（前 45° 重色 + 后 45° 安全）
    private const int EclipseStepGap = 60;        // 每步之间留 1 秒
    private const int EclipseStepInterval = EclipseSweepTicks + EclipseStepGap;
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

    private int _eclipseStepSpawned = -1;
    private int _eclipseFiringOrder = -1;

    internal int EclipseFiringOrder => _eclipseFiringOrder;

    private void BeginEclipseLaser()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        _eclipseStepSpawned = -1;
        _eclipseFiringOrder = -1;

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
        NPC.netUpdate = true;
    }

    private void UpdateEclipseLaser()
    {
        int timer = _directorTimer;
        int attackStart = EclipseWarningTicks;

        if (timer < attackStart)
            return;

        int attackTimer = timer - attackStart;
        int step = attackTimer / EclipseStepInterval;
        int stepOffset = attackTimer % EclipseStepInterval;

        _eclipseFiringOrder = step >= 0 && step < EclipseCornerOrder.Length && stepOffset < EclipseSweepTicks
            ? EclipseCornerOrder[step]
            : -1;

        if (step >= EclipseCornerOrder.Length)
        {
            if (attackTimer >= EclipseCornerOrder.Length * EclipseStepInterval + EclipseTailTicks)
                CompleteDirectorAttack();
            return;
        }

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
