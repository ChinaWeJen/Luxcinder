using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common;
using Luxcinder.Common.Systems;
using Luxcinder.Content.Effects;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    public override void AI()
    {
        if (!_isAnchored)
        {
            AnchorPosition = NPC.Center;
            _isAnchored = true;
            NPC.netUpdate = true;
        }

        UpdateBossMusic();

        if (_deathSequenceStarted)
        {
            UpdateDeathSequence();
            return;
        }

        // 演出停帧：冻结 Boss AI（玩家照常行动/输出）
        if (BossPresentationSystem.IsFrozen(NPC))
        {
            NPC.velocity = Vector2.Zero;
            return;
        }

        if (EnforceArenaBounds())
            return;

        TrySpawnRottenLair();
        UpdateCombatDialogue();
        AchievementEncounter?.Update();
        UpdateCombatPhase();
        UpdateDelayedDamage();
        UpdateFlowerVines();
        UpdateAttackDirector();
        UpdatePhantomCompanions();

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

        UpdateBossLighting();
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
            : ratio <= SecondPhaseHealthRatio
                ? (int)NucleusPhase.SecondPhase
                : (int)NucleusPhase.FirstPhase;

        if (nextPhase == _combatPhase)
            return;

        if (_directorAttack != DirectorAttack.Rest
            && (NucleusPhase)_combatPhase != NucleusPhase.LairSeparation)
            return;

        _combatPhase = nextPhase;
        OnDirectorPhaseChanged();
        NPC.netUpdate = true;
    }

    /// <summary>
    /// 战斗音乐门控：朽巢（RottenLair）还活着时播场地环境曲（nightmare），
    /// 巢穴被打破后才切到 Boss 战曲 FoulAbyssEcho。
    /// 注意：Boss 的 Music = -1 仍会触发原版 Boss 曲，所以巢穴阶段必须显式给一个曲目。
    /// </summary>
    private void UpdateBossMusic()
    {
        if (Main.dedServ || BossMusicSlot < 0)
            return;

        int preFightMusic = NightmareBuildingMusicSystem.MusicSlot;
        if (preFightMusic < 0)
            preFightMusic = MusicID.Underground;

        Music = HasAliveRottenLair() ? preFightMusic : BossMusicSlot;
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
