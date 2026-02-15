using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.Net;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Functions.MissionSystem;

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

    // 任务权威数据（只在服务器/单机有效；多人客户端会通过 Packet 镜像到 MissionPlayer）
    private readonly Dictionary<string, Mission> _missions = new(StringComparer.Ordinal);

    // 服务器评估频率：越小越实时，但越耗；任务量很小，30 tick 足够了
    private const int CanCompleteRecalcIntervalTicks = 10;
    private int _recalcTimer;

    /// <summary>
    /// 共享任务奖励分发模式：
    /// - true：完成时奖励发给当前世界所有在线玩家（更符合“共享任务”）
    /// - false：只奖励触发完成的玩家（更像“共享进度”）
    /// </summary>
    // 可调策略：默认“共享任务=全员奖励”。如果你想改成“只奖励触发者”，把它改为 false 即可。
    public static bool RewardAllOnlinePlayers = true;

    public override void OnWorldLoad()
    {
        _missions.Clear();
        _recalcTimer = 0;
    }

    public override void OnWorldUnload()
    {
        _missions.Clear();
        _recalcTimer = 0;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        // 只保存已接取过的任务（未接取的任务无需落盘）
        tag[SaveKey_SharedMissions] = SerializeMissions();
    }

    public override void LoadWorldData(TagCompound tag)
    {
        _missions.Clear();

        if (!tag.ContainsKey(SaveKey_SharedMissions))
            return;

        DeserializeMissions(tag.GetList<TagCompound>(SaveKey_SharedMissions)?.ToList());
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
        RecalculateAndSyncCanComplete();
    }

    public IReadOnlyList<(string Id, MissionStatus Status)> GetAllMissionStatuses()
    {
        var list = new List<(string, MissionStatus)>(_missions.Count);
        foreach (var kv in _missions)
            list.Add((kv.Key, kv.Value?.Status ?? MissionStatus.NotAccepted));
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

    public bool IsAccepted(string id) => !string.IsNullOrWhiteSpace(id) && _missions.ContainsKey(id);

    public bool IsCompleted(string id)
        => !string.IsNullOrWhiteSpace(id) && _missions.TryGetValue(id, out var m) && m.Status == MissionStatus.Completed;

    public bool IsCanComplete(string id)
        => !string.IsNullOrWhiteSpace(id) && _missions.TryGetValue(id, out var m) && m.Status == MissionStatus.CanComplete;

    public Mission Get(string id) => _missions.TryGetValue(id, out var m) ? m : null;

    public void Accept(string id, int requestClient = -1)
    {
        if (string.IsNullOrWhiteSpace(id))
            return;

        if (_missions.ContainsKey(id))
            return;

        var mission = MissionRegistry.CreateMission(id);
        if (mission == null)
            return;

        mission.Status = MissionStatus.InProgress;
        _missions[id] = mission;

        // 接取后立刻评估一次（避免“已满足条件但要等下一次 tick 才变可提交”）
        UpdateSingleMissionCanComplete(mission);

        // 广播状态给所有客户端；同时给触发者弹出“接取任务”UI（只对触发者弹，不骚扰全员）
        if (Main.netMode == NetmodeID.Server)
        {
            LuxNet.BroadcastMissionStatus(Mod, id, mission.Status);
            if (requestClient >= 0)
                LuxNet.SendUiOpenMissionAcceptance(Mod, requestClient);
        }
    }

    public void TryComplete(string id, int completingPlayerIndex = -1)
    {
        if (string.IsNullOrWhiteSpace(id))
            return;

        if (!_missions.TryGetValue(id, out var mission) || mission == null)
            return;

        if (mission.Status == MissionStatus.Completed)
            return;

        // 完成是“交付行为”，必须由服务器以触发者为准做一次严格校验（否则多人会出现“你没带材料也能交”的怪事）
        Player completingPlayer = null;
        if (completingPlayerIndex >= 0 && completingPlayerIndex < Main.maxPlayers)
        {
            var p = Main.player[completingPlayerIndex];
            if (p != null && p.active)
                completingPlayer = p;
        }

        // 单机/兜底：用第一个在线玩家
        completingPlayer ??= Main.player.FirstOrDefault(p => p?.active == true);
        if (completingPlayer == null)
            return;

        if (!AreAllConditionsSatisfiedBy(mission, completingPlayer))
            return;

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
        ConsumeTurnInItems(mission, completingPlayer);

        mission.Status = MissionStatus.Completed;

        if (Main.netMode == NetmodeID.Server)
            LuxNet.BroadcastMissionStatus(Mod, id, mission.Status);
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

    private static void GiveRewardToPlayer(Mission mission, Player player)
    {
        if (mission == null || player == null)
            return;

        // 优先使用注册表奖励（按任务 ID）
        MissionRegistry.GiveReward(mission.Id, player);

        // 兼容旧 RewardAction
#pragma warning disable CS0618
        mission.RewardAction?.Invoke(player);
#pragma warning restore CS0618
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
                ["description"] = mission.Description?.Key ?? string.Empty
            };

            var condProgress = new List<TagCompound>();
            foreach (var cond in mission.Conditions)
            {
                if (cond == null)
                    continue;

                TagCompound tagCond = new TagCompound
                {
                    ["type"] = cond.GetType().FullName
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
            try
            {
                var condProgress = missionTag.GetList<TagCompound>("condProgress")?.ToList() ?? new List<TagCompound>();
                foreach (var condTag in condProgress)
                {
                    string type = condTag.GetString("type");
                    Type condType = Type.GetType(type);
                    if (condType == null)
                        continue;

                    var cond = mission.Conditions.FirstOrDefault(c => c?.GetType() == condType);
                    if (cond == null)
                        continue;

                    cond.Load(condTag.Get<TagCompound>("content"));
                }
            }
            catch
            {
                // 存档兼容：条件结构变化时宁可丢失进度也不要炸世界存档
            }

            _missions[id] = mission;
        }
    }
}
