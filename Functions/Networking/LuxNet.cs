#nullable enable
using System.Collections.Generic;
using System.IO;
using Luxcinder.Functions.Features.LockedItems;
using Luxcinder.Content.MainDialogueSystem.Runtime;
using Luxcinder.Content.Tiles.Building.DimLightStoneTabletA;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Luxcinder.Functions.Features.Missions.Core;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Networking;

public enum LuxPacketId : byte
{
    // Server -> Client (side effects)
    Ui_OpenMissionAcceptance = 20,
    Dialogue_Start = 21,
    Mission_SyncStatus = 30,
    Mission_SyncAll = 31,
    Mission_SyncTeamProgress = 32,
    Mission_SyncTeamProgressBatch = 33,
    MysticScroll_ReturnCompleted = 34,
    Debug_RaniaDialogueReset = 35,
    Portal_RepairSucceeded = 36,
    Blueprint_Unlocked = 37,
    Memory_RedeemResult = 38,
    Ruins_RestorationBlocked = 39,

    // Client -> Server
    // 传送门交互相关：客户端只发请求，真正的“放置/生成 NPC”等副作用必须由服务器执行并同步。
    Portal_TryRepair = 40,
    Portal_SummonBoss = 41,
    Portal_SummonRaniaDebug = 42,
    Portal_Activate = 43,
    Blueprint_RequestBuild = 44,
    Memory_RequestRedeem = 45,
    Memory_SyncPlayer = 46,
    Ruins_RequestEncounter = 47,
    Blueprint_RequestTrackedBuild = 48,
    Blueprint_BuildResult = 49,

    // Mission (Client -> Server)
    Mission_RequestSyncAll = 50,
    Mission_RequestAccept = 51,
    Mission_RequestComplete = 52,
    Mission_RequestTeamProgress = 53,
    Mission_RequestTeamProgressBatch = 54,

    // Rania (Client -> Server)
    Rania_RequestDialogue = 60,

    // Dialogue progress (Client -> Server)
    Dialogue_ProgressUpdate = 61,
    Dialogue_ProgressClear = 62,

    // Debug (Client -> Server)
    Debug_MissionResetAll = 70,
    Debug_ResetRaniaFlags = 71,
    Debug_MissionSetStatus = 72,
    Debug_MissionSetJustAccepted = 73,
    Debug_ResetRaniaDialogue = 74,
    Debug_SetStoryIndicator = 75,

    // Rotten spore interaction (Client -> Server)
    RottenSpore_Toggle = 80,

    // Authority Skill (shared Simon puzzle)
    AuthoritySkill_RequestStart = 90,
    AuthoritySkill_Click = 91,
    AuthoritySkill_Start = 92,
    AuthoritySkill_Result = 93,
    AuthoritySkill_ClickFeedback = 94,
    AuthoritySkill_ErrorFeedback = 95,
    AuthorityRitual_Snapshot = 96,
    AuthorityRitual_Submit = 97,
    AuthorityRitual_Penalty = 98,
    Fang_Capture = 99,
    Portal_Rebound = 100,
    Fang_NestPull = 101,
    SnowfieldRefuge_Repair = 102,
    MemoryTablet_ProjectRequest = 103,
    MemoryTablet_Projection = 104,
    MemoryTablet_Beam = 105,
    MemoryTablet_Removed = 106,
    Inventory_Consume = 107,
    Fang_Summon = 108,
    Nightmare_RequestFallbackSummon = 109,
    Ruins_BookView = 110,
    Olympus_Voyage = 111,
    Olympus_CrossingIncident = 112,
    WholeBuilding = 113,
    RelicBag_Possession = 114,
    Achievement_Progress = 115,
}

public static class LuxNet
{
    public const ushort MaxMissionTeamProgressBatchCount = 64;
    public const ushort MaxMissionTeamProgressSnapshotsInBatch = 64;
    public const ushort MaxMissionSyncAllCount = 2048;
    public const byte MaxMissionTeamProgressConditionCount = 64;
    public const byte MaxMissionTeamProgressPlayerCount = 255;

    public const ushort MaxDialogueScriptKeyLength = 256;
    public const ushort MaxDialogueParagraphNameLength = 128;
    public const ushort MaxDialogueStackEntryLength = 128;
    public const byte MaxDialogueReturnStackCount = 16;
    public const byte MaxDialogueExhaustedOptionsCount = 128;
    public const int MaxBlueprintIdLength = 128;
    public const int MaxMemoryExchangeIdLength = 128;
    public const byte MaxMemoryPlayerSyncCount = 128;
    public const int MaxMissionIdLength = 128;

    internal static int ConsumeInventoryItems(Player player, int itemType, int amount)
    {
        if (player == null || itemType <= 0 || amount <= 0 || Main.netMode == NetmodeID.MultiplayerClient)
            return 0;

        int remaining = amount;
        for (int slot = 0; slot < player.inventory.Length && remaining > 0; slot++)
        {
            if (player.inventory[slot].type == itemType)
                remaining -= ConsumeInventorySlot(player, slot, remaining);
        }
        return amount - remaining;
    }

    internal static int ConsumeInventorySlot(Player player, int slot, int amount)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || (uint)slot >= (uint)player.inventory.Length || amount <= 0)
            return 0;

        Item item = player.inventory[slot];
        if (item == null || item.IsAir)
            return 0;

        int consumed = System.Math.Min(item.stack, amount);
        int itemType = item.type;
        int prefix = item.prefix;
        string instanceId = InventoryInstanceId(item);
        RemoveFromStack(item, consumed);

        if (Main.netMode == NetmodeID.Server)
        {
            // Client-owned characters ignore ordinary equipment updates for their own slots.
            NetMessage.SendData(MessageID.SyncEquipment, -1, Main.ServerSideCharacter ? -1 : player.whoAmI,
                null, player.whoAmI, slot);
            if (!Main.ServerSideCharacter && GetPacketSafe(ModContent.GetInstance<Luxcinder>()) is ModPacket packet)
            {
                packet.Write((byte)LuxPacketId.Inventory_Consume);
                packet.Write((byte)slot);
                packet.Write(itemType);
                packet.Write(prefix);
                packet.Write(consumed);
                packet.Write(instanceId);
                packet.Send(player.whoAmI);
            }
        }
        return consumed;
    }

    internal static void ApplyInventoryConsumption(BinaryReader reader)
    {
        int originalSlot = reader.ReadByte();
        int itemType = reader.ReadInt32();
        int prefix = reader.ReadInt32();
        int remaining = reader.ReadInt32();
        string instanceId = reader.ReadString();
        Player player = Main.LocalPlayer;
        if (!player.active || originalSlot >= player.inventory.Length || itemType <= 0 || remaining <= 0)
            return;

        ConsumeMatchingSlot(originalSlot);
        // The player may move or split the stack while the server validates the action.
        for (int slot = 0; slot < player.inventory.Length && remaining > 0; slot++)
        {
            if (slot != originalSlot)
                ConsumeMatchingSlot(slot);
        }
        Recipe.FindRecipes(canDelayCheck: true);

        void ConsumeMatchingSlot(int slot)
        {
            Item item = player.inventory[slot];
            if (item.IsAir || item.type != itemType || item.prefix != prefix ||
                (instanceId.Length > 0 && InventoryInstanceId(item) != instanceId))
                return;

            int consumed = System.Math.Min(item.stack, remaining);
            RemoveFromStack(item, consumed);
            remaining -= consumed;
            if (Main.clientPlayer?.inventory != null && slot < Main.clientPlayer.inventory.Length)
                Main.clientPlayer.inventory[slot] = item.Clone();
        }
    }

    private static string InventoryInstanceId(Item item)
    {
        if (item.ModItem is RuinsQuestBook book && book.Issue != System.Guid.Empty)
            return book.Issue.ToString("N");
        return LuxLockedItem.TryGetInstanceId(item, out string id) ? id : string.Empty;
    }

    private static void RemoveFromStack(Item item, int amount)
    {
        item.stack -= amount;
        if (item.stack <= 0)
            item.TurnToAir();
    }

    public static void SendUiOpenMissionAcceptance(Mod mod, int toClient)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Ui_OpenMissionAcceptance);
        p.Send(toClient);
    }

    public static void SendMissionStatus(
        Mod mod,
        int toClient,
        string missionId,
        MissionStatus status,
        byte completedByWho = 255,
        string completedByName = "",
        ulong completedTick = 0)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Mission_SyncStatus);
        p.Write(missionId ?? string.Empty);
        p.Write((byte)status);
        p.Write(completedByWho);
        p.Write(completedByName ?? string.Empty);
        p.Write(completedTick);
        p.Send(toClient);
    }

    public static void SendMysticScrollReturnCompleted(Mod mod, int toClient)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;

        p.Write((byte)LuxPacketId.MysticScroll_ReturnCompleted);
        p.Send(toClient);
    }

    public static void BroadcastDebugRaniaDialogueReset(Mod mod)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;

        p.Write((byte)LuxPacketId.Debug_RaniaDialogueReset);
        p.Send();
    }

    public static void BroadcastBlueprintUnlocked(Mod mod, string blueprintId)
    {
        if (Main.netMode != NetmodeID.Server || mod == null || string.IsNullOrWhiteSpace(blueprintId))
            return;
        if (blueprintId.Length > MaxBlueprintIdLength)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;

        p.Write((byte)LuxPacketId.Blueprint_Unlocked);
        p.Write(blueprintId);
        p.Send();
    }

    public static void RequestBlueprintBuild(Mod mod, string blueprintId)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null || string.IsNullOrWhiteSpace(blueprintId))
            return;
        if (blueprintId.Length > MaxBlueprintIdLength)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;

        p.Write((byte)LuxPacketId.Blueprint_RequestBuild);
        p.Write(blueprintId);
        p.Send();
    }

    internal static bool RequestTrackedBlueprintBuild(Mod mod, string blueprintId, int requestId)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || string.IsNullOrWhiteSpace(blueprintId) ||
            blueprintId.Length > MaxBlueprintIdLength || GetPacketSafe(mod) is not ModPacket packet)
            return false;

        packet.Write((byte)LuxPacketId.Blueprint_RequestTrackedBuild);
        packet.Write(blueprintId);
        packet.Write(requestId);
        packet.Send();
        return true;
    }

    internal static void SendBlueprintBuildResult(Mod mod, int client, int requestId, bool success)
    {
        if (Main.netMode != NetmodeID.Server || GetPacketSafe(mod) is not ModPacket packet)
            return;

        packet.Write((byte)LuxPacketId.Blueprint_BuildResult);
        packet.Write(requestId);
        packet.Write(success);
        packet.Send(client);
    }

    internal static void RequestTabletProjection(Mod mod, Point topLeft, int itemType)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient ||
            BeginTabletPacket(mod, LuxPacketId.MemoryTablet_ProjectRequest, topLeft) is not ModPacket packet)
            return;

        packet.Write(itemType);
        packet.Send();
    }

    internal static void SendTabletProjection(Mod mod, Point topLeft, int slot, TabletClue clue, Vector2 source)
    {
        if (Main.netMode != NetmodeID.Server ||
            BeginTabletPacket(mod, LuxPacketId.MemoryTablet_Projection, topLeft) is not ModPacket packet)
            return;
        packet.Write((byte)slot);
        packet.Write((byte)clue);
        packet.Write(source.X);
        packet.Write(source.Y);
        packet.Send();
    }

    internal static void SendTabletBeam(Mod mod, Point topLeft, int raniaIndex)
    {
        if (Main.netMode != NetmodeID.Server ||
            BeginTabletPacket(mod, LuxPacketId.MemoryTablet_Beam, topLeft) is not ModPacket packet)
            return;
        packet.Write((short)raniaIndex);
        packet.Send();
    }

    internal static void SendTabletRemoved(Mod mod, Point topLeft)
    {
        if (Main.netMode == NetmodeID.Server)
            BeginTabletPacket(mod, LuxPacketId.MemoryTablet_Removed, topLeft)?.Send();
    }

    private static ModPacket? BeginTabletPacket(Mod mod, LuxPacketId kind, Point topLeft)
    {
        ModPacket? packet = GetPacketSafe(mod);
        if (packet == null)
            return null;
        packet.Write((byte)kind);
        packet.Write((short)topLeft.X);
        packet.Write((short)topLeft.Y);
        return packet;
    }

    internal static void SyncMemoryPlayerToServer(Mod mod, IReadOnlyCollection<string> reconstructedIds)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        var validIds = new List<string>(Math.Min(reconstructedIds?.Count ?? 0, MaxMemoryPlayerSyncCount));
        if (reconstructedIds != null)
        {
            foreach (string id in reconstructedIds)
            {
                if (validIds.Count >= MaxMemoryPlayerSyncCount)
                    break;
                if (string.IsNullOrWhiteSpace(id) || id.Length > MaxMemoryExchangeIdLength)
                    continue;

                validIds.Add(id);
            }
        }

        ModPacket? packet = GetPacketSafe(mod);
        if (packet == null)
            return;

        packet.Write((byte)LuxPacketId.Memory_SyncPlayer);
        packet.Write((byte)validIds.Count);
        foreach (string id in validIds)
            packet.Write(id);
        packet.Send();
    }

    public static void SendDialogueStart(Mod mod, int toClient, int npcWhoAmI, string scriptPath)
        => SendDialogueStart(mod, toClient, npcWhoAmI, scriptPath, null);

    internal static void SendDialogueStart(Mod mod, int toClient, int npcWhoAmI, string scriptPath, DialogueProgressSnapshot? snapshot)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Dialogue_Start);
        p.Write((short)npcWhoAmI);
        p.Write(scriptPath ?? string.Empty);
        p.Write(snapshot != null);
        if (snapshot != null)
            WriteDialogueProgressSnapshot(p, snapshot);
        p.Send(toClient);
    }

    internal static void SendDialogueProgressUpdate(Mod mod, int npcWhoAmI, DialogueProgressSnapshot snapshot)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null || snapshot == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Dialogue_ProgressUpdate);
        p.Write((short)npcWhoAmI);
        WriteDialogueProgressSnapshot(p, snapshot);
        p.Send();
    }

    public static void SendDialogueProgressClear(Mod mod, int npcWhoAmI, string scriptKey)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        scriptKey = DialogueProgressSnapshot.NormalizeScriptKey(scriptKey);
        if (string.IsNullOrWhiteSpace(scriptKey))
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Dialogue_ProgressClear);
        p.Write((short)npcWhoAmI);
        p.Write(scriptKey);
        p.Send();
    }

    public static void BroadcastMissionStatus(
        Mod mod,
        string missionId,
        MissionStatus status,
        int ignoreClient = -1,
        byte completedByWho = 255,
        string completedByName = "",
        ulong completedTick = 0)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Mission_SyncStatus);
        p.Write(missionId ?? string.Empty);
        p.Write((byte)status);
        p.Write(completedByWho);
        p.Write(completedByName ?? string.Empty);
        p.Write(completedTick);
        p.Send(-1, ignoreClient);
    }

    public static void SendMissionSyncAll(
        Mod mod,
        int toClient,
        IReadOnlyList<(string Id, MissionStatus Status, byte CompletedByWho, string CompletedByName, ulong CompletedTick)> missions)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Mission_SyncAll);
        p.Write((ushort)(missions?.Count ?? 0));
        if (missions != null)
        {
            for (int i = 0; i < missions.Count; i++)
            {
                p.Write(missions[i].Id ?? string.Empty);
                p.Write((byte)missions[i].Status);
                p.Write(missions[i].CompletedByWho);
                p.Write(missions[i].CompletedByName ?? string.Empty);
                p.Write(missions[i].CompletedTick);
            }
        }
        p.Send(toClient);
    }

    public static void RequestMissionSyncAll(Mod mod)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Mission_RequestSyncAll);
        p.Send();
    }

    public static void RequestAcceptMission(Mod mod, string missionId)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Mission_RequestAccept);
        p.Write(missionId ?? string.Empty);
        p.Send();
    }

    public static void RequestCompleteMission(Mod mod, string missionId)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Mission_RequestComplete);
        p.Write(missionId ?? string.Empty);
        p.Send();
    }

    public static void RequestPortalRepair(Mod mod, int tileX, int tileY)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Portal_TryRepair);
        p.Write((short)tileX);
        p.Write((short)tileY);
        p.Send();
    }

    public static void BroadcastPortalRepairSucceeded(Mod mod, int topLeftX, int topLeftY)
    {
        if (Main.netMode != NetmodeID.Server || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Portal_RepairSucceeded);
        p.Write((short)topLeftX);
        p.Write((short)topLeftY);
        p.Send();
    }

    public static void RequestPortalSummonBoss(Mod mod, int tileX, int tileY)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Portal_SummonBoss);
        p.Write((short)tileX);
        p.Write((short)tileY);
        p.Send();
    }

    public static void RequestPortalSummonRaniaDebug(Mod mod, int tileX, int tileY)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Portal_SummonRaniaDebug);
        p.Write((short)tileX);
        p.Write((short)tileY);
        p.Send();
    }

    public static void RequestPortalActivate(Mod mod, int tileX, int tileY)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Portal_Activate);
        p.Write((short)tileX);
        p.Write((short)tileY);
        p.Send();
    }

    public static void RequestMissionTeamProgress(Mod mod, string missionId)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Mission_RequestTeamProgress);
        p.Write(missionId ?? string.Empty);
        p.Send();
    }

    public static void RequestMissionTeamProgressBatch(Mod mod, IReadOnlyList<string> missionIds)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        if (missionIds == null || missionIds.Count == 0)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Mission_RequestTeamProgressBatch);
        ushort count = (ushort)System.Math.Min(missionIds.Count, MaxMissionTeamProgressBatchCount);
        p.Write(count);
        for (int i = 0; i < count; i++)
            p.Write(missionIds[i] ?? string.Empty);
        p.Send();
    }

    public static void RequestDebugMissionResetAll(Mod mod)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Debug_MissionResetAll);
        p.Send();
    }

    public static void RequestDebugResetRaniaFlags(Mod mod)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Debug_ResetRaniaFlags);
        p.Send();
    }

    public static void RequestDebugMissionSetStatus(Mod mod, string missionId, MissionStatus status)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        if (string.IsNullOrWhiteSpace(missionId))
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Debug_MissionSetStatus);
        p.Write(missionId);
        p.Write((byte)status);
        p.Send();
    }

    public static void RequestDebugMissionSetJustAccepted(Mod mod, string missionId)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        if (string.IsNullOrWhiteSpace(missionId))
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Debug_MissionSetJustAccepted);
        p.Write(missionId);
        p.Send();
    }

    public static void RequestDebugResetRaniaDialogue(Mod mod)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;

        p.Write((byte)LuxPacketId.Debug_ResetRaniaDialogue);
        p.Send();
    }

    public static void RequestDebugSetStoryIndicator(Mod mod, bool enabled)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;

        p.Write((byte)LuxPacketId.Debug_SetStoryIndicator);
        p.Write(enabled);
        p.Send();
    }

    public static void RequestRottenSporeToggle(Mod mod, int npcWhoAmI)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        if (npcWhoAmI < 0 || npcWhoAmI >= Main.maxNPCs)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.RottenSpore_Toggle);
        p.Write((short)npcWhoAmI);
        p.Send();
    }

    public static void RequestRaniaDialogue(Mod mod, int npcWhoAmI)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || mod == null)
            return;

        ModPacket? p = GetPacketSafe(mod);
        if (p == null)
            return;
        p.Write((byte)LuxPacketId.Rania_RequestDialogue);
        p.Write((short)npcWhoAmI);
        p.Send();
    }

    private static void WriteDialogueProgressSnapshot(ModPacket p, DialogueProgressSnapshot snap)
    {
        string scriptKey = DialogueProgressSnapshot.NormalizeScriptKey(snap.ScriptKey);
        p.Write(scriptKey ?? string.Empty);
        p.Write(snap.NpcType);
        p.Write(snap.ParagraphIndex);
        p.Write(snap.ParagraphName ?? string.Empty);

        byte retCount = (byte)System.Math.Min(snap.ReturnStack?.Count ?? 0, MaxDialogueReturnStackCount);
        p.Write(retCount);
        for (int i = 0; i < retCount; i++)
            p.Write(snap.ReturnStack![i] ?? string.Empty);

        byte exhaustedCount = (byte)System.Math.Min(snap.ExhaustedOptions?.Count ?? 0, MaxDialogueExhaustedOptionsCount);
        p.Write(exhaustedCount);
        for (int i = 0; i < exhaustedCount; i++)
            p.Write(snap.ExhaustedOptions![i] ?? string.Empty);
    }

    public static ModPacket? GetPacketSafe(Mod mod)
    {
        if (mod == null)
            return null;
        if (Main.netMode == NetmodeID.SinglePlayer)
            return null;
        return mod.GetPacket();
    }
}



