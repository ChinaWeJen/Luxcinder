#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Luxcinder.Functions.Scripting.LuxScript;

public static class LuxScriptParser
{
    private const char EscapedDollar = '\uE000';

    public static LuxScriptScript Parse(string sourceName, string text)
    {
        if (text == null)
            throw new ArgumentNullException(nameof(text));

        var lexer = new Lexer(sourceName, text);
        var p = new Parser(lexer);
        return p.ParseScript();
    }

    private sealed class Parser
    {
        private readonly Lexer _lexer;
        private Token _t;

        public Parser(Lexer lexer)
        {
            _lexer = lexer;
            _t = _lexer.Next();
        }

        public LuxScriptScript ParseScript()
        {
            var entries = new Dictionary<string, LuxScriptEntry>(StringComparer.OrdinalIgnoreCase);

            while (_t.Kind != TokenKind.Eof)
            {
                SkipTrivia();
                if (_t.Kind == TokenKind.Eof)
                    break;

                if (IsKeyword("entry"))
                {
                    LuxScriptEntry e = ParseEntry();
                    entries[e.Name] = e;
                    continue;
                }

                if (_t.Kind == TokenKind.Identifier && !string.IsNullOrWhiteSpace(_t.Text))
                {
                    string name = _t.Text;
                    Next();
                    LuxScriptBlock body = ParseBlock();
                    entries[name] = new LuxScriptEntry(name, body);
                    continue;
                }

                throw ErrorHere($"顶层仅允许 trigger 块或 entry，遇到：{_t.Text}");
            }

            if (entries.Count == 0)
                throw ErrorHere("脚本没有任何 trigger 块（或 entry）。");

            return new LuxScriptScript(_lexer.SourceName, entries);
        }

        private LuxScriptEntry ParseEntry()
        {
            ExpectKeyword("entry");

            string name = "start";
            SkipTrivia();
            if (_t.Kind == TokenKind.Identifier && !IsSymbol("{"))
            {
                name = _t.Text;
                Next();
            }

            LuxScriptBlock body = ParseBlock();
            return new LuxScriptEntry(name, body);
        }

        private LuxScriptBlock ParseBlock()
        {
            ExpectSymbol("{");
            var stmts = new List<LuxScriptStmt>();
            while (!IsSymbol("}"))
            {
                SkipTrivia();
                if (IsSymbol("}"))
                    break;

                stmts.Add(ParseStmt());
            }
            ExpectSymbol("}");
            return new LuxScriptBlock(stmts);
        }

        private LuxScriptStmt ParseStmt()
        {
            SkipTrivia();
            int line = _t.Line;

            if (IsKeyword("say"))
                return ParseSay();

            if (IsKeyword("if"))
                return ParseIf();

            if (IsKeyword("loop"))
                return ParseLoop();

            if (IsKeyword("choose"))
                return ParseChoose();

            if (IsKeyword("return"))
                return ParseSimple("return", l => new LuxScriptReturnStmt(l));

            if (IsKeyword("break"))
                return ParseSimple("break", l => new LuxScriptBreakStmt(l));

            if (IsKeyword("continue"))
                return ParseSimple("continue", l => new LuxScriptContinueStmt(l));

            if (IsKeyword("goto"))
                return ParseGoto();

            if (IsKeyword("wait"))
                return ParseWait();

            if (IsKeyword("cancel"))
                return ParseCancel();

            if (IsKeyword("defer"))
                return ParseDefer();

            if (_t.Kind == TokenKind.Identifier)
                return ParseAction();

            throw ErrorHere($"未知语句：{_t.Text}");
        }

        private LuxScriptStmt ParseSimple(string keyword, Func<int, LuxScriptStmt> factory)
        {
            int line = _t.Line;
            ExpectKeyword(keyword);
            ExpectSymbol(";");
            return factory(line);
        }

        private LuxScriptSayStmt ParseSay()
        {
            int line = _t.Line;
            ExpectKeyword("say");

            string? textId = null;
            if (IsSymbol("["))
                textId = ParseBracketId();

            LuxScriptLocRichText content = ParseLocRichText();
            ExpectSymbol(";");
            return new LuxScriptSayStmt(line, textId, content);
        }

        private LuxScriptIfStmt ParseIf()
        {
            int line = _t.Line;
            ExpectKeyword("if");

            string cond = ReadRawUntilBlockStart();
            LuxScriptBlock thenBlock = ParseBlock();

            LuxScriptBlock? elseBlock = null;
            SkipTrivia();
            if (IsKeyword("else"))
            {
                Next();
                SkipTrivia();
                if (IsKeyword("if"))
                {
                    LuxScriptIfStmt elseIf = ParseIf();
                    elseBlock = new LuxScriptBlock(new LuxScriptStmt[] { elseIf });
                }
                else
                {
                    elseBlock = ParseBlock();
                }
            }

            return new LuxScriptIfStmt(line, cond, thenBlock, elseBlock);
        }

        private LuxScriptLoopStmt ParseLoop()
        {
            int line = _t.Line;
            ExpectKeyword("loop");
            LuxScriptBlock body = ParseBlock();
            return new LuxScriptLoopStmt(line, body);
        }

        private LuxScriptChooseStmt ParseChoose()
        {
            int line = _t.Line;
            ExpectKeyword("choose");

            ExpectSymbol("{");
            var options = new List<LuxScriptChoiceOption>();
            while (!IsSymbol("}"))
            {
                SkipTrivia();
                if (IsSymbol("}"))
                    break;

                options.Add(ParseOption());
            }
            ExpectSymbol("}");

            if (options.Count == 0)
                throw ErrorAt(line, 1, "choose 内必须至少有一个 option。");

            return new LuxScriptChooseStmt(line, options);
        }

        private LuxScriptChoiceOption ParseOption()
        {
            int line = _t.Line;
            ExpectKeyword("option");

            string? optId = null;
            if (IsSymbol("["))
                optId = ParseBracketId();

            LuxScriptLocRichText label = ParseLocRichText();
            LuxScriptBlock body = ParseBlock();

            bool isAutoId = false;
            if (string.IsNullOrWhiteSpace(optId))
            {
                optId = LuxScriptIds.AutoIdFromContent(
                    "option",
                    label.Default ?? label.ByLocale?.Values.FirstOrDefault() ?? string.Empty
                );
                isAutoId = true;
            }

            return new LuxScriptChoiceOption(line, optId!, isAutoId, label, body);
        }

        private LuxScriptCancelStmt ParseCancel()
        {
            int line = _t.Line;
            ExpectKeyword("cancel");
            LuxScriptBlock handler = ParseBlock();
            return new LuxScriptCancelStmt(line, handler);
        }

        private LuxScriptDeferStmt ParseDefer()
        {
            int line = _t.Line;
            ExpectKeyword("defer");
            LuxScriptBlock handler = ParseBlock();
            return new LuxScriptDeferStmt(line, handler);
        }

        private LuxScriptActionStmt ParseAction()
        {
            int line = _t.Line;
            string name = _t.Text;
            Next();

            var args = new List<LuxScriptArg>();
            SkipTrivia();

            if (IsSymbol("("))
            {
                Next(); // (
                SkipTrivia();
                if (!IsSymbol(")"))
                {
                    while (true)
                    {
                        SkipTrivia();
                        args.Add(ParseSimpleArg());
                        SkipTrivia();
                        if (IsSymbol(","))
                        {
                            Next();
                            continue;
                        }
                        break;
                    }
                }
                ExpectSymbol(")");
                ExpectSymbol(";");
                return new LuxScriptActionStmt(line, name, args);
            }

            if (_t.Kind == TokenKind.String || _t.Kind == TokenKind.Identifier)
            {
                args.Add(ParseSimpleArg());
            }

            ExpectSymbol(";");
            return new LuxScriptActionStmt(line, name, args);
        }

        private LuxScriptGotoStmt ParseGoto()
        {
            int line = _t.Line;
            ExpectKeyword("goto");

            SkipTrivia();
            if (_t.Kind != TokenKind.Identifier || string.IsNullOrWhiteSpace(_t.Text))
                throw ErrorHere("goto 目标必须是入口名（标识符）。");

            string target = _t.Text.Trim();
            Next();

            ExpectSymbol(";");
            return new LuxScriptGotoStmt(line, target);
        }

        private LuxScriptStmt ParseWait()
        {
            int line = _t.Line;
            ExpectKeyword("wait");

            SkipTrivia();

            if (IsKeyword("until"))
            {
                Next(); // until
                string cond = ReadRawUntilSemicolon();
                ExpectSymbol(";");
                return new LuxScriptWaitUntilStmt(line, cond);
            }

            string raw;
            if (IsSymbol("("))
            {
                Next(); // (
                SkipTrivia();
                raw = ParseSimpleArg().Text;
                SkipTrivia();
                ExpectSymbol(")");
            }
            else
            {
                raw = ParseSimpleArg().Text;
            }

            if (!int.TryParse(raw, out int ticks) || ticks < 0)
                throw ErrorAt(line, 1, $"wait 参数必须是非负整数 tick，遇到：{raw}");

            ExpectSymbol(";");
            return new LuxScriptWaitStmt(line, ticks);
        }

        private LuxScriptArg ParseSimpleArg()
        {
            if (_t.Kind == TokenKind.String)
            {
                string v = _t.StringValue ?? string.Empty;
                Next();
                return LuxScriptArg.Str(v);
            }
            if (_t.Kind == TokenKind.Identifier)
            {
                string v = _t.Text;
                Next();
                return LuxScriptArg.Ident(v);
            }
            throw ErrorHere("动作参数仅支持字符串或标识符。");
        }

        private LuxScriptLocRichText ParseLocRichText()
        {
            SkipTrivia();
            if (_t.Kind == TokenKind.String)
            {
                string s = _t.StringValue ?? string.Empty;
                Next();
                return LuxScriptLocRichText.FromDefault(s);
            }

            if (IsSymbol("{"))
                throw ErrorHere("脚本内多语言块已废弃：请在脚本中只写基准语言文本。");

            throw ErrorHere("期望 RichText（字符串）。");
        }

        private string ParseBracketId()
        {
            ExpectSymbol("[");
            var sb = new StringBuilder();
            while (!IsSymbol("]"))
            {
                if (_t.Kind == TokenKind.Eof)
                    throw ErrorHere("未闭合的 [id]。");

                sb.Append(_t.Kind == TokenKind.String ? _t.StringValue : _t.Text);
                Next();
            }
            ExpectSymbol("]");
            return sb.ToString().Trim();
        }

        private string ReadRawUntilBlockStart()
        {
            SkipTrivia();
            var parts = new List<string>();
            while (!IsSymbol("{"))
            {
                if (_t.Kind == TokenKind.Eof)
                    throw ErrorHere("if 条件后缺少 { ... }。");

                if (_t.Kind == TokenKind.String)
                    parts.Add($"\"{EscapeForCondition(_t.StringValue ?? string.Empty)}\"");
                else
                    parts.Add(_t.Text);

                Next();
            }
            return string.Join(" ", parts).Trim();
        }

        private string ReadRawUntilSemicolon()
        {
            SkipTrivia();
            var parts = new List<string>();
            while (!IsSymbol(";"))
            {
                if (_t.Kind == TokenKind.Eof)
                    throw ErrorHere("wait until 条件后缺少 ';'。");

                if (_t.Kind == TokenKind.String)
                    parts.Add($"\"{EscapeForCondition(_t.StringValue ?? string.Empty)}\"");
                else
                    parts.Add(_t.Text);

                Next();
            }

            return string.Join(" ", parts).Trim();
        }

        private static string EscapeForCondition(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

        private void SkipTrivia()
        {
            while (_t.Kind == TokenKind.Trivia)
                _t = _lexer.Next();
        }

        private bool IsKeyword(string k)
        {
            SkipTrivia();
            return _t.Kind == TokenKind.Identifier && _t.Text.Equals(k, StringComparison.OrdinalIgnoreCase);
        }

        private void ExpectKeyword(string k)
        {
            SkipTrivia();
            if (!IsKeyword(k))
                throw ErrorHere($"期望关键字 {k}。");
            Next();
        }

        private bool IsSymbol(string s)
        {
            SkipTrivia();
            return _t.Kind == TokenKind.Symbol && _t.Text == s;
        }

        private void ExpectSymbol(string s)
        {
            SkipTrivia();
            if (!IsSymbol(s))
                throw ErrorHere($"期望符号 {s}。");
            Next();
        }

        private void Next() => _t = _lexer.Next();

        private FormatException ErrorHere(string message) => new($"{_lexer.SourceName}:{_t.Line}:{_t.Col} {message}");

        private FormatException ErrorAt(int line, int col, string message) => new($"{_lexer.SourceName}:{line}:{col} {message}");
    }

    private enum TokenKind
    {
        Trivia = 0,
        Identifier = 1,
        String = 2,
        Symbol = 3,
        Eof = 4,
    }

    private readonly record struct Token(TokenKind Kind, string Text, int Line, int Col, string? StringValue = null);

    private sealed class Lexer
    {
        private readonly string _text;
        private int _i;
        private int _line = 1;
        private int _col = 1;

        public Lexer(string sourceName, string text)
        {
            SourceName = sourceName ?? "<script>";
            _text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        public string SourceName { get; }

        public Token Next()
        {
            if (_i >= _text.Length)
                return new Token(TokenKind.Eof, string.Empty, _line, _col);

            char c = _text[_i];

            if (char.IsWhiteSpace(c))
            {
                int line = _line;
                int col = _col;
                while (_i < _text.Length)
                {
                    c = _text[_i];
                    if (!char.IsWhiteSpace(c))
                        break;
                    Advance(c);
                }
                return new Token(TokenKind.Trivia, " ", line, col);
            }

            if (c == '#')
            {
                int line = _line;
                int col = _col;
                while (_i < _text.Length && _text[_i] != '\n')
                    Advance(_text[_i]);
                return new Token(TokenKind.Trivia, "#", line, col);
            }

            if (c == '"')
            {
                int line = _line;
                int col = _col;
                Advance('"');
                var sb = new StringBuilder();
                bool escaped = false;
                while (_i < _text.Length)
                {
                    c = _text[_i];
                    Advance(c);
                    if (escaped)
                    {
                        escaped = false;
                        sb.Append(c switch
                        {
                            'n' => '\n',
                            't' => '\t',
                            'r' => '\r',
                            '"' => '"',
                            '\\' => '\\',
                            '$' => EscapedDollar,
                            _ => c,
                        });
                        continue;
                    }
                    if (c == '\\')
                    {
                        escaped = true;
                        continue;
                    }
                    if (c == '"')
                        break;
                    sb.Append(c);
                }

                return new Token(TokenKind.String, "\"\"", line, col, sb.ToString());
            }

            if (IsSymbolChar(c))
            {
                int line = _line;
                int col = _col;
                Advance(c);
                return new Token(TokenKind.Symbol, c.ToString(), line, col);
            }

            {
                int line = _line;
                int col = _col;
                int start = _i;
                while (_i < _text.Length)
                {
                    c = _text[_i];
                    if (char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == ':' || c == '-' || c == '@')
                    {
                        Advance(c);
                        continue;
                    }
                    break;
                }
                string id = _text[start.._i];
                return new Token(TokenKind.Identifier, id, line, col);
            }
        }

        private static bool IsSymbolChar(char c) => c is '{' or '}' or '(' or ')' or '[' or ']' or ';' or ',' or '!' or '&' or '|' or '=' or '<' or '>';

        private void Advance(char c)
        {
            _i++;
            if (c == '\n')
            {
                _line++;
                _col = 1;
            }
            else
            {
                _col++;
            }
        }
    }
}
