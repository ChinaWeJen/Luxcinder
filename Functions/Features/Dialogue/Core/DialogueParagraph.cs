namespace Luxcinder.Functions.Features.Dialogue.Core;

using System.Collections.Generic;

/// <summary>
/// 对话段落
/// </summary>
public class DialogueParagraph
{
    /// <summary>
    /// 段落名称（用于跳转）
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// 段落索引（用于默认跳转到下一段）
    /// </summary>
    public int Index { get; set; }

    /// <summary>
    /// 头像 ID（覆盖脚本默认头像）
    /// </summary>
    public string AvatarId { get; set; }

    /// <summary>
    /// NPC 说的话（多语言）
    /// </summary>
    public LocalizedText SayText { get; set; } = new();

    /// <summary>
    /// 选项列表
    /// </summary>
    public List<DialogueOption> Options { get; } = new();

    /// <summary>
    /// 是否为穷尽模式（所有选项需点击一遍）
    /// </summary>
    public bool Exhaust { get; set; }

    /// <summary>
    /// 进入本段时触发的表情标识，例如 Exclamation。
    /// </summary>
    public string EmoteId { get; set; }

    /// <summary>
    /// 完成后执行的动作列表
    /// </summary>
    public List<DialogueAction> Actions { get; } = new();

    /// <summary>
    /// 获取有效的头像 ID（如果本段落没有设置，则返回 null，由上层使用默认值）
    /// </summary>
    public string GetAvatarId() => AvatarId;
}
