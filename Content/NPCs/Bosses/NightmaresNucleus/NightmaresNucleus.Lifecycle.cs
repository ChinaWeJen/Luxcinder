using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    public override void OnKill()
    {
        StopBossAudio();

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        ClearAllLaserProjectiles();
        ClearOwnedAttackProjectiles();
        ClearSummonedDevourers();
        ClearDazedGrasps();
        ClearNightmareGrasps();

        int crystalType = ModContent.NPCType<DecayedCrystal>();
        if (!NPC.AnyNPCs(crystalType))
        {
            Vector2 spawnPos = NPC.Center + new Vector2(0f, DecayedCrystalSpawnOffsetY);
            var crystal = NPC.NewNPCDirect(NPC.GetSource_FromAI(), (int)spawnPos.X, (int)spawnPos.Y, crystalType);
            crystal.Center = spawnPos;
            crystal.netUpdate = true;
        }

        LuxcinderWorld.downedNightmaresNucleus = true;

        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    private void ClearDazedGrasps()
    {
        int type = ModContent.NPCType<NucleusDazedGrasp>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != type || (int)candidate.ai[1] != NPC.whoAmI)
                continue;

            candidate.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
        }

        int portalType = ModContent.ProjectileType<DazedGraspPortal>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile candidate = Main.projectile[i];
            if (!candidate.active || candidate.type != portalType || (int)candidate.ai[1] != NPC.whoAmI)
                continue;

            candidate.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, i);
        }
    }

    private void ClearNightmareGrasps()
    {
        int type = ModContent.NPCType<NightmaresNucleusGrasp>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != type || (int)candidate.ai[0] != NPC.whoAmI)
                continue;

            for (int segmentIndex = 0; segmentIndex < Main.maxNPCs; segmentIndex++)
            {
                NPC segment = Main.npc[segmentIndex];
                if (segment.active && segment.ModNPC is NightmaresNucleusGraspBody && (int)segment.ai[0] == i)
                    NightmaresNucleusGrasp.RetireIfAuthoritative(segment);
            }
            NightmaresNucleusGrasp.RetireIfAuthoritative(candidate);
        }
    }
}
