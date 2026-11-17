using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Functions.Features.Blueprints;
using Terraria;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.Missions.Core;

/// <summary>
/// 任务注册表 - 支持分布式注册任务和奖励
/// </summary>
public static class MissionRegistry
{
    // 任务工厂
    private static readonly Dictionary<string, Func<Mission>> _missionFactories = new();
    
    // 奖励回调（直接与任务 ID 关联）
    private static readonly Dictionary<string, Action<Player>> _rewards = new();

    // 接取回调（用于解锁蓝图等一次性世界进度）
    private static readonly Dictionary<string, Action<Player>> _acceptedCallbacks = new();

    private static readonly Dictionary<string, string[]> _blueprintsOnAccepted = new();
    private static readonly Dictionary<string, string[]> _blueprintsOnCompleted = new();
    private static readonly Dictionary<string, MissionChapter> _chapters = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, Func<Player, MissionOperationResult>> _acceptRules = new(StringComparer.Ordinal);

    public static void RegisterAcceptRule(string id, Func<Player, MissionOperationResult> rule)
        => _acceptRules[id] = rule ?? throw new ArgumentNullException(nameof(rule));

    public static MissionOperationResult CheckAccept(string id, Player player)
        => _acceptRules.TryGetValue(id, out var rule)
            ? rule(player)
            : new(MissionOperationCode.NoAccessRule, id);

    public static IEnumerable<MissionChapter> AllChapters => _chapters.Values.OrderBy(chapter => chapter.Order);

    public static void RegisterChapter(string id, LocalizedText title, int order)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Chapter ID cannot be empty.", nameof(id));

        _chapters[id] = new MissionChapter(id, title, order);
    }

    public static MissionChapter GetChapter(string id)
        => !string.IsNullOrWhiteSpace(id) && _chapters.TryGetValue(id, out MissionChapter chapter)
            ? chapter
            : null;

    public static MissionChapterProgress CalculateChapterProgress(string chapterId, IEnumerable<Mission> missions)
    {
        var statuses = missions?
            .Where(mission => mission != null && !string.IsNullOrWhiteSpace(mission.Id))
            .ToDictionary(mission => mission.Id, mission => mission.Status, StringComparer.Ordinal)
            ?? new Dictionary<string, MissionStatus>(StringComparer.Ordinal);

        List<Mission> definitions = _missionFactories.Values
            .Select(factory => factory?.Invoke())
            .Where(mission => mission != null && string.Equals(mission.ChapterId, chapterId, StringComparison.Ordinal))
            .ToList();

        int completed = definitions.Count(definition =>
            statuses.TryGetValue(definition.Id, out MissionStatus status) && status == MissionStatus.Completed);
        int accepted = definitions.Count(definition =>
            statuses.TryGetValue(definition.Id, out MissionStatus status) && status != MissionStatus.NotAccepted);

        return new MissionChapterProgress(chapterId, definitions.Count, accepted, completed);
    }

    public static MissionChapter GetCurrentChapter(IEnumerable<Mission> missions)
    {
        List<Mission> missionList = missions?.Where(mission => mission != null).ToList() ?? new List<Mission>();
        foreach (MissionChapter chapter in AllChapters)
        {
            MissionChapterProgress progress = CalculateChapterProgress(chapter.Id, missionList);
            if (progress.TotalMissions > 0 && !progress.IsCompleted)
                return chapter;
        }

        return null;
    }

    /// <summary>
    /// 注册任务和奖励
    /// </summary>
    /// <param name="id">任务 ID</param>
    /// <param name="factory">创建任务实例的工厂函数</param>
    /// <param name="reward">可选：任务完成奖励</param>
    /// <param name="onAccepted">可选：任务首次接取后的回调</param>
    public static void RegisterMission(
        string id,
        Func<Mission> factory,
        Action<Player> reward = null,
        Action<Player> onAccepted = null,
        IEnumerable<string> blueprintsOnAccepted = null,
        IEnumerable<string> blueprintsOnCompleted = null)
    {
        _missionFactories[id] = factory;
        if (reward != null)
            _rewards[id] = reward;
        else
            _rewards.Remove(id);
        if (onAccepted != null)
            _acceptedCallbacks[id] = onAccepted;
        else
            _acceptedCallbacks.Remove(id);

        RegisterBlueprintRewards(_blueprintsOnAccepted, id, blueprintsOnAccepted);
        RegisterBlueprintRewards(_blueprintsOnCompleted, id, blueprintsOnCompleted);
    }

    /// <summary>
    /// 创建任务实例
    /// </summary>
    public static Mission CreateMission(string id)
    {
        return _missionFactories.TryGetValue(id, out var factory) ? factory() : null;
    }

    /// <summary>
    /// 执行任务奖励
    /// </summary>
    public static void GiveReward(string id, Player player)
    {
        if (_rewards.TryGetValue(id, out var reward))
        {
            reward(player);
        }

        UnlockBlueprintRewards(_blueprintsOnCompleted, id);
    }

    public static bool HasPersonalReward(string id)
        => !string.IsNullOrWhiteSpace(id) && _rewards.ContainsKey(id);

    public static void NotifyAccepted(string id, Player player)
    {
        if (_acceptedCallbacks.TryGetValue(id, out var callback))
            callback(player);

        UnlockBlueprintRewards(_blueprintsOnAccepted, id);
    }

    /// <summary>
    /// 检查任务是否已注册
    /// </summary>
    public static bool IsMissionRegistered(string id) => _missionFactories.ContainsKey(id);

    /// <summary>
    /// 获取所有已注册的任务 ID
    /// </summary>
    public static IEnumerable<string> AllMissionIds => _missionFactories.Keys;

    /// <summary>
    /// 清理注册表
    /// </summary>
    public static void Unload()
    {
        _acceptRules.Clear();
        _missionFactories.Clear();
        _rewards.Clear();
        _acceptedCallbacks.Clear();
        _blueprintsOnAccepted.Clear();
        _blueprintsOnCompleted.Clear();
        _chapters.Clear();
    }

    private static void RegisterBlueprintRewards(
        Dictionary<string, string[]> destination,
        string missionId,
        IEnumerable<string> blueprintIds)
    {
        string[] ids = blueprintIds?
            .Where(static blueprintId => !string.IsNullOrWhiteSpace(blueprintId))
            .Distinct(StringComparer.Ordinal)
            .ToArray() ?? Array.Empty<string>();

        if (ids.Length == 0)
            destination.Remove(missionId);
        else
            destination[missionId] = ids;
    }

    private static void UnlockBlueprintRewards(Dictionary<string, string[]> source, string missionId)
    {
        if (!source.TryGetValue(missionId, out string[] blueprintIds))
            return;

        foreach (string blueprintId in blueprintIds)
            BlueprintAPI.Unlock(blueprintId);
    }
}
