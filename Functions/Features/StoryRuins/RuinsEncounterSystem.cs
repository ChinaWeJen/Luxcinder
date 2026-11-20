using Luxcinder.Functions.Networking;
using Luxcinder.Content.MainDialogueSystem.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using BossNPC = Luxcinder.Content.NPCs.Bosses.AquariusMirus.AquariusMirus;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

internal static class RuinsEncounterSystem
{
    internal static void ShowRestorationBlocked(Player player)
    {
        if (player is not { active: true, dead: false }) return;
        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket packet = ModContent.GetInstance<global::Luxcinder.Luxcinder>().GetPacket();
            packet.Write((byte)LuxPacketId.Ruins_RestorationBlocked);
            packet.Send(player.whoAmI);
            return;
        }

        PlayerOptionSpeechPopupSystem.Show(player,
            Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Construction.RestorationObscured"));
    }

    internal static bool RequestSummon(Player player, int tileX, int tileY)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return TrySummon(player, tileX, tileY);
        ModPacket packet = ModContent.GetInstance<global::Luxcinder.Luxcinder>().GetPacket();
        packet.Write((byte)LuxPacketId.Ruins_RequestEncounter);
        packet.Write(tileX); packet.Write(tileY); packet.Send();
        return true;
    }

    internal static bool TrySummon(Player player, int tileX, int tileY)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || player is not { active: true, dead: false } ||
            !WorldGen.InWorld(tileX, tileY, 1)) return false;
        Tile tile = Main.tile[tileX, tileY];
        if (!tile.HasTile || !RuinsBuildingShared.TryGetSiteId(tile.TileType, out RuinsSiteId id)) return false;
        if (id != RuinsSiteId.SpeechlessSeaRuins) return false;
        RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
        if (!RuinsBuildingShared.TryGetTopLeft(tileX, tileY, info, out Point topLeft)) return false;
        if (RuinsEncounterStateSystem.IsCompleted(id, topLeft)) return false;
        Rectangle bounds = RuinsBuildingShared.GetWorldBounds(topLeft, info);
        Vector2 nearest = Vector2.Clamp(player.Center, new Vector2(bounds.Left, bounds.Top), new Vector2(bounds.Right, bounds.Bottom));
        if (Vector2.DistanceSquared(player.Center, nearest) > RuinsBuildingShared.InteractionRangePixels * RuinsBuildingShared.InteractionRangePixels)
            return false;
        if (!RuinsRestorationWorldSystem.TryGetSite(id, out RuinsSiteState site))
        {
            // Recover legacy worlds and register the clicked structure without starting restoration.
            RuinsRestorationWorldSystem.RegisterGeneratedSite(id, topLeft);
            RuinsRestorationWorldSystem.TryGetSite(id, out site);
        }
        if (site.TopLeft != topLeft || site.Phase != RuinsRestorationPhase.Locked ||
            !ModContent.TryFind<ModNPC>("Luxcinder/AquariusMirus", out var bossType) || NPC.AnyNPCs(bossType.Type)) return false;
        Vector2 origin = new(bounds.Center.X, bounds.Bottom - 16);
        int index = NPC.NewNPC(new EntitySource_TileInteraction(player, tileX, tileY),
            (int)origin.X, (int)origin.Y, bossType.Type, Target: player.whoAmI);
        if ((uint)index >= Main.maxNPCs || Main.npc[index].ModNPC is not BossNPC boss) return false;
        boss.BeginIntro(origin, bounds.Width, bounds.Height);
        RuinsEncounterStateSystem.Begin(id, topLeft, index);
        Main.npc[index].netUpdate = true;
        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, index);
            NetMessage.SendData(MessageID.WorldData);
        }
        return true;
    }
}
