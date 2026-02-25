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
        _devourerCastActive = _devourerLockTicks > 0;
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
        if (ratio < Phase5HealthRatio)
            nextPhase = (int)NucleusPhase.Cataclysm;
        else if (ratio < Phase4HealthRatio)
            nextPhase = (int)NucleusPhase.Coordination;
        else if (ratio < Phase3HealthRatio)
            nextPhase = (int)NucleusPhase.Adaptive;
        else if (ratio < Phase2HealthRatio)
            nextPhase = (int)NucleusPhase.StaticMulti;
        else
            nextPhase = (int)NucleusPhase.FullHealth;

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
                case NucleusPhase.FullHealth:
                    // 100%~80%: 甯歌闈欐€佹敾鍑伙紙鍣╂ⅵ鐙欏嚮鐢卞熀纭€閫昏緫澶勭悊锛?
                    StopStaticLaserAttack();
                    break;
                case NucleusPhase.StaticMulti:
                    // <80%: 澶氭柟浣嶃€佸瑙嗚闈欐€佹敾鍑伙紙寰呭啓锛?
                    UpdateStaticLaserAttack();
                    TrySpawnDevourers();
                    break;
                case NucleusPhase.Adaptive:
                    // <60%: 鍔ㄦ€佹敾鍑伙紙鍖呭惈涓夋妯垏銆佷袱闈㈠彈鏁岋級
                    StopStaticLaserAttack();
                    UpdateLaserAttack();
                    TrySpawnDevourers();
                    break;
                case NucleusPhase.Coordination:
                    // <40%: 鍗忓悓鍘嬪埗鏀诲嚮锛堝緟鍐欙級
                    StopStaticLaserAttack();
                    StopLaserAttack();
                    break;
                case NucleusPhase.Cataclysm:
                    // <20%: 鍏ㄥ睆/澶ц寖鍥村姩鎬佷激瀹筹紙寰呭啓锛?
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
        if (NPC.AnyNPCs(type))
        {
            _spawnedRottenLair = true;
            return;
        }

        Vector2 groundPos = FindGroundBelow(NPC.Center, 500);
        var npc = NPC.NewNPCDirect(NPC.GetSource_FromAI(), (int)groundPos.X, (int)groundPos.Y, type);
        npc.Center = new Vector2(groundPos.X, groundPos.Y - npc.height * 0.5f);
        npc.netUpdate = true;
        _spawnedRottenLair = true;
    }

    private static Vector2 FindGroundBelow(Vector2 start, int maxTiles)
    {
        return GroundSnapper.TryFindGroundBelow(start, maxTiles, out Vector2 groundPos)
            ? groundPos
            : start + new Vector2(0f, 240f);
    }

    private static bool HasAliveRottenLair()
    {
        return NPC.AnyNPCs(ModContent.NPCType<RottenLair>());
    }
}
