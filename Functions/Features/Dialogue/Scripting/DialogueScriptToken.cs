namespace Luxcinder.Functions.Features.Dialogue.Scripting;

/// <summary>
/// 词法单元类型
/// </summary>
public enum TokenType
{
    /// <summary>
    /// 文件结束
    /// </summary>
    EOF,

    /// <summary>
    /// 注释行 (# ...)
    /// </summary>
    Comment,

    /// <summary>
    /// 段落开始 (=== 段落名 ===)
    /// </summary>
    ParagraphStart,

    /// <summary>
    /// avatar 命令
    /// </summary>
    Avatar,

    /// <summary>
    /// emote 命令（段落进入时触发表情图标）
    /// </summary>
    Emote,

    /// <summary>
    /// begin 命令
    /// </summary>
    Begin,

    /// <summary>
    /// say 命令
    /// </summary>
    Say,

    /// <summary>
    /// option 命令
    /// </summary>
    Option,

    /// <summary>
    /// exhaust 命令
    /// </summary>
    Exhaust,

    /// <summary>
    /// add_mission 命令
    /// </summary>
    AddMission,

    /// <summary>
    /// accomplish 命令
    /// </summary>
    Accomplish,

    /// <summary>
    /// complete 命令（立即完成任务）
    /// </summary>
    Complete,

    /// <summary>
    /// give_item 命令
    /// </summary>
    GiveItem,

    /// <summary>
    /// action 命令（自定义动作）
    /// </summary>
    Action,

    /// <summary>
    /// jump 命令
    /// </summary>
    Jump,

    /// <summary>
    /// return 命令
    /// </summary>
    Return,

    /// <summary>
    /// 缩进行（多语言文本）
    /// </summary>
    IndentedLine,

    /// <summary>
    /// 空行
    /// </summary>
    EmptyLine,

    /// <summary>
    /// 未知/错误
    /// </summary>
    Unknown
}

/// <summary>
/// 词法单元
/// </summary>
public class Token
{
    public TokenType Type { get; set; }
    public string Value { get; set; }
    public int LineNumber { get; set; }

    /// <summary>
    /// 跳转类型：true = 可返回 (=>)，false = 不可返回 (->)
    /// </summary>
    public bool CanReturn { get; set; }

    public Token(TokenType type, string value, int lineNumber)
    {
        Type = type;
        Value = value;
        LineNumber = lineNumber;
    }

    public override string ToString() => $"[{Type}] {Value} (line {LineNumber})";
}
