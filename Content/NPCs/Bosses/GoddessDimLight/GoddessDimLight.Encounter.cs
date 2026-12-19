using System;
using Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight;

public sealed partial class GoddessDimLight
{
    private enum EncounterPhase : byte
    {
        None,
        MixedOpening,
        Solo,
        MixedFinal
    }

    private enum EncounterCombatant : byte
    {
        None,
        Goddess,
        Worm
    }

    private const float EncounterPhase2TriggerRatio = 0.85f;
    private const float EncounterPhase3TriggerRatio = 0.45f;
    private const int GoddessBaseDamage = 50;

    private EncounterPhase encounterPhase;
    private EncounterCombatant retreatedCombatant;
    private int encounterWormIndex = -1;
    private bool encounterWormSpawnAttempted;

    internal bool IsRetreating => State == AttackState.Retreat;
    internal bool IsSlashAttackThreat => State == AttackState.FrostMoonSlashWindup
        || State == AttackState.FrostMoonSlashDash;
    internal bool IsEncounterMixed => encounterPhase == EncounterPhase.MixedOpening
        || encounterPhase == EncounterPhase.MixedFinal;
    internal bool ShouldWormRetreat => encounterPhase == EncounterPhase.Solo
        && retreatedCombatant == EncounterCombatant.Worm && NPC.life > 0;
    internal bool IsWormSoloActive => encounterPhase == EncounterPhase.Solo
        && retreatedCombatant == EncounterCombatant.Goddess && NPC.life > 0;

    private FrostBitingGiantWormHead FindEncounterWorm()
    {
        if ((uint)encounterWormIndex < (uint)Main.maxNPCs)
        {
            NPC cached = Main.npc[encounterWormIndex];
            if (cached != null && cached.active && cached.ModNPC is FrostBitingGiantWormHead cachedHead)
                return cachedHead;
        }

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc == null || !npc.active || npc.ModNPC is not FrostBitingGiantWormHead head)
                continue;
            encounterWormIndex = i;
            return head;
        }

        encounterWormIndex = -1;
        return null;
    }

    private FrostBitingGiantWormHead SpawnEncounterWorm(Player target)
    {
        int type = ModContent.NPCType<FrostBitingGiantWormHead>();
        int index = NPC.NewNPC(
            NPC.GetSource_FromAI(),
            (int)(target.Center.X - 420f),
            (int)(target.Center.Y + 360f),
            type,
            Target: NPC.target);
        if ((uint)index >= (uint)Main.maxNPCs)
            return null;

        NPC wormNpc = Main.npc[index];
        if (!wormNpc.active || wormNpc.ModNPC is not FrostBitingGiantWormHead worm)
            return null;
        wormNpc.target = NPC.target;
        wormNpc.netUpdate = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: index);
        encounterWormIndex = index;
        return worm;
    }

    private void UpdateEncounter(Player target)
    {
        FrostBitingGiantWormHead worm = FindEncounterWorm();
        if (IsAuthority && worm == null && !encounterWormSpawnAttempted)
        {
            encounterWormSpawnAttempted = true;
            worm = SpawnEncounterWorm(target);
            NPC.netUpdate = true;
        }

        if (IsAuthority)
        {
            if (worm != null && encounterPhase == EncounterPhase.None)
            {
                encounterPhase = EncounterPhase.MixedOpening;
                retreatedCombatant = EncounterCombatant.None;
                NPC.netUpdate = true;
            }
            UpdateEncounterPhase(worm);
        }

        bool goddessRetreat = encounterPhase == EncounterPhase.Solo
            && retreatedCombatant == EncounterCombatant.Goddess && NPC.life > 0;
        if (goddessRetreat)
        {
            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            if (IsAuthority && State != AttackState.Retreat)
                SetState(AttackState.Retreat);
        }
        else
        {
            NPC.dontTakeDamage = false;
            if (NPC.damage == 0)
                NPC.damage = GoddessBaseDamage;
            if (IsAuthority && State == AttackState.Retreat)
                SetState(AttackState.Spawn);
            if (State != AttackState.Retreat)
                NPC.alpha = 0;
        }
    }

    private void UpdateEncounterPhase(FrostBitingGiantWormHead worm)
    {
        if (encounterPhase == EncounterPhase.None || worm == null)
            return;

        bool goddessAlive = NPC.life > 0;
        bool wormAlive = worm.NPC.life > 0;
        float goddessRatio = NPC.life / (float)Math.Max(1, NPC.lifeMax);
        float wormRatio = worm.NPC.life / (float)Math.Max(1, worm.NPC.lifeMax);

        if (encounterPhase == EncounterPhase.MixedOpening)
        {
            if (!goddessAlive || !wormAlive)
            {
                encounterPhase = EncounterPhase.MixedFinal;
                retreatedCombatant = EncounterCombatant.None;
                NPC.netUpdate = true;
                return;
            }
            if (goddessRatio > EncounterPhase2TriggerRatio && wormRatio > EncounterPhase2TriggerRatio)
                return;

            // The healthier boss withdraws; the lower-health boss fights solo until 45%.
            retreatedCombatant = goddessRatio >= wormRatio ? EncounterCombatant.Goddess : EncounterCombatant.Worm;
            encounterPhase = EncounterPhase.Solo;
            NPC.netUpdate = true;
        }
        else if (encounterPhase == EncounterPhase.Solo)
        {
            bool activeIsGoddess = retreatedCombatant == EncounterCombatant.Worm;
            bool activeAlive = activeIsGoddess ? goddessAlive : wormAlive;
            float activeRatio = activeIsGoddess ? goddessRatio : wormRatio;
            if (!activeAlive || activeRatio <= EncounterPhase3TriggerRatio)
            {
                encounterPhase = EncounterPhase.MixedFinal;
                retreatedCombatant = EncounterCombatant.None;
                NPC.netUpdate = true;
            }
        }
    }

    private bool ShouldYieldHoverToWorm()
    {
        if (!IsEncounterMixed)
            return false;
        FrostBitingGiantWormHead worm = FindEncounterWorm();
        return worm != null && !worm.IsRetreated && worm.NPC.life > 0 && worm.IsCoopChargeThreat;
    }

    private void RunRetreat(Player target)
    {
        AdvanceTimer();
        float side = HoverSide == 0f ? 1f : HoverSide;
        Vector2 destination = target.Center + new Vector2(side * 780f, -540f);
        MoveWithProfile(destination, Vector2.Zero, SpawnFlight);
        NPC.alpha = (int)MathHelper.Clamp(StateTimer / 24f * 255f, 0f, 255f);
    }
}
