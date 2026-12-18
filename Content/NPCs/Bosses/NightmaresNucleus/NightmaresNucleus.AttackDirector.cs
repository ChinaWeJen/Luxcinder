using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Luxcinder.Common;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private const string TextKeyRoot = "Mods.Luxcinder.NightmaresNucleus";
    private const int DefaultRecoveryTicks = 84;
    private const int AcceleratedRecoveryTicks = 60;
    private const int EnragedRecoveryTicks = 42;
    private const int HeavyAttackRecoveryBonusTicks = 12;
    private const float EnragedRecoveryHealthRatio = 0.3f;
    /// <summary>二阶段常驻的恍惚之握数量（新案：2 只伪 3D 环绕本体）。</summary>
    private const int DazedGraspCount = 2;

    private DirectorAttack _directorAttack;
    internal bool IsFirstPhase => (NucleusPhase)_combatPhase == NucleusPhase.FirstPhase;
    private DirectorAttack _lastCompletedDirectorAttack;
    /// <summary>最近完成的 2 个攻击（[0] = 最近一次，[1] = 上一次），用于检查攻击间隔。</summary>
    private readonly DirectorAttack[] _recentCompletedAttacks = new DirectorAttack[2];
    private int _directorTimer;
    private int _dazedGraspRefillTimer;
    private int _directorPatternIndex;
    private int _directorPhaseSerial;
    private int _lastDirectorPhaseSerial;
    private int _targetlessTimer;

    private enum DirectorAttack : byte
    {
        Rest,
        NightmareBreath,            // 梦魇吐息
        FourfoldPrisonLight,        // 四相狱光
        SoulDevourerHatch,          // 噬魂孵化
        TripleBoundaryCut,          // 三重断界
        TwinBoundaryConvergence,    // 双界合围
        CorruptedStarBloom,         // 腐星散华
        DazedGrasp,                  // 眩晕之握
        CorruptedStarJoke,
        ShadowBombardment,          // 腐影轰击（N3：20f 预警 + 3 轮 × 7 点圆判定）
        RelayLaser,                 // 四角接力激光（N5：虚影守角 + 本体隐没）
        PainShroud,
        InfiniteNightmare,
        // ── 2026-11-20 新案（替换旧攻击池）──
        SweepLaser,                 // 1-1 120° 加速扫射 + 花反击
        GraspSpiral,                // 1-2 恍惚之握螺旋外扩
        PhantomBombard,             // 2-1 虚影散开 + 3×7 点轰炸
        RelayInverse,               // 2-2 四角反向接力激光
        MandalaFlower,              // 2-3 花引导弹 → 曼陀罗弹幕
        CoreVines,                  // 2-4 十字/X/十字 三连藤蔓（30f 预警，顺逆顺偏转 15°）
        EclipseSweep                // 二阶段本体激光：360° 假激光预警 → 45° 正式扫射
    }

    private static readonly DirectorAttack[][] PhasePatterns =
    {
        new DirectorAttack[0],
        // 一阶段（新案）：扫射 / 握螺旋 / 十字藤蔓三连轮
        new[]
        {
            DirectorAttack.SweepLaser,
            DirectorAttack.GraspSpiral,
            DirectorAttack.CoreVines
        },
        // 二阶段（新案）：虚影轰炸 / 四角反向接力 / 曼陀罗 / 本体 360° 预警 + 45° 扫射
        new[]
        {
            DirectorAttack.PhantomBombard,
            DirectorAttack.RelayInverse,
            DirectorAttack.MandalaFlower,
            DirectorAttack.EclipseSweep
        }
    };

    private void UpdateAttackDirector()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        NPC.TargetClosest(false);
        if (!NPC.HasValidTarget)
        {
            StopDirectorAttack();
            _targetlessTimer++;
            if (_targetlessTimer >= 10 * 60)
                DespawnAfterPartyWipe();
            return;
        }
        _targetlessTimer = 0;

        NucleusPhase phase = (NucleusPhase)_combatPhase;
        if (phase == NucleusPhase.LairSeparation || !IsEyeAwake)
        {
            StopDirectorAttack();
            _directorTimer = 0;
            return;
        }

        // 恍惚之握保底：二阶段只要缺一只就补回来（已存在/入场中的传送门会占位，不会重复）
        if (phase == NucleusPhase.SecondPhase)
        {
            if (++_dazedGraspRefillTimer >= 15 * 60)
            {
                _dazedGraspRefillTimer = 0;
                FillDazedGraspsTo(DazedGraspCount);
            }
        }
        else
        {
            _dazedGraspRefillTimer = 0;
        }

        _directorTimer++;
        if (_directorAttack == DirectorAttack.Rest)
        {
            // 轮次节拍器：恢复计时走完就开下一轮
            if (_directorTimer >= GetRecoveryTicks())
                BeginNextDirectorAttack();
            return;
        }

        UpdateCurrentDirectorAttack();
    }
    private void BeginNextDirectorAttack()
    {
        DirectorAttack[] pattern = PhasePatterns[_combatPhase];
        DirectorAttack next;
        if (pattern.Length <= 1)
        {
            next = pattern[0];
        }
        else
        {
            // 相邻不重复的随机轮换；Eclipse 激光与虚影四角激光中间至少夹 2 个其它攻击
            next = _lastCompletedDirectorAttack;
            int offset = Main.rand.Next(pattern.Length);
            for (int i = 0; i < pattern.Length; i++)
            {
                DirectorAttack candidate = pattern[(offset + i) % pattern.Length];
                if (candidate == _lastCompletedDirectorAttack || !IsDirectorAttackSpacingAllowed(candidate))
                    continue;
                next = candidate;
                break;
            }
            if (next == _lastCompletedDirectorAttack)
                next = pattern[Main.rand.Next(pattern.Length)];
        }

        BeginDirectorAttack(next);
    }

    private static bool IsEclipseLaserAttack(DirectorAttack attack)
        => attack == DirectorAttack.EclipseSweep;

    private static bool IsPhantomCornerLaserAttack(DirectorAttack attack)
        => attack is DirectorAttack.RelayLaser or DirectorAttack.RelayInverse;

    /// <summary>
    /// Eclipse 激光与虚影四角激光不能连续、也不能只隔 1 个攻击：
    /// 最近完成的 2 个攻击里只要出现其中一个，另一个就不允许被选（即中间至少夹 2 个其它攻击）。
    /// </summary>
    private bool IsDirectorAttackSpacingAllowed(DirectorAttack next)
    {
        for (int i = 0; i < _recentCompletedAttacks.Length; i++)
        {
            DirectorAttack recent = _recentCompletedAttacks[i];
            if (IsEclipseLaserAttack(next) && IsPhantomCornerLaserAttack(recent))
                return false;
            if (IsPhantomCornerLaserAttack(next) && IsEclipseLaserAttack(recent))
                return false;
        }
        return true;
    }

    private void BeginDirectorAttack(DirectorAttack attack)
    {
        _directorAttack = attack;
        _directorTimer = 0;
        NPC.netUpdate = true;

        switch (attack)
        {
            case DirectorAttack.NightmareBreath:
                BeginNightmareBreathVolley();
                break;
            case DirectorAttack.CorruptedStarBloom:
                CastDecayedStarfire();
                break;
            case DirectorAttack.SoulDevourerHatch:
                CastDevourers();
                break;
            case DirectorAttack.FourfoldPrisonLight:
                BeginStaticLaserCast();
                break;
            case DirectorAttack.TripleBoundaryCut:
                StartThreeCut();
                break;
            case DirectorAttack.TwinBoundaryConvergence:
                StartTwoFronts();
                break;
            case DirectorAttack.DazedGrasp:
                // 二阶段常驻 2 只：这里只做补刷，不额外追加
                FillDazedGraspsTo(DazedGraspCount);
                break;
            case DirectorAttack.CorruptedStarJoke:
                BeginCorruptedStarJoke();
                break;
            case DirectorAttack.ShadowBombardment:
                BeginShadowBombardment();
                break;
            case DirectorAttack.RelayLaser:
                BeginRelayLaser();
                break;
            case DirectorAttack.PainShroud:
                BeginPainShroud();
                break;
            case DirectorAttack.InfiniteNightmare:
                BeginInfiniteNightmare();
                break;
            case DirectorAttack.SweepLaser:
                BeginSweepLaser();
                break;
            case DirectorAttack.GraspSpiral:
                FillDazedGraspsTo(2);
                break;
            case DirectorAttack.PhantomBombard:
                BeginShadowBombardment();
                break;
            case DirectorAttack.RelayInverse:
                BeginRelayInverse();
                break;
            case DirectorAttack.MandalaFlower:
                BeginMandalaFlower();
                break;
            case DirectorAttack.CoreVines:
                BeginCoreVines();
                break;
            case DirectorAttack.EclipseSweep:
                BeginEclipseLaser();
                break;
        }
    }

    private void UpdateCurrentDirectorAttack()
    {
        switch (_directorAttack)
        {
            case DirectorAttack.NightmareBreath:
                UpdateNightmareBreathVolley();
                if (_directorTimer >= 70)
                    CompleteDirectorAttack();
                break;
            case DirectorAttack.SoulDevourerHatch:
            case DirectorAttack.CorruptedStarBloom:
                if (_directorTimer >= 70)
                    CompleteDirectorAttack();
                break;
            case DirectorAttack.DazedGrasp:
                if (_directorTimer >= 150)
                    CompleteDirectorAttack();
                break;
            case DirectorAttack.CorruptedStarJoke:
                UpdateCorruptedStarJoke();
                break;
            case DirectorAttack.ShadowBombardment:
                UpdateShadowBombardment();
                break;
            case DirectorAttack.RelayLaser:
                UpdateRelayLaser();
                if (!IsRelayLaserActive)
                    CompleteDirectorAttack();
                break;
            case DirectorAttack.PainShroud:
                UpdatePainShroud();
                break;
            case DirectorAttack.InfiniteNightmare:
                UpdateInfiniteNightmare();
                break;
            case DirectorAttack.FourfoldPrisonLight:
                UpdateStaticLaserAttack();
                if (_staticLaserState == StaticLaserState.Cooldown && _directorTimer > LaserTelegraphTicks)
                    CompleteDirectorAttack();
                break;
            case DirectorAttack.TripleBoundaryCut:
                UpdateLaserAttack();
                if ((LaserPhaseState)LaserPhase == LaserPhaseState.TwoFrontsDelay)
                    CompleteDirectorAttack();
                break;
            case DirectorAttack.TwinBoundaryConvergence:
                UpdateLaserAttack();
                if ((LaserPhaseState)LaserPhase == LaserPhaseState.Cooldown && _directorTimer > 1)
                    CompleteDirectorAttack();
                break;
            case DirectorAttack.SweepLaser:
                UpdateSweepLaser();
                break;
            case DirectorAttack.GraspSpiral:
                if (_directorTimer >= 150)
                    CompleteDirectorAttack();
                break;
            case DirectorAttack.PhantomBombard:
                UpdateShadowBombardment();
                break;
            case DirectorAttack.RelayInverse:
                UpdateRelayLaser();
                if (!IsRelayLaserActive)
                    CompleteDirectorAttack();
                break;
            case DirectorAttack.MandalaFlower:
                UpdateMandalaFlower();
                break;
            case DirectorAttack.CoreVines:
                UpdateCoreVines();
                break;
            case DirectorAttack.EclipseSweep:
                UpdateEclipseLaser();
                break;
        }
    }

    private void BeginStaticLaserCast()
    {
        StopStaticLaserAttack();
        InitializeStaticLaserState();
        _staticLaserState = StaticLaserState.Telegraph;
        _staticLaserTimer = 0;
        SpawnStaticTelegraphs();
        NPC.netUpdate = true;
    }

    /// <summary>
    /// 召唤恍惚之握：**传送突刺**（参考 Infernum 幽花的 EctoplasmUppercutCharges）。
    /// 不再从地面拱出、也不再有传送门圆盘 —— 直接在玩家视野上方的空处闪现，
    /// 由 44f 入场曲线一头扎进轨道（<see cref="DazedGrasp.EntryTicks"/>）。
    /// 落点火花 / 纵向光柱 / 拖尾全部在 <c>DazedGrasp.AI</c> 里客户端侧发射。
    /// </summary>
    private void SpawnDazedGrasp(int slotIndex)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        // 眩晕之握改为在**本体左右**出现：0 号左、1 号右，贴着本体两侧闪现。
        float side = slotIndex == 1 ? 1f : -1f;
        float offsetX = NPC.width * 0.5f * NPC.scale + 170f;
        Vector2 spawnPos = NPC.Center + new Vector2(side * offsetX, -30f);

        spawnPos.X = MathHelper.Clamp(spawnPos.X, 160f, (Main.maxTilesX - 10) * 16f);
        spawnPos.Y = MathHelper.Clamp(spawnPos.Y, 160f, (Main.maxTilesY - 80) * 16f);

        var grasp = NPC.NewNPCDirect(
            NPC.GetSource_FromAI(),
            (int)spawnPos.X,
            (int)spawnPos.Y,
            ModContent.NPCType<NucleusDazedGrasp>());

        grasp.Center = spawnPos;
        grasp.velocity = Vector2.Zero;
        grasp.ai[0] = slotIndex;
        grasp.ai[1] = NPC.whoAmI;
        grasp.ai[2] = slotIndex == 1 ? 0f : MathHelper.Pi; // 左生成→左侧轨道，右生成→右侧轨道
        grasp.ai[3] = 0f;
        grasp.netUpdate = true;
    }

    private void FillDazedGraspsTo(int targetCount)
    {
        int graspType = ModContent.NPCType<NucleusDazedGrasp>();
        bool[] usedSlots = new bool[targetCount];

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != graspType || (int)candidate.ai[1] != NPC.whoAmI)
                continue;

            int slot = (int)candidate.ai[0];
            if (slot >= 0 && slot < targetCount)
                usedSlots[slot] = true;
        }

        int aliveBefore = 0;
        foreach (bool used in usedSlots)
        {
            if (used)
                aliveBefore++;
        }

        for (int slot = 0; slot < targetCount; slot++)
        {
            if (usedSlots[slot])
                continue;

            SpawnDazedGrasp(slot);
            Mod.Logger.Info($"[DazedGrasp] fill {aliveBefore}/{targetCount} → spawn slot {slot}");
        }
    }

    private int GetRecoveryTicks()
    {
        float lifeRatio = NPC.lifeMax > 0 ? NPC.life / (float)NPC.lifeMax : 1f;
        int recoveryTicks = lifeRatio <= EnragedRecoveryHealthRatio
            ? EnragedRecoveryTicks
            : lifeRatio <= SecondPhaseHealthRatio
                ? AcceleratedRecoveryTicks
                : DefaultRecoveryTicks;

        if (IsHeavyDirectorAttack(_lastCompletedDirectorAttack))
            recoveryTicks += HeavyAttackRecoveryBonusTicks;

        return recoveryTicks;
    }

    private static bool IsHeavyDirectorAttack(DirectorAttack attack)
    {
        return attack is DirectorAttack.FourfoldPrisonLight
            or DirectorAttack.TwinBoundaryConvergence
            or DirectorAttack.CorruptedStarJoke
            or DirectorAttack.ShadowBombardment
            or DirectorAttack.RelayLaser
            or DirectorAttack.PainShroud;
    }

    private void CompleteDirectorAttack()
    {
        _recentCompletedAttacks[1] = _recentCompletedAttacks[0];
        _recentCompletedAttacks[0] = _directorAttack;
        _lastCompletedDirectorAttack = _directorAttack;
        StopLaserAttack();
        StopStaticLaserAttack();
        StopSpecialLaserAttack();
        // 接力激光可能被中断（掉目标/换阶段）：先还原本体 alpha、虚影归位与光束
        StopRelayLaser();
        // 象限激光可能被中断：把临时去四角的虚影收回本体
        RestorePhantomEclipseAnchor();
        // 核心藤蔓可能还在抽长/停驻：直接收回
        ClearCoreVines();
        NPC.dontTakeDamage = false;

        // 新案：虚影轰炸 / 反向接力 / 四角 360° 激光结束后给 5 秒受击窗
        if (_directorAttack is DirectorAttack.PhantomBombard or DirectorAttack.RelayInverse or DirectorAttack.EclipseSweep)
            OpenPhantomHitWindows(300);

        _directorAttack = DirectorAttack.Rest;
        _directorTimer = 0;
        NPC.netUpdate = true;
    }

    private void StopDirectorAttack()
    {
        if (_directorAttack == DirectorAttack.Rest)
            return;

        // 中断（掉目标 / 换阶段）不算一轮
        CompleteDirectorAttack();
    }

    private void DespawnAfterPartyWipe()
    {
        ClearAllLaserProjectiles();
        ClearOwnedAttackProjectiles();
        ClearSummonedDevourers();
        ClearDazedGrasps();
        ClearPhantoms();
        NPC.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
    }

    private void OnDirectorPhaseChanged()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        StopDirectorAttack();
        ClearOwnedAttackProjectiles();
        ClearSummonedDevourers();
        NucleusPhase newPhase = (NucleusPhase)_combatPhase;

        // 新案：恍惚之握只在二阶段常驻 2 只，一阶段清场
        if (newPhase == NucleusPhase.SecondPhase)
        {
            // 一阶段结束 → 上半区花丛枯萎；下半区接棒二阶段
            WitherFlowerbedHalf(top: true);
            FillDazedGraspsTo(DazedGraspCount);
        }
        else
        {
            ClearDazedGrasps();
        }

        _directorPatternIndex = 0;
        _recentCompletedAttacks[0] = DirectorAttack.Rest;
        _recentCompletedAttacks[1] = DirectorAttack.Rest;
        if (newPhase == NucleusPhase.SecondPhase)
            BeginDirectorAttack(DirectorAttack.InfiniteNightmare);
        else
            _directorTimer = 0;
        _directorPhaseSerial++;
        NPC.netUpdate = true;
        ShowDirectorPhaseName(newPhase);

        if (newPhase == NucleusPhase.SecondPhase)
            PlaySecondPhasePresentation();
    }

    private void ShowDirectorPhaseName(NucleusPhase phase)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        string text = Language.GetTextValue($"{TextKeyRoot}.Phases.{phase}");
        CombatText.NewText(NPC.Hitbox, new Color(235, 210, 255), text, dramatic: true);
    }
}
