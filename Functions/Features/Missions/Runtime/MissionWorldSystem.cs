using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Multiplayer;
using Luxcinder.Functions.Networking;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Microsoft.Xna.Framework;

namespace Luxcinder.Functions.Features.Missions.Runtime;

/// <summary>
/// 世界共享任务系统（联机权威端：服务器）。
///
/// 设计原则：
/// - 任务状态存进世界存档：同一世界所有玩家共享同一套任务与剧情推进。
/// - 客户端不直接改任务：客户端只发请求，服务器校验后广播同步。
/// - “可提交”状态由服务器评估：避免客户端因本地库存/不同步数据导致剧情分叉。
/// </summary>
public sealed class MissionWorldSystem : ModSystem
{
    // 世界存档 Key：保存“已接取/可提交/已完成”的任务列表与条件进度
    private const string SaveKey_SharedMissions = "shared_missions";
    private const string SaveKey_RewardClaims = "shared_mission_reward_claims";
    internal const string StoryHeaderKey = "story_progress_started";

    // 任务权威数据（只在服务器/单机有效；多人客户端会通过 Packet 镜像到 MissionPlayer）
    private readonly Dictionary<string, Mission> _missions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _rewardClaims = new(StringComparer.Ordinal);

    // 服务器评估频率：越小越实时，但越耗；任务量很小，30 tick 足够了
    private const int CanCompleteRecalcIntervalTicks = 10;
    private int _recalcTimer;

    public bool HasStartedStory { get; private set; }

    /// <summary>
    /// 共享任务奖励分发模式：
    /// - true：完成时奖励发给当前世界所有在线玩家（更符合“共享任务”）
    /// - false：只奖励触发完成的玩家（更像“共享进度”）
    /// </summary>
    // 可调策略：默认“共享任务=全员奖励”。如果你想改成“只奖励触发者”，把它改为 false 即可。
    public static bool RewardAllOnlinePlayers = true;

    /// <summary>
    /// 共享任务的“交付判定/消耗”语义。
    /// - true：允许多人分散持有材料，只要在线玩家背包总和满足，就进入可交付，并在完成时跨玩家扣除。
    /// - false：保持旧语义：必须由单个玩家满足全部条件，且只从触发完成的玩家扣除。
    /// </summary>
    public static bool DistributedTurnInAcrossOnlinePlayers = true;

    /// <summary>
    /// 完成交付时是否广播“扣除了谁的哪些物品”，避免多人误会。
    /// </summary>
    public static bool BroadcastTurnInConsumptionDetails = true;

    public override void OnWorldLoad()
    {
        _missions.Clear();
        _rewardClaims.Clear();
        _recalcTimer = 0;
        HasStartedStory = false;
    }

    public override void OnWorldUnload()
    {
        _missions.Clear();
        _rewardClaims.Clear();
        _recalcTimer = 0;
        HasStartedStory = false;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        // 只保存已接取过的任务（未接取的任务无需落盘）
        tag[SaveKey_SharedMissions] = SerializeMissions();

        if (_rewardClaims.Count > 0)
        {
            var claimTags = new List<TagCompound>(_rewardClaims.Count);
            foreach ((string missionId, HashSet<string> players) in _rewardClaims)
            {
                if (string.IsNullOrWhiteSpace(missionId) || players.Count == 0)
                    continue;

                claimTags.Add(new TagCompound
                {
                    ["mission"] = missionId,
                    ["players"] = players.OrderBy(static name => name, StringComparer.OrdinalIgnoreCase).ToList(),
                });
            }

            if (claimTags.Count > 0)
                tag[SaveKey_RewardClaims] = claimTags;
        }

        if (IsWorldStoryStarted())
            tag[StoryHeaderKey] = true;
    }

    public override void SaveWorldHeader(TagCompound tag)
    {
        if (IsWorldStoryStarted())
            tag[StoryHeaderKey] = true;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        _missions.Clear();
        _rewardClaims.Clear();
        HasStartedStory = tag.GetBool(StoryHeaderKey);

        if (tag.ContainsKey(SaveKey_SharedMissions))
            DeserializeMissions(tag.GetList<TagCompound>(SaveKey_SharedMissions)?.ToList());

        if (tag.ContainsKey(SaveKey_RewardClaims))
        {
            foreach (TagCompound claimTag in tag.GetList<TagCompound>(SaveKey_RewardClaims))
            {
                string missionId = claimTag.GetString("mission");
                if (string.IsNullOrWhiteSpace(missionId))
                    continue;

                var players = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string playerName in claimTag.GetList<string>("players"))
                {
                    string normalizedName = NormalizeRewardPlayerKey(playerName);
                    if (!string.IsNullOrEmpty(normalizedName))
                        players.Add(normalizedName);
                }

                if (players.Count > 0)
                    _rewardClaims[missionId] = players;
            }
        }

        MigrateLegacyRewardClaims();

        // 兼容已经接取过任务、但尚未保存剧情 Header 的旧世界。
        HasStartedStory |= _missions.Count > 0;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(IsWorldStoryStarted());
    }

    public override void NetReceive(BinaryReader reader)
    {
        HasStartedStory = reader.ReadBoolean();
    }

    public override void PostUpdateWorld()
    {
        // 只有单机与服务器需要权威评估；客户端只展示镜像数据
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        _recalcTimer++;
        if (_recalcTimer < CanCompleteRecalcIntervalTicks)
            return;

        _recalcTimer = 0;
        foreach (var mission in _missions.Values)
        {
            if (mission.Status is not (MissionStatus.InProgress or MissionStatus.CanComplete)) continue;
            foreach (var condition in mission.Conditions)
                if (condition is IMissionWorldObjective objective) objective.UpdateWorld();
        }
        RecalculateAndSyncCanComplete();
        GrantPendingRewardsToOnlinePlayers();
    }

    public IReadOnlyList<(string Id, MissionStatus Status, byte CompletedByWho, string CompletedByName, ulong CompletedTick)> GetAllMissionSyncEntries()
    {
        var list = new List<(string, MissionStatus, byte, string, ulong)>(_missions.Count);
        foreach (var kv in _missions)
        {
            var m = kv.Value;
            var status = m?.Status ?? MissionStatus.NotAccepted;

            string name = m?.LastCompletedByName ?? string.Empty;
            ulong tick = m?.LastCompletedAtServerTick ?? 0UL;

            byte who = m?.LastCompletedByWhoAmI ?? (byte)255;
            if (who >= Main.maxPlayers && !string.IsNullOrWhiteSpace(name))
            {
                for (int i = 0; i < Main.maxPlayers; i++)
                {
                    var p = Main.player[i];
                    if (p?.active == true && string.Equals(p.name, name, StringComparison.Ordinal))
                    {
                        who = (byte)i;
                        break;
                    }
                }
            }

            list.Add((kv.Key, status, who, name, tick));
        }
        return list;
    }

    public MissionTeamProgressSnapshot BuildTeamProgressSnapshot(string missionId)
    {
        if (string.IsNullOrWhiteSpace(missionId))
            return null;

        if (!_missions.TryGetValue(missionId, out var mission) || mission == null)
            return null;

        var snapshot = new MissionTeamProgressSnapshot
        {
            MissionId = missionId,
            ServerTick = Main.GameUpdateCount,
        };

        // 先确定条件类型，并计算队伍总量（仅 ItemCollect）
        int conditionCount = mission.Conditions?.Count ?? 0;
        snapshot.Conditions = new List<MissionTeamConditionInfo>(conditionCount);

        int[] teamTotals = new int[conditionCount];
        for (int pIndex = 0; pIndex < Main.maxPlayers; pIndex++)
        {
            var p = Main.player[pIndex];
            if (p == null || !p.active)
                continue;

            for (int c = 0; c < conditionCount; c++)
            {
                if (mission.Conditions[c] is ItemCollectCondition itemCond)
                {
                    teamTotals[c] += CountItemInInventory(p, itemCond.ItemType);
                }
            }
        }

        for (int c = 0; c < conditionCount; c++)
        {
            var cond = mission.Conditions[c];
            if (cond is ItemCollectCondition itemCond)
            {
                snapshot.Conditions.Add(new MissionTeamConditionInfo
                {
                    Kind = MissionTeamConditionKind.ItemCount,
                    ItemType = itemCond.ItemType,
                    Required = itemCond.Amount,
                    TeamTotal = teamTotals[c],
                });
            }
            else
            {
                snapshot.Conditions.Add(new MissionTeamConditionInfo
                {
                    Kind = MissionTeamConditionKind.Bool,
                });
            }
        }

        // 每个玩家的进度
        snapshot.Players = new List<MissionTeamPlayerInfo>();
        for (int pIndex = 0; pIndex < Main.maxPlayers; pIndex++)
        {
            var p = Main.player[pIndex];
            if (p == null || !p.active)
                continue;

            bool[] satisfied = new bool[conditionCount];
            int[] itemCounts = new int[conditionCount];

            for (int c = 0; c < conditionCount; c++)
            {
                var cond = mission.Conditions[c];
                if (cond == null)
                    continue;

                satisfied[c] = cond.IsAccomplished(p);
                if (cond is ItemCollectCondition itemCond)
                {
                    itemCounts[c] = CountItemInInventory(p, itemCond.ItemType);
                }
            }

            snapshot.Players.Add(new MissionTeamPlayerInfo
            {
                WhoAmI = (byte)pIndex,
                Name = p.name,
                Satisfied = satisfied,
                ItemCounts = itemCounts,
            });
        }

        return snapshot;
    }

    public void ImportMission(Mission mission)
    {
        if (mission == null || string.IsNullOrWhiteSpace(mission.Id))
            return;

        if (_missions.ContainsKey(mission.Id))
            return;

        Mission imported = MissionRegistry.CreateMission(mission.Id) ?? mission;
        if (!ReferenceEquals(imported, mission))
        {
            imported.Status = mission.Status == MissionStatus.CanComplete
                ? MissionStatus.InProgress
                : mission.Status;
            imported.LastCompletedByName = mission.LastCompletedByName ?? string.Empty;
            imported.LastCompletedAtServerTick = mission.LastCompletedAtServerTick;
            imported.LastCompletedByWhoAmI = mission.LastCompletedByWhoAmI;
            CopyCompatibleConditionState(mission.Conditions, imported.Conditions);
        }

        _missions[mission.Id] = imported;
        SetStoryProgressStarted(true);
    }

    public bool IsAccepted(string id) => !string.IsNullOrWhiteSpace(id) && _missions.ContainsKey(id);

    public bool IsCompleted(string id)
        => !string.IsNullOrWhiteSpace(id) && _missions.TryGetValue(id, out var m) && m.Status == MissionStatus.Completed;

    public bool IsCanComplete(string id)
        => !string.IsNullOrWhiteSpace(id) && _missions.TryGetValue(id, out var m) && m.Status == MissionStatus.CanComplete;

    public Mission Get(string id) => _missions.TryGetValue(id, out var m) ? m : null;

    /// <summary>
    /// 调试：清空当前世界的共享任务数据。
    /// - 仅供开发/调试使用
    /// - 不发奖励、不扣材料
    /// </summary>
    public void DebugResetAllMissions()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        _missions.Clear();
        _rewardClaims.Clear();
        HasStartedStory = false;

        if (Main.netMode == NetmodeID.SinglePlayer)
            Main.LocalPlayer?.GetModPlayer<MissionPlayer>()?.SyncFromWorldSystem();
        else if (Main.netMode == NetmodeID.Server)
        {
            DebugSendSyncAllToAllClients();
            NetMessage.SendData(MessageID.WorldData);
        }
    }

    public void DebugSetStoryIndicator(bool enabled)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        SetStoryProgressStarted(enabled);
    }

    /// <summary>
    /// 调试：强制设置某个任务的状态（不走正常交付逻辑）。
    /// 注意：当状态为 <see cref="MissionStatus.CanComplete"/> 时，服务器会周期性评估并可能把它改回 InProgress。
    /// </summary>
    public void DebugSetMissionStatus(string missionId, MissionStatus status, int requestClient = -1)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (string.IsNullOrWhiteSpace(missionId))
            return;

        if (status == MissionStatus.NotAccepted)
        {
            _missions.Remove(missionId);
            _rewardClaims.Remove(missionId);
            if (Main.netMode == NetmodeID.SinglePlayer)
                Main.LocalPlayer?.GetModPlayer<MissionPlayer>()?.SyncFromWorldSystem();
            else if (Main.netMode == NetmodeID.Server)
                DebugSendSyncAllToAllClients();
            return;
        }

        if (!_missions.TryGetValue(missionId, out var mission) || mission == null)
        {
            mission = MissionRegistry.CreateMission(missionId) ?? new Mission { Id = missionId };
            _missions[missionId] = mission;
        }

        mission.Status = status;

        if (status != MissionStatus.NotAccepted)
            SetStoryProgressStarted(true);

        if (status == MissionStatus.Completed)
        {
            // 这是调试入口：不发奖励、不扣材料，只写“完成信息”供 UI 展示
            if (requestClient >= 0 && requestClient < Main.maxPlayers)
            {
                var p = Main.player[requestClient];
                if (p != null && p.active)
                {
                    mission.LastCompletedByWhoAmI = (byte)requestClient;
                    mission.LastCompletedByName = p.name ?? string.Empty;
                }
            }
            mission.LastCompletedAtServerTick = Main.GameUpdateCount;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
            Main.LocalPlayer?.GetModPlayer<MissionPlayer>()?.SyncFromWorldSystem();
        else if (Main.netMode == NetmodeID.Server)
            DebugSendSyncAllToAllClients();
    }

    public void Accept(string id, int requestClient = -1) => TryAccept(id, requestClient);

    public MissionOperationResult TryAccept(string id, int requestClient = -1, bool bypassAccessRule = false)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return new(MissionOperationCode.AuthorityRequired);
        if (string.IsNullOrWhiteSpace(id))
            return new(MissionOperationCode.InvalidId);
        if (!MissionRegistry.IsMissionRegistered(id))
            return new(MissionOperationCode.NotRegistered, id);

        if (_missions.TryGetValue(id, out var existingMission))
        {
            if (existingMission != null && existingMission.Status != MissionStatus.NotAccepted)
                return new(MissionOperationCode.AlreadyApplied);

            // NotAccepted 不应作为实体条目长期留在权威表中。容忍旧存档或调试数据，
            // 让脚本的 add_mission 可以重新建立一个干净的进行中任务。
            _missions.Remove(id);
        }

        Player requester = requestClient >= 0 && requestClient < Main.maxPlayers ? Main.player[requestClient] : null;
        if (!bypassAccessRule)
        {
            if (requester == null || !requester.active)
                return new(MissionOperationCode.InvalidPlayer);
            var access = MissionRegistry.CheckAccept(id, requester);
            if (!access.Succeeded) return access;
        }
        var mission = MissionRegistry.CreateMission(id);
        if (mission == null)
            return new(MissionOperationCode.NotRegistered, id);

        mission.Status = MissionStatus.InProgress;
        _missions[id] = mission;
        SetStoryProgressStarted(true);

        Player acceptingPlayer = null;
        if (requestClient >= 0 && requestClient < Main.maxPlayers)
        {
            Player candidate = Main.player[requestClient];
            if (candidate != null && candidate.active)
                acceptingPlayer = candidate;
        }

        // 接取后立刻评估一次（避免“已满足条件但要等下一次 tick 才变可提交”）
        UpdateSingleMissionCanComplete(mission);

        // Clients translate this state transition into local guide messages.
        if (Main.netMode == NetmodeID.Server)
        {
            LuxNet.BroadcastMissionStatus(Mod, id, mission.Status);
        }
        else if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Main.LocalPlayer.GetModPlayer<MissionPlayer>().SyncFromWorldSystem(id);
        }
        // Publish acceptance before its unlock announcements on both authority paths.
        MissionRegistry.NotifyAccepted(id, acceptingPlayer);
        return MissionOperationResult.Success;
    }

    private void DebugSendSyncAllToAllClients()
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        var entries = GetAllMissionSyncEntries();
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            var p = Main.player[i];
            if (p == null || !p.active)
                continue;

            LuxNet.SendMissionSyncAll(Mod, i, entries);
        }
    }

    private void SetStoryProgressStarted(bool enabled)
    {
        if (HasStartedStory == enabled)
            return;

        HasStartedStory = enabled;

        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    /// <summary>
    /// Marks the prologue as started even when no mission has been accepted yet.
    /// The portal encounter is part of the story and must appear in the world list.
    /// </summary>
    public void MarkStoryStarted() => SetStoryProgressStarted(true);

    private bool IsWorldStoryStarted()
        => HasStartedStory ||
           LuxcinderWorld.ancientDeepLightPortalFirstContactSeen ||
           LuxcinderWorld.strangeStoneDefeated ||
           LuxcinderWorld.portalRepaired ||
           LuxcinderWorld.raniaArrived ||
           LuxcinderWorld.ancientDeepLightPortalActivated;

    public MissionOperationResult TryComplete(string id, int completingPlayerIndex = -1)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return new(MissionOperationCode.AuthorityRequired);
        if (string.IsNullOrWhiteSpace(id))
            return new(MissionOperationCode.InvalidId);

        if (!_missions.TryGetValue(id, out var mission) || mission == null)
            return new(MissionOperationCode.NotAccepted, id);

        if (mission.Status == MissionStatus.Completed)
            return new(MissionOperationCode.AlreadyApplied);

        // 完成是“交付行为”，必须由服务器以触发者为准做一次严格校验（否则多人会出现“你没带材料也能交”的怪事）
        Player completingPlayer = null;
        if (completingPlayerIndex >= 0 && completingPlayerIndex < Main.maxPlayers)
        {
            var p = Main.player[completingPlayerIndex];
            if (p != null && p.active)
                completingPlayer = p;
        }

        // Only single-player calls may fall back to the local player.
        if (Main.netMode == NetmodeID.SinglePlayer && completingPlayerIndex < 0)
            completingPlayer = Main.LocalPlayer;
        if (completingPlayer == null)
            return new(MissionOperationCode.InvalidPlayer);

        bool distributedTurnIn = DistributedTurnInAcrossOnlinePlayers && mission.AllowDistributedTurnIn;
        bool ok = distributedTurnIn
            ? AreAllConditionsSatisfiedByOnlinePlayersCombined(mission)
            : AreAllConditionsSatisfiedBy(mission, completingPlayer);
        if (!ok)
            return new(MissionOperationCode.ConditionsNotMet, "One or more objectives are unsatisfied for the turn-in policy.");

        // 先扣材料再发奖励：避免“奖励已发但材料扣不掉”的状态错乱
        string consumptionSummary = null;
        if (distributedTurnIn)
        {
            if (!TryConsumeTurnInItemsFromOnlinePlayers(mission, completingPlayer, out consumptionSummary))
                return new(MissionOperationCode.ItemsUnavailable);
        }
        else
        {
            ConsumeTurnInItems(mission, completingPlayer, out consumptionSummary);
        }

        // 发放奖励：共享任务默认奖励发给所有在线玩家（更符合组队体验）
        if (RewardAllOnlinePlayers)
        {
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                var p = Main.player[i];
                if (p != null && p.active)
                    GiveRewardToPlayer(mission, p);
            }
        }
        else
        {
            GiveRewardToPlayer(mission, completingPlayer);
        }

        // 任务交付消耗（目前只对“收集物品”条件生效）
        if (BroadcastTurnInConsumptionDetails && !string.IsNullOrWhiteSpace(consumptionSummary))
            BroadcastTurnInConsumed(consumptionSummary);

        // 记录“最后完成者”，用于多人世界共享任务的 UI 右侧展示
        mission.LastCompletedByName = completingPlayer.name;
        mission.LastCompletedAtServerTick = Main.GameUpdateCount;
        mission.LastCompletedByWhoAmI = (byte)completingPlayer.whoAmI;

        mission.Status = MissionStatus.Completed;

        if (Main.netMode == NetmodeID.Server)
            LuxNet.BroadcastMissionStatus(Mod, id, mission.Status, completedByWho: mission.LastCompletedByWhoAmI, completedByName: mission.LastCompletedByName, completedTick: mission.LastCompletedAtServerTick);
        return MissionOperationResult.Success;
    }

    private static bool AreAllConditionsSatisfiedBy(Mission mission, Player player)
    {
        if (mission == null || player == null)
            return false;

        // 只要任何一个条件不满足，就不能交付完成
        foreach (var cond in mission.Conditions)
        {
            if (cond == null)
                continue;

            if (!cond.IsAccomplished(player))
                return false;
        }

        return true;
    }


    private static bool AreAllConditionsSatisfiedByOnlinePlayersCombined(Mission mission)
    {
        if (mission == null)
            return false;

        bool anyOnline = false;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            if (Main.player[i]?.active == true)
            {
                anyOnline = true;
                break;
            }
        }

        if (!anyOnline)
            return false;

        foreach (var cond in mission.Conditions)
        {
            if (cond == null)
                continue;

            if (cond is ItemCollectCondition itemCond)
            {
                int total = 0;
                for (int i = 0; i < Main.maxPlayers; i++)
                {
                    var p = Main.player[i];
                    if (p?.active != true)
                        continue;
                    total += CountItemInInventory(p, itemCond.ItemType);
                }

                if (total < itemCond.Amount)
                    return false;

                continue;
            }

            bool satisfied = false;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                var p = Main.player[i];
                if (p?.active != true)
                    continue;

                if (cond.IsAccomplished(p))
                {
                    satisfied = true;
                    break;
                }
            }

            if (!satisfied)
                return false;
        }

        return true;
    }

    private static void ConsumeTurnInItems(Mission mission, Player player)
    {
        if (mission == null || player == null)
            return;

        foreach (var cond in mission.Conditions)
        {
            if (cond is not ItemCollectCondition itemCond)
                continue;

            ConsumeItemFromPlayerInventory(player, itemCond.ItemType, itemCond.Amount);
        }
    }

    private static void ConsumeTurnInItems(Mission mission, Player player, out string summary)
    {
        summary = null;
        if (mission == null || player == null)
            return;

        List<string> lines = null;
        foreach (var cond in mission.Conditions)
        {
            if (cond is not ItemCollectCondition itemCond)
                continue;

            int removed = ConsumeItemFromPlayerInventoryCount(player, itemCond.ItemType, itemCond.Amount);
            if (removed <= 0)
                continue;

            lines ??= new List<string>();
            string itemName = GetItemNameSafe(itemCond.ItemType);
            lines.Add($"{itemName}×{removed}（{player.name}-{removed}）");
        }

        if (lines != null)
            summary = string.Join("；", lines);
    }

    private static bool TryConsumeTurnInItemsFromOnlinePlayers(Mission mission, Player preferFirst, out string summary)
    {
        summary = null;
        if (mission == null)
            return false;

        // 收集并合并“交付物品”条件（同物品会累加）
        Dictionary<int, int> requiredByItem = null;
        foreach (var cond in mission.Conditions)
        {
            if (cond is not ItemCollectCondition itemCond)
                continue;
            if (itemCond.ItemType <= 0 || itemCond.Amount <= 0)
                continue;

            requiredByItem ??= new Dictionary<int, int>();
            requiredByItem.TryGetValue(itemCond.ItemType, out int cur);
            requiredByItem[itemCond.ItemType] = cur + itemCond.Amount;
        }

        // 没有“交付物品”类条件：视为无需消耗
        if (requiredByItem == null || requiredByItem.Count == 0)
            return true;

        // 先校验队伍总量是否足够（避免扣到一半才发现不够）
        foreach (var kv in requiredByItem)
        {
            int itemType = kv.Key;
            int required = kv.Value;

            int total = 0;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                var p = Main.player[i];
                if (p?.active != true)
                    continue;
                total += CountItemInInventory(p, itemType);
            }

            if (total < required)
                return false;
        }

        // 扣除顺序：优先触发者，不足再按 whoAmI 顺序扣其他在线玩家
        List<Player> players = new List<Player>();
        HashSet<int> added = new HashSet<int>();
        if (preferFirst?.active == true)
        {
            players.Add(preferFirst);
            added.Add(preferFirst.whoAmI);
        }

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            var p = Main.player[i];
            if (p?.active != true)
                continue;
            if (added.Contains(p.whoAmI))
                continue;
            players.Add(p);
            added.Add(p.whoAmI);
        }

        List<string> lines = new List<string>();
        foreach (var kv in requiredByItem)
        {
            int itemType = kv.Key;
            int required = kv.Value;
            int remaining = required;

            List<string> perPlayer = new List<string>();
            for (int i = 0; i < players.Count && remaining > 0; i++)
            {
                var p = players[i];
                int taken = ConsumeItemFromPlayerInventoryCount(p, itemType, remaining);
                if (taken <= 0)
                    continue;

                remaining -= taken;
                perPlayer.Add($"{p.name}-{taken}");
            }

            // 理论上不会发生（前面校验过总量），兜底避免状态错乱
            if (remaining > 0)
                return false;

            string itemName = GetItemNameSafe(itemType);
            lines.Add($"{itemName}×{required}（{string.Join("，", perPlayer)}）");
        }

        summary = lines.Count == 0 ? null : string.Join("；", lines);
        return true;
    }

    private static int ConsumeItemFromPlayerInventoryCount(Player player, int itemType, int amount)
    {
        if (player == null || amount <= 0 || itemType <= 0)
            return 0;

        int remaining = amount;
        for (int i = 0; i < player.inventory.Length && remaining > 0; i++)
        {
            var item = player.inventory[i];
            if (item == null || item.type != itemType || item.stack <= 0)
                continue;

            int take = remaining <= item.stack ? remaining : item.stack;
            item.stack -= take;
            remaining -= take;

            if (item.stack <= 0)
                item.TurnToAir();

            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, i);
        }

        return amount - remaining;
    }

    private static void BroadcastTurnInConsumed(string consumptionSummary)
    {
        if (string.IsNullOrWhiteSpace(consumptionSummary))
            return;

        string key = "Mods.Luxcinder.MissionSystem.TeamTurnIn.Consumed";
        string msg = Language.Exists(key)
            ? Language.GetTextValue(key, consumptionSummary)
            : $"Turn-in consumed: {consumptionSummary}";

        Color color = new Color(180, 240, 180);

        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(msg), color);
        else
            Main.NewText(msg, color);
    }

    private static string GetItemNameSafe(int itemType)
    {
        try
        {
            if (itemType <= 0)
                return $"Item:{itemType}";
            return Lang.GetItemNameValue(itemType);
        }
        catch
        {
            return $"Item:{itemType}";
        }
    }

    private static void ConsumeItemFromPlayerInventory(Player player, int itemType, int amount)
    {
        if (player == null || amount <= 0 || itemType <= 0)
            return;

        int remaining = amount;

        // 只扫描主背包（inventory），不动装备/猪猪存钱罐等，避免误删
        for (int i = 0; i < player.inventory.Length && remaining > 0; i++)
        {
            var item = player.inventory[i];
            if (item == null || item.type != itemType || item.stack <= 0)
                continue;

            int take = remaining <= item.stack ? remaining : item.stack;
            item.stack -= take;
            remaining -= take;

            if (item.stack <= 0)
                item.TurnToAir();
        }
    }

    private static int CountItemInInventory(Player player, int itemType)
    {
        if (player == null || itemType <= 0)
            return 0;

        int count = 0;
        for (int i = 0; i < player.inventory.Length; i++)
        {
            var item = player.inventory[i];
            if (item != null && item.type == itemType && item.stack > 0)
                count += item.stack;
        }
        return count;
    }

    private void GiveRewardToPlayer(Mission mission, Player player)
    {
        if (mission == null || player == null)
            return;

        if (MissionRegistry.HasPersonalReward(mission.Id) && !TryMarkRewardClaimed(mission.Id, player))
            return;

        // 优先使用注册表奖励（按任务 ID）
        MissionRegistry.GiveReward(mission.Id, player);

        // 兼容旧 RewardAction
#pragma warning disable CS0618
        mission.RewardAction?.Invoke(player);
#pragma warning restore CS0618
    }

    private void GrantPendingRewardsToOnlinePlayers()
    {
        if (!RewardAllOnlinePlayers)
            return;

        foreach (Mission mission in _missions.Values)
        {
            if (mission == null || mission.Status != MissionStatus.Completed || !MissionRegistry.HasPersonalReward(mission.Id))
                continue;

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player player = Main.player[i];
                if (player != null && player.active)
                    GiveRewardToPlayer(mission, player);
            }
        }
    }

    private bool TryMarkRewardClaimed(string missionId, Player player)
    {
        string playerKey = NormalizeRewardPlayerKey(player?.name);
        if (string.IsNullOrWhiteSpace(missionId) || string.IsNullOrEmpty(playerKey))
            return false;

        if (!_rewardClaims.TryGetValue(missionId, out HashSet<string> players))
        {
            players = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _rewardClaims[missionId] = players;
        }

        return players.Add(playerKey);
    }

    private void MigrateLegacyRewardClaims()
    {
        foreach (Mission mission in _missions.Values)
        {
            if (mission == null || mission.Status != MissionStatus.Completed || string.IsNullOrWhiteSpace(mission.LastCompletedByName))
                continue;

            string playerKey = NormalizeRewardPlayerKey(mission.LastCompletedByName);
            if (string.IsNullOrEmpty(playerKey))
                continue;

            if (!_rewardClaims.TryGetValue(mission.Id, out HashSet<string> players))
            {
                players = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                _rewardClaims[mission.Id] = players;
            }

            players.Add(playerKey);
        }
    }

    private static string NormalizeRewardPlayerKey(string playerName)
    {
        string normalized = playerName?.Trim() ?? string.Empty;
        return normalized.Length is > 0 and <= 64 ? normalized : string.Empty;
    }

    private void RecalculateAndSyncCanComplete()
    {
        foreach (var mission in _missions.Values)
        {
            if (mission == null)
                continue;

            if (mission.Status == MissionStatus.Completed)
                continue;

            var old = mission.Status;
            UpdateSingleMissionCanComplete(mission);
            if (Main.netMode == NetmodeID.Server && old != mission.Status)
                LuxNet.BroadcastMissionStatus(Mod, mission.Id, mission.Status);
        }
    }

    private void UpdateSingleMissionCanComplete(Mission mission)
    {
        if (mission == null)
            return;

        if (mission.Status != MissionStatus.InProgress && mission.Status != MissionStatus.CanComplete)
            return;

        bool can = IsMissionAccomplishedByAnyOnlinePlayer(mission);
        mission.Status = can ? MissionStatus.CanComplete : MissionStatus.InProgress;
    }

    private static bool IsMissionAccomplishedByAnyOnlinePlayer(Mission mission)
    {
        if (mission == null)
            return false;

        // Keep the displayed CanComplete state consistent with the completion path.
        // In distributed turn-in mode, different players may hold the items and
        // satisfy the biome/world conditions respectively.
        if (DistributedTurnInAcrossOnlinePlayers && mission.AllowDistributedTurnIn)
            return AreAllConditionsSatisfiedByOnlinePlayersCombined(mission);

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            var p = Main.player[i];
            if (p == null || !p.active)
                continue;

            bool ok = true;
            foreach (var cond in mission.Conditions)
            {
                if (cond == null)
                    continue;

                if (!cond.IsAccomplished(p))
                {
                    ok = false;
                    break;
                }
            }

            if (ok)
                return true;
        }

        return false;
    }

    private List<TagCompound> SerializeMissions()
    {
        var missionsTag = new List<TagCompound>();

        foreach (var mission in _missions.Values)
        {
            if (mission == null || string.IsNullOrWhiteSpace(mission.Id))
                continue;

             var missionTag = new TagCompound
             {
                 ["id"] = mission.Id,
                 ["status"] = (int)mission.Status,
                 ["name"] = mission.Name?.Key ?? string.Empty,
                 ["description"] = mission.Description?.Key ?? string.Empty,
                 ["completedBy"] = mission.LastCompletedByName ?? string.Empty,
                 ["completedTick"] = (long)mission.LastCompletedAtServerTick,
             };

            var condProgress = new List<TagCompound>();
            for (int conditionIndex = 0; conditionIndex < mission.Conditions.Count; conditionIndex++)
            {
                var cond = mission.Conditions[conditionIndex];
                if (cond == null)
                    continue;

                TagCompound tagCond = new TagCompound
                {
                    ["type"] = cond.GetType().FullName,
                    ["index"] = conditionIndex,
                };

                TagCompound content = new TagCompound();
                cond.Save(content);
                tagCond["content"] = content;
                condProgress.Add(tagCond);
            }

            missionTag["condProgress"] = condProgress;
            missionsTag.Add(missionTag);
        }

        return missionsTag;
    }

    private void DeserializeMissions(List<TagCompound> missionsTag)
    {
        if (missionsTag == null)
            return;

        foreach (var missionTag in missionsTag)
        {
            if (missionTag == null)
                continue;

            string id = missionTag.GetString("id");
            if (string.IsNullOrWhiteSpace(id))
                continue;

            if (!MissionRegistry.IsMissionRegistered(id))
                continue;

            var mission = MissionRegistry.CreateMission(id) ?? new Mission { Id = id };
            mission.Status = (MissionStatus)missionTag.Get<int>("status");
            if (mission.Status == MissionStatus.CanComplete)
                mission.Status = MissionStatus.InProgress;

            // 条件进度（如果类型一致就 Load；不一致则跳过，避免版本升级炸档）
            mission.LastCompletedByName = missionTag.ContainsKey("completedBy") ? missionTag.GetString("completedBy") : string.Empty;
            if (missionTag.ContainsKey("completedTick"))
                mission.LastCompletedAtServerTick = (ulong)missionTag.Get<long>("completedTick");
            mission.LastCompletedByWhoAmI = 255;

            try
            {
                var condProgress = missionTag.GetList<TagCompound>("condProgress")?.ToList() ?? new List<TagCompound>();
                var restoredConditionIndices = new HashSet<int>();
                for (int savedPosition = 0; savedPosition < condProgress.Count; savedPosition++)
                {
                    var condTag = condProgress[savedPosition];
                    string type = condTag.GetString("type");
                    if (string.IsNullOrWhiteSpace(type))
                        continue;

                    int preferredIndex = condTag.ContainsKey("index")
                        ? condTag.GetInt("index")
                        : savedPosition;
                    int targetIndex = FindCompatibleConditionIndex(
                        mission.Conditions,
                        type,
                        preferredIndex,
                        restoredConditionIndices);
                    if (targetIndex < 0)
                        continue;

                    mission.Conditions[targetIndex].Load(condTag.Get<TagCompound>("content"));
                    restoredConditionIndices.Add(targetIndex);
                }
            }
            catch
            {
                // 存档兼容：条件结构变化时宁可丢失进度也不要炸世界存档
            }

            _missions[id] = mission;
        }
    }

    private static void CopyCompatibleConditionState(
        IReadOnlyList<MissionCondition> sourceConditions,
        IReadOnlyList<MissionCondition> targetConditions)
    {
        if (sourceConditions == null || targetConditions == null)
            return;

        var restoredConditionIndices = new HashSet<int>();
        for (int sourceIndex = 0; sourceIndex < sourceConditions.Count; sourceIndex++)
        {
            MissionCondition source = sourceConditions[sourceIndex];
            if (source == null)
                continue;

            int targetIndex = FindCompatibleConditionIndex(
                targetConditions,
                source.GetType().FullName,
                sourceIndex,
                restoredConditionIndices);
            if (targetIndex < 0)
                continue;

            try
            {
                var state = new TagCompound();
                source.Save(state);
                targetConditions[targetIndex].Load(state);
                restoredConditionIndices.Add(targetIndex);
            }
            catch
            {
                // Legacy condition data is optional; current registry configuration stays authoritative.
            }
        }
    }

    private static int FindCompatibleConditionIndex(
        IReadOnlyList<MissionCondition> conditions,
        string conditionTypeName,
        int preferredIndex,
        HashSet<int> restoredConditionIndices)
    {
        if (conditions == null || string.IsNullOrWhiteSpace(conditionTypeName))
            return -1;

        if (preferredIndex >= 0 &&
            preferredIndex < conditions.Count &&
            !restoredConditionIndices.Contains(preferredIndex) &&
            IsConditionType(conditions[preferredIndex], conditionTypeName))
        {
            return preferredIndex;
        }

        for (int i = 0; i < conditions.Count; i++)
        {
            if (restoredConditionIndices.Contains(i))
                continue;
            if (IsConditionType(conditions[i], conditionTypeName))
                return i;
        }

        return -1;
    }

    private static bool IsConditionType(MissionCondition condition, string conditionTypeName)
        => condition != null &&
           string.Equals(condition.GetType().FullName, conditionTypeName, StringComparison.Ordinal);
}
