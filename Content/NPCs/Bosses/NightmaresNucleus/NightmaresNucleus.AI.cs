using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    public override void AI()
    {
        if (!_isAnchored)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                // ai[0..1] belong to the server; an early spawn packet may not contain the anchor yet.
                if (AnchorPosition == Vector2.Zero)
                {
                    NPC.velocity = Vector2.Zero;
                    return;
                }
            }
            else
            {
                AnchorPosition = NPC.Center;
                NPC.netUpdate = true;
            }
            _isAnchored = true;
        }

        if (_deathSequenceStarted)
        {
            UpdateDeathSequence();
            return;
        }

        if (EnforceArenaBounds())
            return;

        TrySpawnRottenLair();
        UpdateCombatDialogue();
        UpdateCombatPhase();
        UpdateAttackDirector();
        UpdateDazedGraspCompanions();

        if (_devourerLockTicks > 0)
            _devourerLockTicks--;
        if (Main.netMode == NetmodeID.MultiplayerClient && !IsLaserActive && _laserOutroTicks > 0)
            _laserOutroTicks--;

        if (IsLaserVisualActive)
            _laserAnimCounter++;
        else
            _laserAnimCounter = 0;

        NPC.Center = AnchorPosition;
        NPC.velocity = Vector2.Zero;
        NPC.rotation = 0f;
        NPC.direction = 1;
        NPC.spriteDirection = 1;

        UpdateAwakeningSequence();
        UpdatePupilFullAnimation();
        UpdatePupilSnipeAnimation();
        UpdateEyeTracking();
        UpdateFinalTransitionVisual();
        UpdateBossAudio();
    }

    private void UpdateCombatPhase()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        float ratio = NPC.lifeMax > 0 ? NPC.life / (float)NPC.lifeMax : 1f;
        int nextPhase = HasAliveRottenLair()
            ? (int)NucleusPhase.LairSeparation
                : NPC.life <= FinalTransitionLife
                ? (int)NucleusPhase.BeforeAwakening
                : ratio <= ProliferationPhaseHealthRatio
                    ? (int)NucleusPhase.CorruptedMemoryProliferation
                    : ratio <= BoundaryPhaseHealthRatio
                        ? (int)NucleusPhase.BoundaryDisorder
                        : (int)NucleusPhase.NightmareAwakening;

        if (nextPhase == _combatPhase)
            return;

        if (_directorAttack != DirectorAttack.Rest
            && (NucleusPhase)_combatPhase != NucleusPhase.LairSeparation)
            return;

        _combatPhase = nextPhase;
        OnDirectorPhaseChanged();
        NPC.netUpdate = true;
    }

    private void TrySpawnRottenLair()
    {
        if (_spawnedRottenLair || Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int type = ModContent.NPCType<RottenLair>();
        Vector2 groundPos = FindGroundBelow(NPC.Center, 500);
        var npc = NPC.NewNPCDirect(NPC.GetSource_FromAI(), (int)groundPos.X, (int)groundPos.Y, type);
        npc.Center = new Vector2(groundPos.X, groundPos.Y - npc.height * 0.5f);
        npc.ai[1] = NPC.whoAmI;
        npc.netUpdate = true;
        _spawnedRottenLair = true;
    }

    internal void MarkRottenLairSpawned()
    {
        _spawnedRottenLair = true;
    }

    private static Vector2 FindGroundBelow(Vector2 start, int maxTiles)
    {
        return GroundSnapper.TryFindGroundBelow(start, maxTiles, out Vector2 groundPos)
            ? groundPos
            : start + new Vector2(0f, 240f);
    }

    private bool HasAliveRottenLair()
    {
        int lairType = ModContent.NPCType<RottenLair>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (candidate.active && candidate.type == lairType && (int)candidate.ai[1] == NPC.whoAmI)
                return true;
        }

        return false;
    }
}
