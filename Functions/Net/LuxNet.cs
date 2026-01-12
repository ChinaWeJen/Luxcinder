#nullable enable
using System.IO;
using Luxcinder.Functions.MissionSystem.Core;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Net;

public enum LuxPacketId : byte
{
    // Client -> Server
    NpcTalk_RequestStart = 1,
    NpcTalk_Advance = 2,
    NpcTalk_Select = 3,
    NpcTalk_Cancel = 4,

    // Server -> Client
    NpcTalk_Yield = 10,
    NpcTalk_End = 11,

    // Server -> Client (side effects)
    Ui_OpenMissionAcceptance = 20,
    Mission_SyncStatus = 30,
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
}

