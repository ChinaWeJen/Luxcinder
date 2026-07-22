using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Bosses.DecayedCrysta;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        ClearAllLaserProjectiles();
        ClearSummonedDevourers();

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
}
