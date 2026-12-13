using System;
using Luxcinder;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Functions.Features.Missions.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.Missions.Announcements;

public static class MissionAnnouncementSystem
{
    private static readonly Color MainStoryColor = new(255, 241, 178);

    public static void AnnounceAccepted(Player triggeringPlayer, Mission mission)
    {
        if (triggeringPlayer == null || mission == null)
            return;

        if (!IsMainStoryMissionId(mission.Id))
            return;

        int days = LuxcinderWorld.GetWorldGameDays();
        const string key = "Mods.Luxcinder.MissionSystem.Announcements.MainStoryProgress";
        if (Main.netMode == NetmodeID.Server)
        {
            NetworkText missionName = mission.Name?.ToNetworkText() ?? NetworkText.FromLiteral(mission.Id ?? string.Empty);
            ChatHelper.BroadcastChatMessage(NetworkText.FromKey(key, triggeringPlayer.name, missionName, days), MainStoryColor);
        }
        else
        {
            string missionName = mission.Name?.Value ?? mission.Id ?? string.Empty;
            Main.NewText(Language.GetTextValue(key, triggeringPlayer.name, missionName, days), MainStoryColor);
        }
    }

    internal static void AnnounceCompleted(string missionId)
    {
        if (!string.Equals(missionId, RaniaMissions.CurrentPlayableEndpoint, StringComparison.Ordinal))
            return;

        const string key = "Mods.Luxcinder.MissionSystem.Announcements.CurrentStoryCompleted";
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromKey(key), MainStoryColor);
        else if (Main.netMode == NetmodeID.SinglePlayer)
            Main.NewText(Language.GetTextValue(key), MainStoryColor);
    }

    public static bool IsMainStoryMissionId(string missionId)
    {
        if (string.IsNullOrWhiteSpace(missionId))
            return false;

        // 现在主线任务都挂在 Rania（冉妮娅）名下；后续如果你引入其他主线 NPC，再加前缀即可。
        return missionId.StartsWith("Rania_", StringComparison.Ordinal) || missionId.StartsWith("Main_", StringComparison.Ordinal);
    }

}
