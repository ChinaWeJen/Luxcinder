using System;
using System.Collections.Generic;

namespace Luxcinder.Functions.Features.Dialogue.Scripting;

/// <summary>
/// .luxscript2 语法解析器
/// </summary>
public class DialogueScriptParser
{
    private readonly List<Token> _tokens;
    private int _position;
    private readonly List<string> _errors = new();

    public IReadOnlyList<string> Errors => _errors;

    public DialogueScriptParser(List<Token> tokens)
    {
        _tokens = tokens;
        _position = 0;
    }

    /// <summary>
    /// 从源代码解析脚本
    /// </summary>
    public static Core.DialogueScript Parse(string source, string sourcePath = null)
    {
        var lexer = new DialogueScriptLexer(source);
        var tokens = lexer.Tokenize();
        var parser = new DialogueScriptParser(tokens);
        var script = parser.ParseScript();
        script.SourcePath = sourcePath;
        return script;
    }

    /// <summary>
    /// 解析脚本
    /// </summary>
    public Core.DialogueScript ParseScript()
    {
        var script = new Core.DialogueScript();

        while (!IsAtEnd())
        {
            var token = Current();

            switch (token.Type)
            {
                case TokenType.Avatar:
                    // 脚本级别的 avatar 是默认头像
                    script.DefaultAvatarId = token.Value;
                    Advance();
                    break;

                case TokenType.Begin:
                    script.BeginParagraph = token.Value;
                    Advance();
                    break;

                case TokenType.ParagraphStart:
                    var paragraph = ParseParagraph();
                    if (paragraph != null)
                    {
                        script.AddParagraph(paragraph);
                    }
                    break;

                case TokenType.Comment:
                case TokenType.EmptyLine:
                    Advance();
                    break;

                default:
                    _errors.Add($"Line {token.LineNumber}: Unexpected token {token.Type} at script level");
                    Advance();
                    break;
            }
        }

        return script;
    }

    /// <summary>
    /// 解析段落
    /// </summary>
    private Core.DialogueParagraph ParseParagraph()
    {
        var startToken = Current();
        var paragraph = new Core.DialogueParagraph
        {
            Name = string.IsNullOrEmpty(startToken.Value) ? null : startToken.Value
        };

        Advance(); // 跳过段落开始

        while (!IsAtEnd())
        {
            var token = Current();

            // 遇到新段落开始，结束当前段落
            if (token.Type == TokenType.ParagraphStart)
            {
                break;
            }

            switch (token.Type)
            {
                case TokenType.Avatar:
                    paragraph.AvatarId = token.Value;
                    Advance();
                    break;

                case TokenType.Emote:
                    paragraph.EmoteId = token.Value;
                    Advance();
                    break;

                case TokenType.Say:
                    Advance();
                    ParseLocalizedText(paragraph.SayText);
                    break;

                case TokenType.Option:
                    var option = new Core.DialogueOption
                    {
                        TargetParagraph = token.Value,
                        CanReturn = token.CanReturn
                    };
                    Advance();
                    ParseLocalizedText(option.Text);
                    paragraph.Options.Add(option);
                    break;

                case TokenType.Exhaust:
                    paragraph.Exhaust = true;
                    Advance();
                    break;

                case TokenType.AddMission:
                    paragraph.Actions.Add(Core.DialogueAction.AddMission(token.Value));
                    Advance();
                    break;

                case TokenType.Accomplish:
                    paragraph.Actions.Add(Core.DialogueAction.AccomplishMission(token.Value));
                    Advance();
                    break;

                case TokenType.Complete:
                    paragraph.Actions.Add(Core.DialogueAction.CompleteMission(token.Value));
                    Advance();
                    break;

                case TokenType.GiveItem:
                    // 解析 give_item <type> [stack]
                    var giveItemParts = token.Value.Split(' ', 2, System.StringSplitOptions.RemoveEmptyEntries);
                    string itemType = giveItemParts.Length > 0 ? giveItemParts[0] : "";
                    int stack = 1;
                    if (giveItemParts.Length > 1 && int.TryParse(giveItemParts[1], out int parsedStack))
                        stack = parsedStack;
                    paragraph.Actions.Add(Core.DialogueAction.GiveItem(itemType, stack));
                    Advance();
                    break;

                case TokenType.Action:
                    // 解析 action <name> [parameter...]
                    string actionRaw = token.Value ?? string.Empty;
                    string actionName = actionRaw;
                    string actionParam = string.Empty;

                    int firstSpace = actionRaw.IndexOf(' ');
                    if (firstSpace >= 0)
                    {
                        actionName = actionRaw[..firstSpace].Trim();
                        actionParam = actionRaw[(firstSpace + 1)..].TrimStart();
                    }

                    if (!string.IsNullOrWhiteSpace(actionName))
                        paragraph.Actions.Add(Core.DialogueAction.CustomAction(actionName.Trim(), actionParam));

                    Advance();
                    break;

                case TokenType.Jump:
                    if (token.CanReturn)
                        paragraph.Actions.Add(Core.DialogueAction.JumpWithReturn(token.Value));
                    else
                        paragraph.Actions.Add(Core.DialogueAction.Jump(token.Value));
                    Advance();
                    break;

                case TokenType.Return:
                    paragraph.Actions.Add(Core.DialogueAction.Return());
                    Advance();
                    break;

                case TokenType.Comment:
                case TokenType.EmptyLine:
                    Advance();
                    break;

                default:
                    _errors.Add($"Line {token.LineNumber}: Unexpected token {token.Type} in paragraph");
                    Advance();
                    break;
            }
        }

        return paragraph;
    }

    /// <summary>
    /// 解析多语言文本
    /// </summary>
    private void ParseLocalizedText(Core.LocalizedText text)
    {
        while (!IsAtEnd())
        {
            var token = Current();

            if (token.Type != TokenType.IndentedLine)
                break;

            // 解析 "langCode: content"
            string line = token.Value;
            int colonIndex = line.IndexOf(':');

            if (colonIndex > 0)
            {
                string langCode = line[..colonIndex].Trim();
                string content = line[(colonIndex + 1)..].TrimStart();
                text.Add(langCode, content);
            }

            Advance();
        }
    }

    private Token Current() => _position < _tokens.Count ? _tokens[_position] : _tokens[^1];
    private void Advance() => _position++;
    private bool IsAtEnd() => _position >= _tokens.Count || Current().Type == TokenType.EOF;
}
