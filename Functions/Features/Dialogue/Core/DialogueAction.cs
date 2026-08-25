namespace Luxcinder.Functions.Features.Dialogue.Core;

/// <summary>
/// 对话动作类型
/// </summary>
public enum DialogueActionType
{
    /// <summary>
    /// 跳转到段落（不可返回）
    /// </summary>
    Jump,

    /// <summary>
    /// 跳转到段落（可返回）
    /// </summary>
    JumpWithReturn,

    /// <summary>
    /// 返回上一层
    /// </summary>
    Return,

    /// <summary>
    /// 添加任务
    /// </summary>
    AddMission,

    /// <summary>
    /// 完成任务（设置状态为可完成后立即调用完成）
    /// </summary>
    AccomplishMission,

    /// <summary>
    /// 立即完成任务（跳过条件检查）
    /// </summary>
    CompleteMission,

    /// <summary>
    /// 给予玩家物品
    /// </summary>
    GiveItem,
    CustomAction
}

/// <summary>
/// 对话动作
/// </summary>
public class DialogueAction
{
    /// <summary>
    /// 动作类型
    /// </summary>
    public DialogueActionType Type { get; set; }

    /// <summary>
    /// 动作参数（段落名或任务 ID）
    /// </summary>
    public string Parameter { get; set; }

    /// <summary>
    /// 第二参数（用于 GiveItem 的数量）
    /// </summary>
    public int SecondParameter { get; set; } = 1;

    public string SecondStringParameter { get; set; }

    public static DialogueAction Jump(string paragraph) =>
        new() { Type = DialogueActionType.Jump, Parameter = paragraph };

    public static DialogueAction JumpWithReturn(string paragraph) =>
        new() { Type = DialogueActionType.JumpWithReturn, Parameter = paragraph };

    public static DialogueAction Return() =>
        new() { Type = DialogueActionType.Return };

    public static DialogueAction AddMission(string missionId) =>
        new() { Type = DialogueActionType.AddMission, Parameter = missionId };

    public static DialogueAction AccomplishMission(string missionId) =>
        new() { Type = DialogueActionType.AccomplishMission, Parameter = missionId };

    public static DialogueAction CompleteMission(string missionId) =>
        new() { Type = DialogueActionType.CompleteMission, Parameter = missionId };

    public static DialogueAction GiveItem(string itemType, int stack = 1) =>
        new() { Type = DialogueActionType.GiveItem, Parameter = itemType, SecondParameter = stack };

    public static DialogueAction CustomAction(string actionName, string parameter = "") =>
        new() { Type = DialogueActionType.CustomAction, Parameter = actionName, SecondStringParameter = parameter ?? "" };
}

