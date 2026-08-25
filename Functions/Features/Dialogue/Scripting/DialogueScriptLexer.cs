namespace Luxcinder.Functions.Features.Dialogue.Scripting;

using System.Collections.Generic;
using System.Text.RegularExpressions;

/// <summary>
/// .luxscript2 词法分析器
/// </summary>
public class DialogueScriptLexer
{
    // 段落开始: === 段落名 ===
    private static readonly Regex ParagraphStartRegex = new(@"^===+\s*(.*?)\s*=*$", RegexOptions.Compiled);

    // 缩进行: 两个空格开头
    private static readonly Regex IndentedLineRegex = new(@"^  (.+)$", RegexOptions.Compiled);

    // option -> 段落 或 option => 段落 (目标可选，无目标=下一段)
    private static readonly Regex OptionRegex = new(@"^option\s*(->|=>)\s*(.*)$", RegexOptions.Compiled);

    // jump -> 段落 或 jump => 段落
    private static readonly Regex JumpRegex = new(@"^jump\s*(->|=>)\s*(.+)$", RegexOptions.Compiled);

    private readonly string[] _lines;
    private int _currentLine;

    public DialogueScriptLexer(string source)
    {
        _lines = source.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        _currentLine = 0;
    }

    /// <summary>
    /// 获取所有 Token
    /// </summary>
    public List<Token> Tokenize()
    {
        var tokens = new List<Token>();

        while (_currentLine < _lines.Length)
        {
            var token = NextToken();
            tokens.Add(token);

            // 跳过注释和空行（但保留在 token 列表中以便调试）
            _currentLine++;
        }

        tokens.Add(new Token(TokenType.EOF, "", _currentLine + 1));
        return tokens;
    }

    private Token NextToken()
    {
        string line = _lines[_currentLine];
        int lineNum = _currentLine + 1;

        // 空行
        if (string.IsNullOrWhiteSpace(line))
        {
            return new Token(TokenType.EmptyLine, "", lineNum);
        }

        string trimmed = line.Trim();

        // 注释
        if (trimmed.StartsWith("#"))
        {
            return new Token(TokenType.Comment, trimmed[1..].Trim(), lineNum);
        }

        // 段落开始
        var paragraphMatch = ParagraphStartRegex.Match(trimmed);
        if (paragraphMatch.Success)
        {
            string name = paragraphMatch.Groups[1].Value.Trim();
            return new Token(TokenType.ParagraphStart, name, lineNum);
        }

        // 缩进行
        var indentMatch = IndentedLineRegex.Match(line);
        if (indentMatch.Success)
        {
            return new Token(TokenType.IndentedLine, indentMatch.Groups[1].Value, lineNum);
        }

        // avatar 命令
        if (trimmed.StartsWith("avatar "))
        {
            return new Token(TokenType.Avatar, trimmed[7..].Trim(), lineNum);
        }

        // emote 命令（例如：emote Exclamation）
        if (trimmed.StartsWith("emote "))
        {
            return new Token(TokenType.Emote, trimmed[6..].Trim(), lineNum);
        }

        // begin 命令
        if (trimmed.StartsWith("begin "))
        {
            return new Token(TokenType.Begin, trimmed[6..].Trim(), lineNum);
        }

        // say 命令
        if (trimmed == "say")
        {
            return new Token(TokenType.Say, "", lineNum);
        }

        // option 命令 (无箭头=下一段落)
        if (trimmed == "option")
        {
            return new Token(TokenType.Option, "", lineNum) { CanReturn = false };
        }

        // option -> 段落 或 option => 段落
        var optionMatch = OptionRegex.Match(trimmed);
        if (optionMatch.Success)
        {
            bool canReturn = optionMatch.Groups[1].Value == "=>";
            string target = optionMatch.Groups[2].Value.Trim();
            return new Token(TokenType.Option, target, lineNum) { CanReturn = canReturn };
        }

        // exhaust 命令
        if (trimmed == "exhaust")
        {
            return new Token(TokenType.Exhaust, "", lineNum);
        }

        // add_mission 命令
        if (trimmed.StartsWith("add_mission "))
        {
            return new Token(TokenType.AddMission, trimmed[12..].Trim(), lineNum);
        }

        // accomplish 命令
        if (trimmed.StartsWith("accomplish "))
        {
            return new Token(TokenType.Accomplish, trimmed[11..].Trim(), lineNum);
        }

        // complete 命令（立即完成任务）
        if (trimmed.StartsWith("complete "))
        {
            return new Token(TokenType.Complete, trimmed[9..].Trim(), lineNum);
        }

        // give_item 命令 (格式: give_item <type> [stack])
        if (trimmed.StartsWith("give_item "))
        {
            return new Token(TokenType.GiveItem, trimmed[10..].Trim(), lineNum);
        }

        // action 命令 (格式: action <name> [parameter...])
        if (trimmed.StartsWith("action "))
        {
            return new Token(TokenType.Action, trimmed[7..].Trim(), lineNum);
        }

        // jump 命令
        var jumpMatch = JumpRegex.Match(trimmed);
        if (jumpMatch.Success)
        {
            bool canReturn = jumpMatch.Groups[1].Value == "=>";
            string target = jumpMatch.Groups[2].Value.Trim();
            return new Token(TokenType.Jump, target, lineNum) { CanReturn = canReturn };
        }

        // return 命令
        if (trimmed == "return")
        {
            return new Token(TokenType.Return, "", lineNum);
        }

        // 未知
        return new Token(TokenType.Unknown, trimmed, lineNum);
    }
}
