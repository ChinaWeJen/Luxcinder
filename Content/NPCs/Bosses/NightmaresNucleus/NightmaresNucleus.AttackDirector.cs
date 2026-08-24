using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private const string TextKeyRoot = "Mods.Luxcinder.NightmaresNucleus";
    private const int DefaultRecoveryTicks = 84;
    private const int AcceleratedRecoveryTicks = 60;
    private const int EnragedRecoveryTicks = 42;
    private const int HeavyAttackRecoveryBonusTicks = 12;
    private const float EnragedRecoveryHealthRatio = 0.3f;

    private DirectorAttack _directorAttack;
    private DirectorAttack _lastCompletedDirectorAttack;
    private int _directorTimer;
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
        PainShroud,
        InfiniteNightmare
    }

    private static readonly DirectorAttack[][] PhasePatterns =
    {
        new DirectorAttack[0],
        new[]
        {
            DirectorAttack.NightmareBreath,
            DirectorAttack.FourfoldPrisonLight,
            DirectorAttack.DazedGrasp
        },
        new[]
        {
            DirectorAttack.TripleBoundaryCut,
            DirectorAttack.NightmareBreath,
            DirectorAttack.TwinBoundaryConvergence,
            DirectorAttack.SoulDevourerHatch
        },
        new[]
        {
            DirectorAttack.CorruptedStarJoke,
            DirectorAttack.FourfoldPrisonLight,
            DirectorAttack.TwinBoundaryConvergence
        },
        new[]
        {
            DirectorAttack.PainShroud,
            DirectorAttack.TwinBoundaryConvergence,
            DirectorAttack.CorruptedStarBloom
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

        _directorTimer++;
        if (_directorAttack == DirectorAttack.Rest)
        {
            if (_directorTimer >= GetRecoveryTicks())
                BeginNextDirectorAttack();
            return;
        }

        UpdateCurrentDirectorAttack();
    }

    private void BeginNextDirectorAttack()
    {
        DirectorAttack[] pattern = PhasePatterns[_combatPhase];
        DirectorAttack next = pattern[_directorPatternIndex % pattern.Length];
        _directorPatternIndex = (_directorPatternIndex + 1) % pattern.Length;
        BeginDirectorAttack(next);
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
                SpawnDazedGrasp();
                break;
            case DirectorAttack.CorruptedStarJoke:
                BeginCorruptedStarJoke();
                break;
            case DirectorAttack.PainShroud:
                BeginPainShroud();
                break;
            case DirectorAttack.InfiniteNightmare:
                BeginInfiniteNightmare();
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

    private void SpawnDazedGrasp()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        NPCUtils.TargetIfRequired(this);
        Player target = NPCUtils.GetTargetPlayer(NPC.target);
        if (target == null)
            return;

        Vector2 spawnPosition = target.Center + new Vector2(Main.rand.NextFloat(-110f, 110f), 760f);
        NPC grasp = NPC.NewNPCDirect(
            NPC.GetSource_FromAI(),
            spawnPosition,
            ModContent.NPCType<NucleusDazedGrasp>());
        grasp.ai[1] = NPC.whoAmI;
        grasp.netUpdate = true;
    }

    private int GetRecoveryTicks()
    {
        float lifeRatio = NPC.lifeMax > 0 ? NPC.life / (float)NPC.lifeMax : 1f;
        int recoveryTicks = lifeRatio <= EnragedRecoveryHealthRatio
            ? EnragedRecoveryTicks
            : lifeRatio <= BoundaryPhaseHealthRatio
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
            or DirectorAttack.PainShroud;
    }

    private void CompleteDirectorAttack()
    {
        _lastCompletedDirectorAttack = _directorAttack;
        StopLaserAttack();
        StopStaticLaserAttack();
        StopSpecialLaserAttack();
        NPC.dontTakeDamage = false;
        _directorAttack = DirectorAttack.Rest;
        _directorTimer = 0;
        NPC.netUpdate = true;
    }

    private void StopDirectorAttack()
    {
        if (_directorAttack == DirectorAttack.Rest)
            return;
        CompleteDirectorAttack();
    }

    private void DespawnAfterPartyWipe()
    {
        ClearAllLaserProjectiles();
        ClearOwnedAttackProjectiles();
        ClearSummonedDevourers();
        ClearDazedGrasps();
        ClearNightmareGrasps();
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
        ClearDazedGrasps();
        _directorPatternIndex = 0;
        if ((NucleusPhase)_combatPhase == NucleusPhase.BeforeAwakening)
            BeginDirectorAttack(DirectorAttack.InfiniteNightmare);
        else
            _directorTimer = 0;
        _directorPhaseSerial++;
        NPC.netUpdate = true;
        ShowDirectorPhaseName((NucleusPhase)_combatPhase);
    }

    private void ShowDirectorPhaseName(NucleusPhase phase)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        string text = Language.GetTextValue($"{TextKeyRoot}.Phases.{phase}");
        CombatText.NewText(NPC.Hitbox, new Color(235, 210, 255), text, dramatic: true);
    }
}
