using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Luxcinder.Common;
using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private const string TextKeyRoot = "Mods.Luxcinder.NightmaresNucleus";
    private const int DefaultRecoveryTicks = 96;
    private const int AcceleratedRecoveryTicks = 78;
    private const int EnragedRecoveryTicks = 66;
    private const int HeavyAttackRecoveryBonusTicks = 18;
    private const float EnragedRecoveryHealthRatio = 0.3f;
    private const int DazedGraspPhaseThreeCount = 2;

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
            DirectorAttack.FourfoldPrisonLight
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

        UpdateEncounterTarget();
        if (!NPC.HasValidTarget)
        {
            _targetlessTimer++;
            if (_targetlessTimer >= 10 * 60)
            {
                DespawnAfterPartyWipe();
                return;
            }
            if (_directorAttack == DirectorAttack.InfiniteNightmare)
            {
                _directorTimer++;
                UpdateInfiniteNightmare();
            }
            else
                StopDirectorAttack();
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

    private void UpdateEncounterTarget()
    {
        Rectangle chamber = NightmarePlaceCorruptionGen.BuildingBounds;
        if (!NightmarePlaceCorruptionGen.HasNewArena ||
            !chamber.Contains((int)(NPC.Center.X / 16f), (int)(NPC.Center.Y / 16f)))
        {
            NPC.TargetClosest(false);
            return;
        }

        // Keep a small entrance/retreat buffer without treating distant world players as combatants.
        chamber.Inflate(24, 24);
        int target = Main.maxPlayers;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (player == null || !player.active || player.dead || player.ghost ||
                !chamber.Contains((int)(player.Center.X / 16f), (int)(player.Center.Y / 16f)))
                continue;
            float distance = Vector2.DistanceSquared(player.Center, NPC.Center);
            if (distance < nearest)
            { nearest = distance; target = i; }
        }
        if (NPC.target != target)
        {
            NPC.target = target;
            NPC.netUpdate = true;
        }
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
                SpawnDazedGrasp(0);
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

    private void SpawnDazedGrasp(int slotIndex)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 spawnPos;
        if (GroundSnapper.TryFindGroundBelow(NPC.Center, 60, out Vector2 groundPos))
            spawnPos = groundPos;
        else
            spawnPos = NPC.Center + new Vector2(0f, 160f);

        Projectile portal = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            spawnPos,
            Vector2.Zero,
            ModContent.ProjectileType<DazedGraspPortal>(),
            0, 0, Main.myPlayer, slotIndex, NPC.whoAmI);
        portal.netUpdate = true;
    }

    private void UpdateDazedGraspCompanions()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsEyeAwake)
            return;

        if ((NucleusPhase)_combatPhase != NucleusPhase.NightmareAwakening)
            return;

        if (HasAliveDazedGrasp())
            return;

        SpawnDazedGrasp(0);
    }

    private bool HasAliveDazedGrasp()
    {
        int graspType = ModContent.NPCType<NucleusDazedGrasp>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (candidate.active && candidate.type == graspType && (int)candidate.ai[1] == NPC.whoAmI)
                return true;
        }

        int portalType = ModContent.ProjectileType<DazedGraspPortal>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile candidate = Main.projectile[i];
            if (candidate.active && candidate.type == portalType && (int)candidate.ai[1] == NPC.whoAmI)
                return true;
        }

        return false;
    }

    private void FillDazedGraspsTo(int targetCount)
    {
        int graspType = ModContent.NPCType<NucleusDazedGrasp>();
        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != graspType || (int)candidate.ai[1] != NPC.whoAmI)
                continue;

            count++;
        }

        for (int i = count; i < targetCount; i++)
            SpawnDazedGrasp(i);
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
        NucleusPhase newPhase = (NucleusPhase)_combatPhase;
        if (newPhase == NucleusPhase.BoundaryDisorder)
            FillDazedGraspsTo(DazedGraspPhaseThreeCount);
        else if (newPhase != NucleusPhase.CorruptedMemoryProliferation)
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
