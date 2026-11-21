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

        public override void ClearWorld()
        {
            enterTimer = 0;
            leaveTimer = 0;
        }

        public override void PostUpdateWorld()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;
            if (NightmarePlaceCorruptionGen.BuildingCenter == Point.Zero || NightmarePlaceCorruptionGen.BuildingBounds == Rectangle.Empty)
                return;

            bool anyInside = false;
            bool anyCanActivate = false;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (p == null || !p.active || p.dead || p.ghost)
                    continue;
                bool canActivate = NightmarePlaceCorruptionGen.CanActivateAt(p);
                anyCanActivate |= canActivate;
                anyInside |= NightmarePlaceCorruptionGen.HasNewArena
                    ? NightmarePlaceCorruptionGen.IsPlayerInChamber(p, 8)
                    : canActivate;
                if (anyInside && anyCanActivate)
                    break;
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

            if (anyCanActivate && !hasCore && !bossExists)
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
            else if (!anyInside && hasCore)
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