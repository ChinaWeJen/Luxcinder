using System;
using Luxcinder;
using Luxcinder.Functions.MissionSystem.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;

namespace Luxcinder.Functions.MissionSystem.Announcements;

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
        string missionName = mission.Name?.Value ?? mission.Id ?? "Unknown";
        string msg = $"{triggeringPlayer.name}推进了主线任务：{missionName} 游戏天数：{days}";

        Broadcast(msg, MainStoryColor);
    }

    public static bool IsMainStoryMissionId(string missionId)
    {
        if (string.IsNullOrWhiteSpace(missionId))
            return false;

        // 现在主线任务都挂在 Siay（希娅）名下；后续如果你引入其他主线 NPC，再加前缀即可。
        return missionId.StartsWith("Siay_", StringComparison.Ordinal) || missionId.StartsWith("Main_", StringComparison.Ordinal);
    }

    private static void Broadcast(string msg, Color color)
    {
        if (string.IsNullOrWhiteSpace(msg))
            return;

        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(msg), color);
        else
            Main.NewText(msg, color);
    }
}
