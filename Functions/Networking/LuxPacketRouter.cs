#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Luxcinder.Content.Items.Debug;
using Luxcinder.Content.Players;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Tiles.Building.DimLightStoneTabletA;
using Luxcinder.Content.World.SnowfieldRefuge;
using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Functions.Features.GloomMessenger.UI;
using Luxcinder.Functions.Features.LockedItems;
using Luxcinder.Content.MainDialogueSystem.Runtime;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Multiplayer;
using Luxcinder.Functions.Features.Missions.Runtime;
using Luxcinder.Functions.Features.Missions.UI;
using Luxcinder.Functions.AuthoritySkill;
using Luxcinder.Functions.UI.Runtime;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Networking;

public static class LuxPacketRouter
{
    private static bool CanUseDebugTools(int whoAmI)
    {
        // 这是纯调试能力：默认只允许“主机/第一位连接的玩家”执行，避免联机被随意重置进度。
        // 如果你以后需要更严格/更灵活的权限（白名单/Config/指令），这里是唯一入口。
        if (Main.netMode != NetmodeID.Server)
            return false;

        if (whoAmI < 0 || whoAmI >= Main.maxPlayers)
            return false;

        var p = Main.player[whoAmI];
        if (p == null || !p.active)
            return false;

        return whoAmI == 0;
    }

    public static void Handle(Mod mod, BinaryReader reader, int whoAmI)
    {
        if (mod == null)
            return;

        LuxPacketId id = (LuxPacketId)reader.ReadByte();
        switch (id)
        {
            case LuxPacketId.Achievement_Progress:
                Content.Achievements.LuxAchievementProgress.Receive(reader);
                return;
            case LuxPacketId.RelicBag_Possession:
                LuxLockedItemPlayer.ReceiveRelicTypes(reader, whoAmI);
                return;
            case LuxPacketId.WholeBuilding:
                ModContent.GetInstance<Content.World.WholeBuildings.WholeBuildingSystem>().Receive(reader, whoAmI);
                return;
            case LuxPacketId.Olympus_CrossingIncident:
                ModContent.GetInstance<Content.World.OlympusRange.OlympusDarkSeaIncidents>().Receive(reader, whoAmI);
                return;
            case LuxPacketId.Olympus_Voyage:
                ModContent.GetInstance<Content.World.OlympusRange.OlympusVoyage>().ReceiveVoyage(reader, whoAmI);
                return;
            case LuxPacketId.Inventory_Consume:
                if (Main.netMode == NetmodeID.MultiplayerClient)
                    LuxNet.ApplyInventoryConsumption(reader);
                return;
            case LuxPacketId.SnowfieldRefuge_Repair:
                if (Main.netMode == NetmodeID.Server && (uint)whoAmI < Main.maxPlayers &&
                    reader.BaseStream.Length - reader.BaseStream.Position >= 4)
                    ModContent.GetInstance<SnowfieldRefugeSystem>().TryRepair(Main.player[whoAmI], reader.ReadInt16(), reader.ReadInt16());
                return;
            case LuxPacketId.Portal_Rebound:
                global::Luxcinder.Content.Tiles.Building.AncientDeepLightPortal.PortalReboundPlayer.Receive(reader);
                return;
            case LuxPacketId.Fang_Capture:
                global::Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang.FangCapturePlayer.Receive(reader);
                return;
            case LuxPacketId.Fang_NestPull:
                global::Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang.FleshSacrificedFang.ReceiveNestPull(reader, whoAmI);
                return;
            case LuxPacketId.Fang_Summon:
                global::Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang.FangSilkCocoon.ReceiveSummon(whoAmI);
                return;
            case LuxPacketId.Nightmare_RequestFallbackSummon:
                global::Luxcinder.Content.Items.BOSS_Booty.NightmareCore.Rottencrystals.ReceiveFallbackSummon(whoAmI);
                return;
            case LuxPacketId.Ruins_RestorationBlocked:
                if (Main.netMode == NetmodeID.MultiplayerClient)
                    global::Luxcinder.Content.Tiles.Building.StoryRuins.RuinsEncounterSystem.ShowRestorationBlocked(Main.LocalPlayer);
                return;
            case LuxPacketId.Ruins_BookView:
                global::Luxcinder.Content.Tiles.Building.StoryRuins.RuinsBookViewPlayer.Receive(reader, whoAmI);
                return;

            case LuxPacketId.Ruins_RequestEncounter:
            {
                int tileX = reader.ReadInt32();
                int tileY = reader.ReadInt32();
                if (Main.netMode == NetmodeID.Server && (uint)whoAmI < Main.maxPlayers)
                    global::Luxcinder.Content.Tiles.Building.StoryRuins.RuinsEncounterSystem.TrySummon(Main.player[whoAmI], tileX, tileY);
                return;
            }

            case LuxPacketId.Ui_OpenMissionAcceptance:
                // Kept for compatibility with older peers. Gloom Messenger replaces the acceptance window.
                return;

            case LuxPacketId.MysticScroll_ReturnCompleted:
                if (Main.netMode != NetmodeID.Server)
                {
                    Main.LocalPlayer
                        .GetModPlayer<LuxMysticScrollPlayer>()
                        .CompleteCinematicReturn();
                }
                return;

            case LuxPacketId.Debug_RaniaDialogueReset:
                if (Main.netMode != NetmodeID.Server)
                {
                    int raniaType = ModContent.NPCType<Content.NPCs.TownNPCs.Rania.Rania>();
                    DialogueProgressSystem.ResetClientStateForNpc(raniaType);
                }
                return;

            case LuxPacketId.Portal_RepairSucceeded:
                if (Main.netMode == NetmodeID.Server)
                    return;
                {
                    short topLeftX = reader.ReadInt16();
                    short topLeftY = reader.ReadInt16();
                    Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalSounds.PlayRepair(
                        new Point(topLeftX, topLeftY));
                }
                return;

            case LuxPacketId.Blueprint_Unlocked:
                if (Main.netMode == NetmodeID.Server)
                    return;
                {
                    string blueprintId = reader.ReadString();
                    if (string.IsNullOrWhiteSpace(blueprintId) || blueprintId.Length > LuxNet.MaxBlueprintIdLength)
                        return;

                    BlueprintWorldSystem.ShowUnlockAnnouncement(blueprintId);
                }
                return;

            case LuxPacketId.Dialogue_Start:
                if (Main.netMode == NetmodeID.Server)
                    return;
                {
                    short npcWho = reader.ReadInt16();
                    string scriptPath = reader.ReadString();
                    bool hasSnapshot = false;
                    DialogueProgressSnapshot? snapshot = null;
                    if (reader.BaseStream.Position < reader.BaseStream.Length)
                    {
                        hasSnapshot = reader.ReadBoolean();
                        if (hasSnapshot)
                            snapshot = ReadDialogueProgressSnapshot(reader);
                    }

                    if (npcWho < 0 || npcWho >= Main.maxNPCs)
                        return;

                    if (string.IsNullOrWhiteSpace(scriptPath) || scriptPath.Length > 256)
                        return;

                    NPC npc = Main.npc[npcWho];
                    if (npc == null || !npc.active)
                        return;

                    DialogueProgressSystem.SetPendingNetRestore(npcWho, scriptPath, snapshot);
                    DialogueAPI.Start(scriptPath, npc);
                }
                return;

            case LuxPacketId.Mission_SyncStatus:
                if (Main.netMode == NetmodeID.Server)
                    return;
                {
                    string missionId = reader.ReadString();
                    var status = (MissionStatus)reader.ReadByte();
                    byte completedByWho = reader.ReadByte();
                    string completedByName = reader.ReadString();
                    ulong completedTick = reader.ReadUInt64();
                    Main.LocalPlayer.GetModPlayer<MissionPlayer>().ApplyNetStatus(
                        missionId,
                        status,
                        completedByWho,
                        completedByName,
                        completedTick);
                }
                return;

            case LuxPacketId.Mission_SyncAll:
                if (Main.netMode == NetmodeID.Server)
                    return;
                {
                    ushort count = reader.ReadUInt16();
                    if (count > LuxNet.MaxMissionSyncAllCount)
                    {
                        LuxNetLog.WarnThrottled(
                            mod,
                            "net.mission.syncall.too_many",
                            $"Mission_SyncAll dropped: count={count} > {LuxNet.MaxMissionSyncAllCount}.");
                        return;
                    }

                    var missionPlayer = Main.LocalPlayer.GetModPlayer<MissionPlayer>();
                    missionPlayer.BeginNetSyncAll();
                    missionPlayer.ClearMissionsForNetSync();
                    for (int i = 0; i < count; i++)
                    {
                        string idStr = reader.ReadString();
                        var st = (MissionStatus)reader.ReadByte();
                        byte completedByWho2 = reader.ReadByte();
                        string completedByName2 = reader.ReadString();
                        ulong completedTick2 = reader.ReadUInt64();
                        missionPlayer.ApplyNetStatus(idStr, st, completedByWho2, completedByName2, completedTick2);
                    }
                    missionPlayer.EndNetSyncAll();
                }
                return;

            case LuxPacketId.Mission_RequestSyncAll:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    var worldSystem = ModContent.GetInstance<MissionWorldSystem>();
                    LuxNet.SendMissionSyncAll(mod, whoAmI, worldSystem.GetAllMissionSyncEntries());
                }
                return;

            case LuxPacketId.Blueprint_RequestBuild:
            case LuxPacketId.Blueprint_RequestTrackedBuild:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    string blueprintId = reader.ReadString();
                    if (string.IsNullOrWhiteSpace(blueprintId) || blueprintId.Length > LuxNet.MaxBlueprintIdLength)
                        return;
                    if (whoAmI < 0 || whoAmI >= Main.maxPlayers)
                        return;

                    Player player = Main.player[whoAmI];
                    if (player == null || !player.active)
                        return;

                    bool tracked = id == LuxPacketId.Blueprint_RequestTrackedBuild;
                    int requestId = tracked ? reader.ReadInt32() : 0;
                    bool built = BlueprintPlacementService.TryBuild(player, blueprintId);
                    if (tracked)
                        LuxNet.SendBlueprintBuildResult(mod, whoAmI, requestId, built);
                }
                return;

            case LuxPacketId.Blueprint_BuildResult:
                if (Main.netMode == NetmodeID.MultiplayerClient)
                    GloomMessengerConstructionPanel.ReceiveBuildResult(reader.ReadInt32(), reader.ReadBoolean());
                return;

            case LuxPacketId.Memory_RedeemResult:
            case LuxPacketId.Memory_RequestRedeem:
                return;

            case LuxPacketId.MemoryTablet_ProjectRequest:
                if (Main.netMode != NetmodeID.Server || (uint)whoAmI >= Main.maxPlayers)
                    return;
                {
                    Point topLeft = new(reader.ReadInt16(), reader.ReadInt16());
                    int itemType = reader.ReadInt32();
                    Player player = Main.player[whoAmI];
                    Main.QueueMainThreadAction(() => MemoryTabletScene.TryProject(player, topLeft, itemType));
                }
                return;

            case LuxPacketId.MemoryTablet_Projection:
                if (Main.netMode == NetmodeID.MultiplayerClient)
                {
                    Point topLeft = new(reader.ReadInt16(), reader.ReadInt16());
                    int slot = reader.ReadByte();
                    TabletClue clue = (TabletClue)reader.ReadByte();
                    Vector2 source = new(reader.ReadSingle(), reader.ReadSingle());
                    Main.QueueMainThreadAction(() => MemoryTabletScene.ApplyProjection(topLeft, slot, clue, source));
                }
                return;

            case LuxPacketId.MemoryTablet_Beam:
                if (Main.netMode == NetmodeID.MultiplayerClient)
                {
                    Point topLeft = new(reader.ReadInt16(), reader.ReadInt16());
                    int raniaIndex = reader.ReadInt16();
                    Main.QueueMainThreadAction(() => MemoryTabletScene.ApplyBeam(topLeft, raniaIndex));
                }
                return;

            case LuxPacketId.MemoryTablet_Removed:
                if (Main.netMode == NetmodeID.MultiplayerClient)
                {
                    Point topLeft = new(reader.ReadInt16(), reader.ReadInt16());
                    Main.QueueMainThreadAction(() => MemoryTabletScene.Remove(topLeft));
                }
                return;

            case LuxPacketId.Memory_SyncPlayer:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    if (whoAmI < 0 || whoAmI >= Main.maxPlayers)
                        return;

                    Player player = Main.player[whoAmI];
                    if (player == null || !player.active)
                        return;

                    int count = reader.ReadByte();
                    if (count > LuxNet.MaxMemoryPlayerSyncCount)
                        return;

                    var reconstructedIds = new List<string>(count);
                    for (int i = 0; i < count; i++)
                    {
                        string exchangeId = reader.ReadString();
                        if (string.IsNullOrWhiteSpace(exchangeId) || exchangeId.Length > LuxNet.MaxMemoryExchangeIdLength)
                            return;

                        reconstructedIds.Add(exchangeId);
                    }

                    player.GetModPlayer<RaniaMemoryPlayer>().ReplaceReconstructed(reconstructedIds);
                }
                return;

            case LuxPacketId.AuthoritySkill_RequestStart:
#if !LUXCINDER_PRODUCTION
                if (Main.netMode == NetmodeID.Server)
                    AuthoritySkillSystem.ServerStart(mod, whoAmI);
#endif
                return;

            case LuxPacketId.AuthorityRitual_Submit:
                if (Main.netMode != NetmodeID.Server) return;
                AuthoritySkillSystem.Submit(whoAmI, reader.ReadInt32(), reader.ReadByte(), reader.ReadByte());
                return;

            case LuxPacketId.AuthorityRitual_Snapshot:
                if (Main.netMode != NetmodeID.MultiplayerClient) return;
                AuthoritySkillSystem.ReceiveSnapshot(reader);
                return;

            case LuxPacketId.AuthorityRitual_Penalty:
                if (Main.netMode != NetmodeID.MultiplayerClient) return;
                AuthoritySkillSystem.ApplyLocalPenalty(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt16());
                return;

            // Legacy UI packets cannot advance or terminate the world-space ritual.
            case LuxPacketId.AuthoritySkill_Click:
            case LuxPacketId.AuthoritySkill_Start:
            case LuxPacketId.AuthoritySkill_Result:
            case LuxPacketId.AuthoritySkill_ClickFeedback:
            case LuxPacketId.AuthoritySkill_ErrorFeedback:
                return;
            case LuxPacketId.Mission_RequestAccept:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    string idStr = reader.ReadString();
                    if (string.IsNullOrWhiteSpace(idStr) || idStr.Length > LuxNet.MaxMissionIdLength ||
                        whoAmI < 0 || whoAmI >= Main.maxPlayers)
                    {
                        return;
                    }

                    var result = ModContent.GetInstance<MissionWorldSystem>().TryAccept(idStr, whoAmI);
                    global::Luxcinder.Functions.Features.Missions.Runtime.MissionOperationFeedback.Report("accept", idStr, whoAmI, result);
                }
                return;

            case LuxPacketId.Mission_RequestComplete:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    string idStr = reader.ReadString();
                    var result = ModContent.GetInstance<MissionWorldSystem>().TryComplete(idStr, whoAmI);
                    global::Luxcinder.Functions.Features.Missions.Runtime.MissionOperationFeedback.Report("complete", idStr, whoAmI, result);
                }
                return;

            case LuxPacketId.Mission_RequestTeamProgress:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    string idStr = reader.ReadString();
                    var snap = ModContent.GetInstance<MissionWorldSystem>().BuildTeamProgressSnapshot(idStr);
                    if (snap == null)
                        return;

                    ModPacket? p = LuxNet.GetPacketSafe(mod);
                    if (p == null)
                        return;
                    p.Write((byte)LuxPacketId.Mission_SyncTeamProgress);
                    WriteTeamProgressSnapshot(p, snap);
                    p.Send(whoAmI);
                }
                return;

            case LuxPacketId.Mission_RequestTeamProgressBatch:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    ushort reqCount = reader.ReadUInt16();
                    if (reqCount == 0)
                        return;

                    if (reqCount > LuxNet.MaxMissionTeamProgressBatchCount)
                    {
                        LuxNetLog.WarnThrottled(
                            mod,
                            "net.mission.teamprogress.reqbatch.too_many",
                            $"Mission_RequestTeamProgressBatch rejected: reqCount={reqCount} > {LuxNet.MaxMissionTeamProgressBatchCount} (from client {whoAmI}).");
                        return;
                    }

                    var worldSystem = ModContent.GetInstance<MissionWorldSystem>();
                    List<MissionTeamProgressSnapshot> snaps = new List<MissionTeamProgressSnapshot>(reqCount);
                    for (int i = 0; i < reqCount; i++)
                    {
                        string idStr = reader.ReadString();
                        var snap = worldSystem.BuildTeamProgressSnapshot(idStr);
                        if (snap != null)
                            snaps.Add(snap);
                    }

                    if (snaps.Count == 0)
                        return;

                    ModPacket? p = LuxNet.GetPacketSafe(mod);
                    if (p == null)
                        return;
                    p.Write((byte)LuxPacketId.Mission_SyncTeamProgressBatch);
                    p.Write((ushort)snaps.Count);
                    for (int i = 0; i < snaps.Count; i++)
                        WriteTeamProgressSnapshot(p, snaps[i]);
                    p.Send(whoAmI);
                }
                return;

            case LuxPacketId.Mission_SyncTeamProgress:
                if (Main.netMode == NetmodeID.Server)
                    return;
                {
                    var snap = ReadTeamProgressSnapshot(reader);
                    if (snap == null)
                    {
                        LuxNetLog.WarnThrottled(mod, "net.mission.teamprogress.invalid", "Mission_SyncTeamProgress dropped: invalid payload.");
                        return;
                    }

                    ModContent.GetInstance<MissionTeamProgressCache>().SetSnapshot(snap);
                }
                return;

            case LuxPacketId.Mission_SyncTeamProgressBatch:
                if (Main.netMode == NetmodeID.Server)
                    return;
                {
                    ushort snapCount = reader.ReadUInt16();
                    if (snapCount > LuxNet.MaxMissionTeamProgressSnapshotsInBatch)
                    {
                        LuxNetLog.WarnThrottled(
                            mod,
                            "net.mission.teamprogress.batch.too_many",
                            $"Mission_SyncTeamProgressBatch dropped: snapCount={snapCount} > {LuxNet.MaxMissionTeamProgressSnapshotsInBatch}.");
                        return;
                    }
                    for (int i = 0; i < snapCount; i++)
                    {
                        var snap = ReadTeamProgressSnapshot(reader);
                        if (snap == null)
                        {
                            LuxNetLog.WarnThrottled(mod, "net.mission.teamprogress.batch.invalid", "Mission_SyncTeamProgressBatch dropped: invalid snapshot payload.");
                            return;
                        }

                        ModContent.GetInstance<MissionTeamProgressCache>().SetSnapshot(snap);
                    }
                }
                return;

            case LuxPacketId.Debug_MissionResetAll:
                if (Main.netMode != NetmodeID.Server)
                    return;
                if (!CanUseDebugTools(whoAmI))
                    return;
                {
                    ModContent.GetInstance<MissionWorldSystem>().DebugResetAllMissions();
                }
                return;

            case LuxPacketId.Debug_ResetRaniaFlags:
                if (Main.netMode != NetmodeID.Server)
                    return;
                if (!CanUseDebugTools(whoAmI))
                    return;
                {
                    TaskDebugActions.ResetRaniaWorldFlags();

                    // 推送世界数据，避免客户端 UI 仍显示旧 Flag（调试用途，性能无所谓）
                    NetMessage.SendData(MessageID.WorldData);
                }
                return;

            case LuxPacketId.Debug_MissionSetStatus:
                if (Main.netMode != NetmodeID.Server)
                    return;
                if (!CanUseDebugTools(whoAmI))
                    return;
                {
                    string missionId = reader.ReadString();
                    var status = (MissionStatus)reader.ReadByte();
                    ModContent.GetInstance<MissionWorldSystem>().DebugSetMissionStatus(missionId, status, requestClient: whoAmI);
                }
                return;

            case LuxPacketId.Debug_MissionSetJustAccepted:
                if (Main.netMode != NetmodeID.Server)
                    return;
                if (!CanUseDebugTools(whoAmI))
                    return;
                {
                    string missionId = reader.ReadString();
                    var worldSystem = ModContent.GetInstance<MissionWorldSystem>();
                    worldSystem.DebugSetMissionStatus(missionId, MissionStatus.NotAccepted, requestClient: whoAmI);
                    worldSystem.TryAccept(missionId, whoAmI, bypassAccessRule: true);
                }
                return;

            case LuxPacketId.Debug_ResetRaniaDialogue:
                if (Main.netMode != NetmodeID.Server)
                    return;
                if (!CanUseDebugTools(whoAmI))
                    return;
                {
                    int raniaType = ModContent.NPCType<Content.NPCs.TownNPCs.Rania.Rania>();
                    ModContent.GetInstance<DialogueProgressWorldSystem>().ClearAllForNpc(raniaType);
                    LuxNet.BroadcastDebugRaniaDialogueReset(mod);
                }
                return;

            case LuxPacketId.Debug_SetStoryIndicator:
                if (Main.netMode != NetmodeID.Server)
                    return;
                if (!CanUseDebugTools(whoAmI))
                    return;
                {
                    bool enabled = reader.ReadBoolean();
                    ModContent.GetInstance<MissionWorldSystem>().DebugSetStoryIndicator(enabled);
                }
                return;

            case LuxPacketId.RottenSpore_Toggle:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    short npcWho = reader.ReadInt16();
                    if (npcWho < 0 || npcWho >= Main.maxNPCs)
                        return;

                    Player player = Main.player[whoAmI];
                    if (player == null || !player.active)
                        return;

                    NPC npc = Main.npc[npcWho];
                    if (npc == null || !npc.active)
                        return;

                    if (npc.ModNPC is global::Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities.RottenSpore spore)
                        spore.TryInteract(player);
                }
                return;

            case LuxPacketId.Rania_RequestDialogue:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    short npcWho = reader.ReadInt16();
                    if (npcWho < 0 || npcWho >= Main.maxNPCs)
                        return;

                    Player player = Main.player[whoAmI];
                    if (player == null || !player.active)
                        return;

                    NPC npc = Main.npc[npcWho];
                    if (npc == null || !npc.active)
                        return;

                    int raniaType = ModContent.NPCType<Content.NPCs.TownNPCs.Rania.Rania>();
                    if (npc.type != raniaType || !npc.ModNPC.CanChat())
                        return;

                    if (Vector2.Distance(player.Center, npc.Center) > 500f)
                        return;

                    string scriptPath = Content.DialogueSystem.RaniaDialogue.RaniaDialogueService.PrepareDialogue(player);
                    string scriptKey = DialogueProgressSnapshot.NormalizeScriptKey(scriptPath);
                    var worldProgress = ModContent.GetInstance<DialogueProgressWorldSystem>();
                    worldProgress.TryGet(player.name, npc.type, scriptKey, out var progressSnapshot);
                    LuxNet.SendDialogueStart(mod, whoAmI, npcWho, scriptPath, progressSnapshot);
                }
                return;

            case LuxPacketId.Dialogue_ProgressUpdate:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    short npcWho = reader.ReadInt16();
                    var snap = ReadDialogueProgressSnapshot(reader);
                    if (snap == null)
                        return;

                    if (npcWho < 0 || npcWho >= Main.maxNPCs)
                        return;

                    Player player = Main.player[whoAmI];
                    if (player == null || !player.active)
                        return;

                    NPC npc = Main.npc[npcWho];
                    if (npc == null || !npc.active)
                        return;

                    int raniaType = ModContent.NPCType<Content.NPCs.TownNPCs.Rania.Rania>();
                    if (npc.type != raniaType)
                        return;

                    if (Vector2.Distance(player.Center, npc.Center) > 500f)
                        return;

                    if (snap.NpcType != npc.type)
                        return;

                    string safeKey = DialogueProgressSnapshot.NormalizeScriptKey(snap.ScriptKey).Replace('\\', '/');
                    if (safeKey.Length > LuxNet.MaxDialogueScriptKeyLength)
                        return;
                    if (!Content.DialogueSystem.RaniaDialogue.RaniaDialogueService.IsRaniaDialogueScript(safeKey))
                        return;

                    snap.ScriptKey = safeKey;
                    ModContent.GetInstance<DialogueProgressWorldSystem>().Set(player.name, snap);
                }
                return;

            case LuxPacketId.Dialogue_ProgressClear:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    short npcWho = reader.ReadInt16();
                    string scriptKey = reader.ReadString();
                    if (npcWho < 0 || npcWho >= Main.maxNPCs)
                        return;

                    scriptKey = DialogueProgressSnapshot.NormalizeScriptKey(scriptKey).Replace('\\', '/');
                    if (string.IsNullOrWhiteSpace(scriptKey) || scriptKey.Length > LuxNet.MaxDialogueScriptKeyLength)
                        return;

                    Player player = Main.player[whoAmI];
                    if (player == null || !player.active)
                        return;

                    NPC npc = Main.npc[npcWho];
                    if (npc == null || !npc.active)
                        return;

                    int raniaType = ModContent.NPCType<Content.NPCs.TownNPCs.Rania.Rania>();
                    if (npc.type != raniaType)
                        return;

                    if (Vector2.Distance(player.Center, npc.Center) > 500f)
                        return;

                    if (!Content.DialogueSystem.RaniaDialogue.RaniaDialogueService.IsRaniaDialogueScript(scriptKey))
                        return;

                    ModContent.GetInstance<DialogueProgressWorldSystem>().Clear(player.name, npc.type, scriptKey);
                    Content.DialogueSystem.RaniaDialogue.RaniaDialogueService.OnDialogueCompleted(scriptKey);
                }
                return;

            case LuxPacketId.Portal_TryRepair:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    short tileX = reader.ReadInt16();
                    short tileY = reader.ReadInt16();
                    var player = Main.player[whoAmI];

                    if (player != null && player.active)
                    {
                        if (Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalActions.TryRepairFromAnyTile(
                                player, tileX, tileY, out var topLeft))
                        {
                            NetMessage.SendTileSquare(
                                -1,
                                topLeft.X,
                                topLeft.Y,
                                Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalShared.Width,
                                Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalShared.Height);
                            NetMessage.SendData(MessageID.WorldData);
                            LuxNet.BroadcastPortalRepairSucceeded(mod, topLeft.X, topLeft.Y);

                            // 修复包只负责修复；Boss 召唤走 Portal_SummonBoss。
                        }
                    }
                }
                return;

            case LuxPacketId.Portal_SummonBoss:
                if (Main.netMode != NetmodeID.Server || (uint)whoAmI >= Main.maxPlayers)
                    return;
                {
                    short summonTileX = reader.ReadInt16();
                    short summonTileY = reader.ReadInt16();
                    var summonPlayer = Main.player[whoAmI];

                    if (summonPlayer == null || !summonPlayer.active)
                        return;

                    if (AncientDeepLightPortalAwakeningSequence.TryGetSummoningPortal(summonTileX, summonTileY, out var summonTopLeft))
                        AncientDeepLightPortalAwakeningSequence.TryBegin(summonPlayer, summonTopLeft);
                }
                return;

            case LuxPacketId.Portal_SummonRaniaDebug:
                if (Main.netMode != NetmodeID.Server)
                    return;
                if (!CanUseDebugTools(whoAmI))
                    return;
                {
                    short tileX = reader.ReadInt16();
                    short tileY = reader.ReadInt16();
                    var player = Main.player[whoAmI];

                    if (player == null || !player.active)
                        return;

                    Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortal.TrySummonRaniaDebugFromAnyTile(player, tileX, tileY);
                }
                return;

            case LuxPacketId.Portal_Activate:
                if (Main.netMode != NetmodeID.Server)
                    return;
                {
                    short tileX = reader.ReadInt16();
                    short tileY = reader.ReadInt16();
                    var player = Main.player[whoAmI];

                    if (player == null || !player.active)
                        return;

                    int repairedType = Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalShared.RepairedTileType;
                    if (!Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalShared.TryGetTopLeft(tileX, tileY, repairedType, out var topLeft))
                        return;

                    if (Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalShared.DistanceToBounds(topLeft, player.Center)
                        > Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalShared.InteractionRangePixels)
                        return;

                    Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalActivationActions.TryActivate(player, topLeft);
                }
                return;

            default:
                LuxNetLog.WarnThrottled(mod, "net.unknown_packet_id", $"Unknown packet id: {(byte)id}");
                return;
        }
    }

    private static void WriteTeamProgressSnapshot(ModPacket p, MissionTeamProgressSnapshot snap)
    {
        p.Write(snap.MissionId ?? string.Empty);
        p.Write((ulong)snap.ServerTick);

        var conditions = snap.Conditions ?? new List<MissionTeamConditionInfo>();
        byte condCount = (byte)conditions.Count;
        p.Write(condCount);
        for (int i = 0; i < condCount; i++)
        {
            var cond = conditions[i];
            p.Write((byte)cond.Kind);
            if (cond.Kind == MissionTeamConditionKind.ItemCount)
            {
                p.Write(cond.ItemType);
                p.Write(cond.Required);
                p.Write(cond.TeamTotal);
            }
        }

        var players = snap.Players ?? new List<MissionTeamPlayerInfo>();
        byte playerCount = (byte)players.Count;
        p.Write(playerCount);
        for (int i = 0; i < playerCount; i++)
        {
            var pi = players[i];
            p.Write(pi.WhoAmI);
            p.Write(pi.Name ?? string.Empty);
            for (int c = 0; c < condCount; c++)
            {
                p.Write(pi.Satisfied != null && c < pi.Satisfied.Length && pi.Satisfied[c]);
                if (conditions[c].Kind == MissionTeamConditionKind.ItemCount)
                {
                    int val = (pi.ItemCounts != null && c < pi.ItemCounts.Length) ? pi.ItemCounts[c] : 0;
                    p.Write(val);
                }
            }
        }
    }

    private static MissionTeamProgressSnapshot? ReadTeamProgressSnapshot(BinaryReader reader)
    {
        string missionId = reader.ReadString();
        if (string.IsNullOrWhiteSpace(missionId) || missionId.Length > 128)
            return null;

        ulong tick = reader.ReadUInt64();

        byte condCount = reader.ReadByte();
        if (condCount > LuxNet.MaxMissionTeamProgressConditionCount)
            return null;

        var conditions = new List<MissionTeamConditionInfo>(condCount);
        for (int i = 0; i < condCount; i++)
        {
            var kind = (MissionTeamConditionKind)reader.ReadByte();
            if (kind == MissionTeamConditionKind.ItemCount)
            {
                int itemType = reader.ReadInt32();
                int required = reader.ReadInt32();
                int teamTotal = reader.ReadInt32();
                conditions.Add(new MissionTeamConditionInfo
                {
                    Kind = kind,
                    ItemType = itemType,
                    Required = required,
                    TeamTotal = teamTotal,
                });
            }
            else
            {
                conditions.Add(new MissionTeamConditionInfo { Kind = kind });
            }
        }

        byte playerCount = reader.ReadByte();
        if (playerCount > LuxNet.MaxMissionTeamProgressPlayerCount)
            return null;

        var players = new List<MissionTeamPlayerInfo>(playerCount);
        for (int i = 0; i < playerCount; i++)
        {
            byte who = reader.ReadByte();
            string name = reader.ReadString();
            if (name.Length > 64)
                return null;

            bool[] satisfied = new bool[condCount];
            int[] itemCounts = new int[condCount];
            for (int c = 0; c < condCount; c++)
            {
                satisfied[c] = reader.ReadBoolean();
                if (conditions[c].Kind == MissionTeamConditionKind.ItemCount)
                    itemCounts[c] = reader.ReadInt32();
            }

            players.Add(new MissionTeamPlayerInfo
            {
                WhoAmI = who,
                Name = name,
                Satisfied = satisfied,
                ItemCounts = itemCounts,
            });
        }

        return new MissionTeamProgressSnapshot
        {
            MissionId = missionId,
            ServerTick = tick,
            Conditions = conditions,
            Players = players,
        };
    }

    private static DialogueProgressSnapshot? ReadDialogueProgressSnapshot(BinaryReader reader)
    {
        if (reader == null)
            return null;

        try
        {
            string scriptKey = reader.ReadString();
            if (string.IsNullOrWhiteSpace(scriptKey) || scriptKey.Length > LuxNet.MaxDialogueScriptKeyLength)
                return null;

            int npcType = reader.ReadInt32();
            if (npcType <= 0)
                return null;

            int paragraphIndex = reader.ReadInt32();
            if (paragraphIndex < 0)
                paragraphIndex = 0;

            string paragraphName = reader.ReadString();
            if (paragraphName.Length > LuxNet.MaxDialogueParagraphNameLength)
                return null;

            byte retCount = reader.ReadByte();
            if (retCount > LuxNet.MaxDialogueReturnStackCount)
                return null;

            var ret = new List<string>(retCount);
            for (int i = 0; i < retCount; i++)
            {
                string s = reader.ReadString();
                if (s.Length > LuxNet.MaxDialogueStackEntryLength)
                    return null;
                if (!string.IsNullOrWhiteSpace(s))
                    ret.Add(s);
            }

            byte exhaustedCount = reader.ReadByte();
            if (exhaustedCount > LuxNet.MaxDialogueExhaustedOptionsCount)
                return null;

            var exh = new List<string>(exhaustedCount);
            for (int i = 0; i < exhaustedCount; i++)
            {
                string s = reader.ReadString();
                if (s.Length > LuxNet.MaxDialogueStackEntryLength)
                    return null;
                if (!string.IsNullOrWhiteSpace(s))
                    exh.Add(s);
            }

            return new DialogueProgressSnapshot
            {
                ScriptKey = DialogueProgressSnapshot.NormalizeScriptKey(scriptKey),
                NpcType = npcType,
                ParagraphIndex = paragraphIndex,
                ParagraphName = paragraphName ?? string.Empty,
                ReturnStack = ret,
                ExhaustedOptions = exh,
            };
        }
        catch
        {
            return null;
        }
    }
}
