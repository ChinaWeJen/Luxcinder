#nullable enable

namespace Luxcinder.Functions.Features.Dialogue.UI.Typewriter;

/// <summary>
/// 对话发声类型。类型只决定打字音效，不影响文字速度与显示规则。
/// </summary>
public enum DialogueTypewriterKind
{
    StoryNpc,
    Protagonist,
    Boss,
}
