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
    Dialogue_StateDelta = 40,
    Dialogue_PlayerStateFull = 41,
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

    public static void SendDialoguePlayerFlag(Mod mod, int toClient, string key, bool value)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Dialogue_StateDelta);
        p.Write((byte)DialogueStateDeltaKind.PlayerFlag);
        p.Write(key ?? string.Empty);
        p.Write(value);
        p.Send(toClient);
    }

    public static void SendDialoguePlayerVar(Mod mod, int toClient, string key, string? valueOrNull)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Dialogue_StateDelta);
        p.Write((byte)DialogueStateDeltaKind.PlayerVar);
        p.Write(key ?? string.Empty);
        bool hasValue = valueOrNull != null;
        p.Write(hasValue);
        if (hasValue)
            p.Write(valueOrNull ?? string.Empty);
        p.Send(toClient);
    }

    public static void SendDialogueWorldFlag(Mod mod, int toClient, string key, bool value)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Dialogue_StateDelta);
        p.Write((byte)DialogueStateDeltaKind.WorldFlag);
        p.Write(key ?? string.Empty);
        p.Write(value);
        p.Send(toClient);
    }

    public static void BroadcastDialogueWorldFlag(Mod mod, string key, bool value) =>
        SendDialogueWorldFlag(mod, toClient: -1, key, value);

    public static void SendDialogueWorldVar(Mod mod, int toClient, string key, string? valueOrNull)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.Dialogue_StateDelta);
        p.Write((byte)DialogueStateDeltaKind.WorldVar);
        p.Write(key ?? string.Empty);
        bool hasValue = valueOrNull != null;
        p.Write(hasValue);
        if (hasValue)
            p.Write(valueOrNull ?? string.Empty);
        p.Send(toClient);
    }

    public static void BroadcastDialogueWorldVar(Mod mod, string key, string? valueOrNull) =>
        SendDialogueWorldVar(mod, toClient: -1, key, valueOrNull);
}

public enum DialogueStateDeltaKind : byte
{
    PlayerFlag = 1,
    PlayerVar = 2,
    WorldFlag = 3,
    WorldVar = 4,
}
