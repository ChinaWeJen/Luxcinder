using System;
using System.Collections.Generic;
using Terraria;

namespace Luxcinder.Functions.MissionSystem.Core;

/// <summary>
/// 任务注册表 - 支持分布式注册任务和奖励
/// </summary>
public static class MissionRegistry
{
    // 任务工厂
    private static readonly Dictionary<string, Func<Mission>> _missionFactories = new();
    
    // 奖励回调（直接与任务 ID 关联）
    private static readonly Dictionary<string, Action<Player>> _rewards = new();

    /// <summary>
    /// 注册任务和奖励
    /// </summary>
    /// <param name="id">任务 ID</param>
    /// <param name="factory">创建任务实例的工厂函数</param>
    /// <param name="reward">可选：任务完成奖励</param>
    public static void RegisterMission(string id, Func<Mission> factory, Action<Player> reward = null)
    {
        _missionFactories[id] = factory;
        if (reward != null)
        {
            _rewards[id] = reward;
        }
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
        _missionFactories.Clear();
        _rewards.Clear();
    }
}
