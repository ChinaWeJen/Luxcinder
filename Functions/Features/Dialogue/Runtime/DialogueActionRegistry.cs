namespace Luxcinder.Functions.Features.Dialogue.Runtime;

using System;
using System.Collections.Generic;

/// <summary>
/// 对话动作注册表
/// </summary>
public static class DialogueActionRegistry
{
    /// <summary>
    /// 添加任务的回调
    /// </summary>
    public static Action<string> OnAddMission { get; set; }

    /// <summary>
    /// 完成任务的回调（通过条件检查）
    /// </summary>
    public static Action<string> OnAccomplishMission { get; set; }

    /// <summary>
    /// 完成任务的回调（仍校验条件；与 AccomplishMission 兼容）
    /// </summary>
    public static Action<string> OnCompleteMission { get; set; }

    /// <summary>
    /// 给予物品的回调 (itemType, stack)
    /// </summary>
    public static Action<string, int> OnGiveItem { get; set; }

    /// <summary>
    /// 自定义动作处理器
    /// </summary>
    private static readonly Dictionary<string, Action<string>> _customActions = new();

    /// <summary>
    /// 注册自定义动作
    /// </summary>
    public static void RegisterAction(string actionName, Action<string> handler)
    {
        _customActions[actionName] = handler;
    }

    /// <summary>
    /// 执行添加任务
    /// </summary>
    public static void AddMission(string missionId)
    {
        OnAddMission?.Invoke(missionId);
    }

    /// <summary>
    /// 执行完成任务（通过条件检查）
    /// </summary>
    public static void AccomplishMission(string missionId)
    {
        OnAccomplishMission?.Invoke(missionId);
    }

    /// <summary>
    /// 完成任务（仍校验条件）
    /// </summary>
    public static void CompleteMission(string missionId)
    {
        OnCompleteMission?.Invoke(missionId);
    }

    /// <summary>
    /// 给予玩家物品
    /// </summary>
    public static void GiveItem(string itemType, int stack = 1)
    {
        OnGiveItem?.Invoke(itemType, stack);
    }

    /// <summary>
    /// 执行自定义动作
    /// </summary>
    public static bool ExecuteCustomAction(string actionName, string parameter)
    {
        if (_customActions.TryGetValue(actionName, out var handler))
        {
            handler?.Invoke(parameter);
            return true;
        }
        return false;
    }

    /// <summary>
    /// 清除所有注册
    /// </summary>
    public static void Clear()
    {
        OnAddMission = null;
        OnAccomplishMission = null;
        OnCompleteMission = null;
        OnGiveItem = null;
        _customActions.Clear();
    }
}

