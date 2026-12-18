using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Achievements;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    internal NightmareAchievementEncounter AchievementEncounter { get; private set; }

    internal void BeginAchievementEncounter(Vector2 center)
    {
        if (AchievementEncounter != null)
            return;
        AchievementEncounter = new NightmareAchievementEncounter(center);
        AchievementEncounter.Start();
    }

    public override void OnKill()
    {
        StopBossAudio();

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (AchievementEncounter != null)
            AchievementEncounter.AwardVictory(NPC);
        else
            foreach (Player player in Main.ActivePlayers)
                if (NPC.playerInteraction[player.whoAmI] && LuxAchievementProgress.InRange(player, NPC.Center, NightmareAchievementEncounter.ArenaRadius))
                    LuxAchievementProgress.Grant(player, AchievementEvent.EvilBossVictory, 0);

        ClearAllLaserProjectiles();
        ClearOwnedAttackProjectiles();
        ClearSummonedDevourers();
        ClearDazedGrasps();
        ClearPhantoms();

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
    }
}
