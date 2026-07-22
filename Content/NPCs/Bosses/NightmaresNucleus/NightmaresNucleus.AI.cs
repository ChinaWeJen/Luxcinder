using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common;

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

        TrySpawnRottenLair();
        UpdateCombatPhase();
        UpdatePhaseAttacks();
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

        UpdateReviveEyeAnimation();
        UpdateBlinkEyeAnimation();
        UpdatePupilFullAnimation();
        UpdatePupilSnipeAnimation();
        UpdateEyeTracking();
        TryShootRangedAttack();
    }

    private void UpdateCombatPhase()
    {
        float ratio = NPC.lifeMax > 0 ? NPC.life / (float)NPC.lifeMax : 1f;
        int nextPhase;
        if (ratio <= Phase5HealthRatio)
            nextPhase = (int)NucleusPhase.HealthBelow20;
        else if (ratio <= Phase4HealthRatio)
            nextPhase = (int)NucleusPhase.Health40To20;
        else if (ratio <= Phase3HealthRatio)
            nextPhase = (int)NucleusPhase.Health60To40;
        else if (ratio <= Phase2HealthRatio)
            nextPhase = (int)NucleusPhase.Health80To60;
        else
            nextPhase = (int)NucleusPhase.Health100To80;

        if (nextPhase > _combatPhase)
        {
            _combatPhase = nextPhase;
            NPC.netUpdate = true;
        }
    }

    private void UpdatePhaseAttacks()
    {
        switch ((NucleusPhase)_combatPhase)
        {
            case NucleusPhase.Health100To80:
                // 100%~80%：仅保留腐巢共生，远程攻击尚未启用。
                StopStaticLaserAttack();
                break;
            case NucleusPhase.Health80To60:
                // 80%~60%：四相狱光、噬魂孵化与梦魇吐息。
                UpdateStaticLaserAttack();
                TrySpawnDevourers();
                break;
            case NucleusPhase.Health60To40:
                // 60%~40%：三重断界、双界合围、噬魂孵化与梦魇吐息。
                StopStaticLaserAttack();
                UpdateLaserAttack();
                TrySpawnDevourers();
                break;
            case NucleusPhase.Health40To20:
                // 40%~20%：预留阶段；当前仅使用腐星散华。
                StopStaticLaserAttack();
                StopLaserAttack();
                break;
            case NucleusPhase.HealthBelow20:
                // 20%~0%：预留阶段；当前仅使用腐星散华。
                StopStaticLaserAttack();
                StopLaserAttack();
                break;
        }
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
