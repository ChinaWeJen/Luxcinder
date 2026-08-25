namespace Luxcinder.Functions.Features.Dialogue.Core;

/// <summary>
/// 对话选项
/// </summary>
public class DialogueOption
{
    /// <summary>
    /// 选项文本（多语言）
    /// </summary>
    public LocalizedText Text { get; set; } = new();

    /// <summary>
    /// 跳转目标段落名称
    /// </summary>
    public string TargetParagraph { get; set; }

    /// <summary>
    /// 是否可返回（=> vs ->）
    /// </summary>
    public bool CanReturn { get; set; }

    /// <summary>
    /// 运行时标记：是否已被点击（用于 exhaust 模式）
    /// </summary>
    public bool IsExhausted { get; set; }
}
