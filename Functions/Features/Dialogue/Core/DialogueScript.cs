using System.Collections.Generic;

namespace Luxcinder.Functions.Features.Dialogue.Core;

/// <summary>
/// 对话脚本（顶级数据结构）
/// </summary>
public class DialogueScript
{
    /// <summary>
    /// 脚本路径（用于调试）
    /// </summary>
    public string SourcePath { get; set; }

    /// <summary>
    /// 默认头像 ID
    /// </summary>
    public string DefaultAvatarId { get; set; }

    /// <summary>
    /// 起始段落名称
    /// </summary>
    public string BeginParagraph { get; set; }

    /// <summary>
    /// 所有段落（按名称索引）
    /// </summary>
    public Dictionary<string, DialogueParagraph> Paragraphs { get; } = new();

    /// <summary>
    /// 段落列表（按顺序）
    /// </summary>
    public List<DialogueParagraph> ParagraphList { get; } = new();

    /// <summary>
    /// 获取起始段落
    /// </summary>
    public DialogueParagraph GetBeginParagraph()
    {
        if (!string.IsNullOrEmpty(BeginParagraph) && Paragraphs.TryGetValue(BeginParagraph, out var p))
            return p;

        return ParagraphList.Count > 0 ? ParagraphList[0] : null;
    }

    /// <summary>
    /// 获取段落（按名称）
    /// </summary>
    public DialogueParagraph GetParagraph(string name)
    {
        return Paragraphs.TryGetValue(name, out var p) ? p : null;
    }

    /// <summary>
    /// 获取下一个段落
    /// </summary>
    public DialogueParagraph GetNextParagraph(DialogueParagraph current)
    {
        if (current == null)
            return null;

        int nextIndex = current.Index + 1;
        return nextIndex < ParagraphList.Count ? ParagraphList[nextIndex] : null;
    }

    /// <summary>
    /// 添加段落
    /// </summary>
    public void AddParagraph(DialogueParagraph paragraph)
    {
        paragraph.Index = ParagraphList.Count;
        ParagraphList.Add(paragraph);

        if (!string.IsNullOrEmpty(paragraph.Name))
        {
            Paragraphs[paragraph.Name] = paragraph;
        }
    }
}
