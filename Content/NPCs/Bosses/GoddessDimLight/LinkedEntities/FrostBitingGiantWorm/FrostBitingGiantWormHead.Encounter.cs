using Luxcinder.Content.NPCs.Bosses.GoddessDimLight;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

internal sealed partial class FrostBitingGiantWormHead
{
    internal bool IsRetreated => _encounterRetreated;
    internal bool IsCoopChargeThreat => _state == AttackState.SpikeWindup
        || _state == AttackState.SpikeCharging;

    internal void EnableLegacySkillsForTesting() => _legacyOpeningSkills = true;

    private bool TryGetEncounterGoddess(out GoddessDimLight goddess)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc == null || !npc.active || npc.life <= 0)
                continue;
            if (npc.ModNPC is GoddessDimLight found)
            {
                goddess = found;
                return true;
            }
        }
        goddess = null;
        return false;
    }

    private bool IsGoddessSlashThreat()
        => TryGetEncounterGoddess(out GoddessDimLight goddess)
            && !goddess.IsRetreating
            && goddess.IsSlashAttackThreat;

    // Duo phase 2 (Solo): the Goddess has withdrawn and the worm fights alone.
    // The dormant FrostOrbit -> FrostSkyStrike opening combo is released once on entering this phase.
    private bool IsWormSoloPhaseActive()
        => !_encounterRetreated
            && TryGetEncounterGoddess(out GoddessDimLight goddess)
            && goddess.IsWormSoloActive;

    // After the one-shot opening combo, each finished charge cycle in Solo has a low chance
    // to release FrostSkyStrike on its own as the worm's ultimate.
    internal const float SoloUltimateChance = 0.15f;

    internal static bool RollSoloUltimate(float roll) => roll < SoloUltimateChance;

    // Solo phase 2 cycling attack: every other finished charge cycle becomes FrostArcDive.
    // The request is queued at the end of SpikeDiving and only fires after the whole worm has
    // completely burrowed into the ground.
    internal const int SoloArcDiveCycleInterval = 2;
    private int _soloChargeCycles;
    private bool _soloArcDivePending;

    internal static bool IsSoloArcDiveCycle(int completedChargeCycles)
        => completedChargeCycles > 0 && completedChargeCycles % SoloArcDiveCycleInterval == 1;

    private bool TryBeginSoloUltimate()
    {
        if (!IsAuthority || !_openingAttackDone || !IsWormSoloPhaseActive())
            return false;
        if (!RollSoloUltimate(Main.rand.NextFloat(1f)))
            return false;
        _headContact = false;
        _steering.Reset();
        _skyFlyStartTick = 0;
        SetState(AttackState.FrostSkyStrike);
        return true;
    }

    private bool TryQueueSoloArcDive()
    {
        if (!IsAuthority || !_openingAttackDone || !IsWormSoloPhaseActive())
            return false;
        _soloChargeCycles++;
        if (!IsSoloArcDiveCycle(_soloChargeCycles))
            return false;
        _headContact = false;
        _soloArcDivePending = true;
        return true;
    }

    private void BeginFrostArcDive()
    {
        _headContact = false;
        _steering.Reset();
        SetState(AttackState.FrostArcDive);
    }

    private void UpdateEncounterRetreat(Player target)
    {
        bool shouldRetreat = TryGetEncounterGoddess(out GoddessDimLight goddess)
            && goddess.ShouldWormRetreat;
        if (IsAuthority && shouldRetreat != _encounterRetreated)
        {
            _encounterRetreated = shouldRetreat;
            _soloArcDivePending = false;
            _headContact = false;
            _steering.Reset();
            _stateTimer = 0;
            _state = AttackState.Burrowing;
            NPC.velocity = Vector2.Zero;
            if (shouldRetreat)
            {
                NPC.alpha = 255;
                NPC.dontTakeDamage = true;
            }
            else
            {
                NPC.alpha = 0;
                NPC.dontTakeDamage = false;
                _surfaceY = FindSurfaceY(target.Center);
            }
            NPC.netUpdate = true;
        }

        if (_encounterRetreated)
        {
            NPC.alpha = 255;
            NPC.dontTakeDamage = true;
            _headContact = false;
        }
        else
        {
            NPC.dontTakeDamage = false;
            if (!_legacyOpeningSkills && _state == AttackState.Burrowing)
                NPC.alpha = 0;
        }
    }
}
