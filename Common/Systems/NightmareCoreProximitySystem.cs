using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems
{
    public class NightmareCoreProximitySystem : ModSystem
    {
        private const int Cooldown = 60;
        private int enterTimer = 0;
        private int leaveTimer = 0;

        // Boss 战结束后：必须等所有（存活）玩家离开房间，才重新生成腐化巢穴核心。
        private bool _bossSeenAlive;
        private bool _awaitingBossExit;
        private bool _coreRespawnedAfterBossExit;

        public override void ClearWorld()
        {
            enterTimer = 0;
            leaveTimer = 0;
            _bossSeenAlive = false;
            _awaitingBossExit = false;
            _coreRespawnedAfterBossExit = false;
        }

        public override void PostUpdateWorld()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;
            if (NightmarePlaceCorruptionGen.BuildingCenter == Point.Zero || NightmarePlaceCorruptionGen.BuildingBounds == Rectangle.Empty)
                return;

            bool anyInside = false;
            bool anyWithinSpawnRadius = false;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (p == null || !p.active || p.dead || p.ghost)
                    continue;
                bool canActivate = NightmarePlaceCorruptionGen.CanActivateAt(p);
                // 腐化梦魇核心（召唤水晶）：玩家只要在建筑半径 250 格内就会生成，不必等进腔室/触发框
                anyWithinSpawnRadius |= NightmarePlaceCorruptionGen.IsWithinCoreSpawnRadius(p.Center);
                anyInside |= NightmarePlaceCorruptionGen.HasNewArena
                    ? NightmarePlaceCorruptionGen.IsPlayerInChamber(p, 8)
                    : canActivate;
            }

            bool hasGate = NightmarePlaceCorruptionGen.HasGate();
            if (!hasGate)
            {
                enterTimer = 0;
                leaveTimer = 0;
                return;
            }

            int coreType = ModContent.NPCType<Content.NPCs.Bosses.NightmaresNucleus.NightmaresNucleusSummon>();
            int bossType = ModContent.NPCType<Content.NPCs.Bosses.NightmaresNucleus.NightmaresNucleus>();

            bool hasCore = NPC.AnyNPCs(coreType);
            bool bossExists = NPC.AnyNPCs(bossType);

            // 检测 Boss 战结束（Boss 从场中消失）：进入“等所有玩家离开房间”状态。
            if (bossExists)
            {
                _bossSeenAlive = true;
                _awaitingBossExit = false;
                _coreRespawnedAfterBossExit = false;
            }
            else if (_bossSeenAlive)
            {
                _bossSeenAlive = false;
                _awaitingBossExit = !hasCore;
                _coreRespawnedAfterBossExit = false;
                enterTimer = 0;
                leaveTimer = 0;
            }

            if (_awaitingBossExit)
            {
                enterTimer = 0;
                leaveTimer = 0;

                if (hasCore)
                {
                    _awaitingBossExit = false;
                    _coreRespawnedAfterBossExit = true;
                    return;
                }

                if (bossExists || anyInside)
                    return;

                // 所有玩家都离开房间了：生成核心，并让它留在房间里等玩家回来。
                if (coreType != -1)
                {
                    Vector2 spawnCenter = NightmarePlaceCorruptionGen.CoreSpawnPosition;
                    int npc = NPC.NewNPC(Entity.GetSource_NaturalSpawn(), (int)spawnCenter.X, (int)spawnCenter.Y, coreType);
                    if (Main.netMode == NetmodeID.Server && npc >= 0 && npc < Main.maxNPCs)
                        NetMessage.SendData(MessageID.SyncNPC, number: npc);
                    _awaitingBossExit = false;
                    _coreRespawnedAfterBossExit = true;
                }
                return;
            }

            // 玩家重新进房间后，核心恢复常规的存在/离开清理逻辑。
            if (_coreRespawnedAfterBossExit && anyInside)
                _coreRespawnedAfterBossExit = false;

            if (anyWithinSpawnRadius && !hasCore && !bossExists)
            {
                enterTimer++;
                leaveTimer = 0;
                if (enterTimer >= Cooldown)
                {
                    enterTimer = 0;
                    if (coreType != -1 && Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        Vector2 spawnCenter = NightmarePlaceCorruptionGen.CoreSpawnPosition;
                        int npc = NPC.NewNPC(Entity.GetSource_NaturalSpawn(), (int)spawnCenter.X, (int)spawnCenter.Y, coreType);
                        if (Main.netMode == NetmodeID.Server && npc >= 0 && npc < Main.maxNPCs)
                            NetMessage.SendData(MessageID.SyncNPC, number: npc);
                    }
                }
            }
            else if (!anyWithinSpawnRadius && hasCore && !_coreRespawnedAfterBossExit)
            {
                leaveTimer++;
                enterTimer = 0;
                if (leaveTimer >= Cooldown)
                {
                    leaveTimer = 0;
                    if (coreType != -1)
                    {
                        for (int i = 0; i < Main.maxNPCs; i++)
                        {
                            NPC n = Main.npc[i];
                            if (n.active && n.type == coreType)
                            {
                                n.active = false;
                                if (Main.netMode == NetmodeID.Server)
                                    NetMessage.SendData(MessageID.SyncNPC, number: i);
                            }
                        }
                    }
                }
            }
            else
            {
                enterTimer = 0;
                leaveTimer = 0;
            }
        }
    }
}
