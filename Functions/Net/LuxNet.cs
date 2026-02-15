#nullable enable
using System.IO;
using Luxcinder.Functions.MissionSystem.Core;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Net;

public enum LuxPacketId : byte
{
    // Server -> Client (side effects)
    Ui_OpenMissionAcceptance = 20,
    Mission_SyncStatus = 30,
    Mission_SyncAll = 31,
    Mission_SyncTeamProgress = 32,

    // Client -> Server
    // 传送门交互相关：客户端只发请求，真正的“放置/生成 NPC”等副作用必须由服务器执行并同步。
    Portal_TryRepair = 40,
    Portal_SummonBoss = 41,

    // Mission (Client -> Server)
    Mission_RequestSyncAll = 50,
    Mission_RequestAccept = 51,
    Mission_RequestComplete = 52,
    Mission_RequestTeamProgress = 53,
}

public static class LuxNet
{
    public static void SendUiOpenMissionAcceptance(Mod mod, int toClient)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Ui_OpenMissionAcceptance);
        p.Send(toClient);
    }

    public static void SendMissionStatus(Mod mod, int toClient, string missionId, MissionStatus status)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Mission_SyncStatus);
        p.Write(missionId ?? string.Empty);
        p.Write((byte)status);
        p.Send(toClient);
    }

    public static void BroadcastMissionStatus(Mod mod, string missionId, MissionStatus status, int ignoreClient = -1)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Mission_SyncStatus);
        p.Write(missionId ?? string.Empty);
        p.Write((byte)status);
        p.Send(-1, ignoreClient);
    }

    public static void SendMissionSyncAll(Mod mod, int toClient, IReadOnlyList<(string Id, MissionStatus Status)> missions)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Mission_SyncAll);
        p.Write((ushort)(missions?.Count ?? 0));
        if (missions != null)
        {
            for (int i = 0; i < missions.Count; i++)
            {
                p.Write(missions[i].Id ?? string.Empty);
                p.Write((byte)missions[i].Status);
            }
        }
        p.Send(toClient);
    }

    public static void RequestMissionSyncAll(Mod mod)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Mission_RequestSyncAll);
        p.Send();
    }

    public static void RequestAcceptMission(Mod mod, string missionId)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Mission_RequestAccept);
        p.Write(missionId ?? string.Empty);
        p.Send();
    }

    public static void RequestCompleteMission(Mod mod, string missionId)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Mission_RequestComplete);
        p.Write(missionId ?? string.Empty);
        p.Send();
    }

    public static void RequestPortalRepair(Mod mod, int tileX, int tileY)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Portal_TryRepair);
        p.Write((short)tileX);
        p.Write((short)tileY);
        p.Send();
    }

    public static void RequestPortalSummonBoss(Mod mod, int tileX, int tileY)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Portal_SummonBoss);
        p.Write((short)tileX);
        p.Write((short)tileY);
        p.Send();
    }

    public static void RequestMissionTeamProgress(Mod mod, string missionId)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Mission_RequestTeamProgress);
        p.Write(missionId ?? string.Empty);
        p.Send();
    }
}
