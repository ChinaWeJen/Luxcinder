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

    // Client -> Server
    // 传送门交互相关：客户端只发请求，真正的“放置/生成 NPC”等副作用必须由服务器执行并同步。
    Portal_TryRepair = 40,
    Portal_SummonBoss = 41,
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
}
