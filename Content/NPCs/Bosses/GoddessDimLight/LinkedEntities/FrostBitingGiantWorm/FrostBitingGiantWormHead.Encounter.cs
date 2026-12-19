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

    private void UpdateEncounterRetreat(Player target)
    {
        bool shouldRetreat = TryGetEncounterGoddess(out GoddessDimLight goddess)
            && goddess.ShouldWormRetreat;
        if (IsAuthority && shouldRetreat != _encounterRetreated)
        {
            _encounterRetreated = shouldRetreat;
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
