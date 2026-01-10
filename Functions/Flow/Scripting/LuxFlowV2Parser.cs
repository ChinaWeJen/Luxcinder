#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Luxcinder.Functions.Flow.Scripting;

public static class LuxFlowV2Parser
{
    private const char EscapedDollar = '\uE000';

    public static LuxFlowV2Script Parse(string sourceName, string text)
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

        public LuxFlowV2Script ParseScript()
        {
            var entries = new Dictionary<string, LuxFlowV2Entry>(StringComparer.OrdinalIgnoreCase);

            while (_t.Kind != TokenKind.Eof)
            {
                SkipTrivia();
                if (_t.Kind == TokenKind.Eof)
                    break;

                if (IsKeyword("entry"))
                {
                    LuxFlowV2Entry e = ParseEntry();
                    entries[e.Name] = e;
                    continue;
                }

                throw ErrorHere($"顶层仅允许 entry，遇到：{_t.Text}");
            }

            if (entries.Count == 0)
                throw ErrorHere("脚本没有任何 entry。");

            return new LuxFlowV2Script(_lexer.SourceName, entries);
        }

        private LuxFlowV2Entry ParseEntry()
        {
            int line = _t.Line;
            ExpectKeyword("entry");

            // entry { ... }  or entry name { ... }
            string name = "start";
            if (_t.Kind == TokenKind.Identifier && _t.Text != "{")
            {
                // If next token is '{', this identifier belongs to name.
                // However, we must distinguish "entry {": lexer returns Symbol for '{'.
                if (_t.Kind == TokenKind.Identifier && !IsSymbol("{"))
                {
                    name = _t.Text;
                    Next();
                }
            }

            LuxFlowV2Block body = ParseBlock();
            return new LuxFlowV2Entry(name, body);
        }

        private LuxFlowV2Block ParseBlock()
        {
            ExpectSymbol("{");
            var stmts = new List<LuxFlowV2Stmt>();
            while (!IsSymbol("}"))
            {
                SkipTrivia();
                if (IsSymbol("}"))
                    break;

                stmts.Add(ParseStmt());
            }
            ExpectSymbol("}");
            return new LuxFlowV2Block(stmts);
        }

        private LuxFlowV2Stmt ParseStmt()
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
                return ParseSimple("return", l => new LuxFlowV2ReturnStmt(l));

            if (IsKeyword("break"))
                return ParseSimple("break", l => new LuxFlowV2BreakStmt(l));

            if (IsKeyword("continue"))
                return ParseSimple("continue", l => new LuxFlowV2ContinueStmt(l));

            if (IsKeyword("cancel"))
                return ParseCancel();

            if (IsKeyword("defer"))
                return ParseDefer();

            if (_t.Kind == TokenKind.Identifier)
                return ParseAction();

            throw ErrorHere($"未知语句：{_t.Text}");
        }

        private LuxFlowV2Stmt ParseSimple(string keyword, Func<int, LuxFlowV2Stmt> factory)
        {
            int line = _t.Line;
            ExpectKeyword(keyword);
            ExpectSymbol(";");
            return factory(line);
        }

        private LuxFlowV2SayStmt ParseSay()
        {
            int line = _t.Line;
            ExpectKeyword("say");

            string? textId = null;
            if (IsSymbol("["))
            {
                textId = ParseBracketId();
            }

            LuxFlowV2LocRichText content = ParseLocRichText();
            ExpectSymbol(";");
            return new LuxFlowV2SayStmt(line, textId, content);
        }

        private LuxFlowV2IfStmt ParseIf()
        {
            int line = _t.Line;
            ExpectKeyword("if");

            string cond = ReadRawUntilBlockStart();
            LuxFlowV2Block thenBlock = ParseBlock();

            LuxFlowV2Block? elseBlock = null;
            SkipTrivia();
            if (IsKeyword("else"))
            {
                Next();
                elseBlock = ParseBlock();
            }

            return new LuxFlowV2IfStmt(line, cond, thenBlock, elseBlock);
        }

        private LuxFlowV2LoopStmt ParseLoop()
        {
            int line = _t.Line;
            ExpectKeyword("loop");
            LuxFlowV2Block body = ParseBlock();
            return new LuxFlowV2LoopStmt(line, body);
        }

        private LuxFlowV2ChooseStmt ParseChoose()
        {
            int line = _t.Line;
            ExpectKeyword("choose");

            ExpectSymbol("{");
            var options = new List<LuxFlowV2ChoiceOption>();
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

            return new LuxFlowV2ChooseStmt(line, options);
        }

        private LuxFlowV2ChoiceOption ParseOption()
        {
            int line = _t.Line;
            ExpectKeyword("option");

            string? optId = null;
            if (IsSymbol("["))
                optId = ParseBracketId();

            LuxFlowV2LocRichText label = ParseLocRichText();
            LuxFlowV2Block body = ParseBlock();

            bool isAutoId = false;
            if (string.IsNullOrWhiteSpace(optId))
            {
                optId = LuxFlowV2RichText.AutoIdFromContent(
                    "option",
                    label.Default ?? label.ByLocale?.Values.FirstOrDefault() ?? string.Empty
                );
                isAutoId = true;
            }

            return new LuxFlowV2ChoiceOption(line, optId, isAutoId, label, body);
        }

        private LuxFlowV2CancelStmt ParseCancel()
        {
            int line = _t.Line;
            ExpectKeyword("cancel");
            LuxFlowV2Block handler = ParseBlock();
            return new LuxFlowV2CancelStmt(line, handler);
        }

        private LuxFlowV2DeferStmt ParseDefer()
        {
            int line = _t.Line;
            ExpectKeyword("defer");
            LuxFlowV2Block handler = ParseBlock();
            return new LuxFlowV2DeferStmt(line, handler);
        }

        private LuxFlowV2ActionStmt ParseAction()
        {
            int line = _t.Line;
            string name = _t.Text;
            Next();

            var args = new List<string>();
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
                return new LuxFlowV2ActionStmt(line, name, args);
            }

            // 1-arg sugar: name "x";
            if (_t.Kind == TokenKind.String || _t.Kind == TokenKind.Identifier)
            {
                args.Add(ParseSimpleArg());
            }

            ExpectSymbol(";");
            return new LuxFlowV2ActionStmt(line, name, args);
        }

        private string ParseSimpleArg()
        {
            if (_t.Kind == TokenKind.String)
            {
                string v = _t.StringValue ?? string.Empty;
                Next();
                return v;
            }
            if (_t.Kind == TokenKind.Identifier)
            {
                string v = _t.Text;
                Next();
                return v;
            }
            throw ErrorHere("动作参数仅支持字符串或标识符。");
        }

        private LuxFlowV2LocRichText ParseLocRichText()
        {
            SkipTrivia();
            if (_t.Kind == TokenKind.String)
            {
                string s = _t.StringValue ?? string.Empty;
                Next();
                return LuxFlowV2LocRichText.FromDefault(s);
            }

            if (!IsSymbol("{"))
                throw ErrorHere("期望 RichText（字符串或 { ... } 多语言块）。");

            int line = _t.Line;
            ExpectSymbol("{");

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string? @default = null;

            while (!IsSymbol("}"))
            {
                SkipTrivia();
                if (IsSymbol("}"))
                    break;

                if (_t.Kind == TokenKind.String)
                {
                    // Shorthand: { "xxx"; }
                    string s = _t.StringValue ?? string.Empty;
                    Next();
                    ExpectSymbol(";");
                    @default ??= s;
                    continue;
                }

                if (_t.Kind != TokenKind.Identifier)
                    throw ErrorHere("多语言块格式应为：<locale> \"...\"; 或 \"...\";");

                string locale = _t.Text;
                Next();
                if (_t.Kind != TokenKind.String)
                    throw ErrorHere("多语言块项缺少字符串。");
                string value = _t.StringValue ?? string.Empty;
                Next();
                ExpectSymbol(";");

                map[locale] = value;
                @default ??= value;
            }

            ExpectSymbol("}");

            return LuxFlowV2LocRichText.FromMap(map, @default);
        }

        private string ParseBracketId()
        {
            ExpectSymbol("[");
            var sb = new StringBuilder();
            while (!IsSymbol("]"))
            {
                if (_t.Kind == TokenKind.Eof)
                    throw ErrorHere("未闭合的 [id]。");

                // Inside [ ... ] we allow raw token texts without whitespace.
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
                {
                    parts.Add($"\"{EscapeForCondition(_t.StringValue ?? string.Empty)}\"");
                }
                else
                {
                    parts.Add(_t.Text);
                }
                Next();
            }
            return string.Join(" ", parts).Trim();
        }

        private static string EscapeForCondition(string s) =>
            s.Replace("\\", "\\\\").Replace("\"", "\\\"");

        private void SkipTrivia()
        {
            while (_t.Kind == TokenKind.Trivia)
                _t = _lexer.Next();
        }

        private bool IsKeyword(string k) =>
            _t.Kind == TokenKind.Identifier && _t.Text.Equals(k, StringComparison.OrdinalIgnoreCase);

        private void ExpectKeyword(string k)
        {
            if (!IsKeyword(k))
                throw ErrorHere($"期望关键字 {k}。");
            Next();
        }

        private bool IsSymbol(string s) =>
            _t.Kind == TokenKind.Symbol && _t.Text == s;

        private void ExpectSymbol(string s)
        {
            if (!IsSymbol(s))
                throw ErrorHere($"期望符号 {s}。");
            Next();
        }

        private void Next() => _t = _lexer.Next();

        private FormatException ErrorHere(string message) =>
            new($"{_lexer.SourceName}:{_t.Line}:{_t.Col} {message}");

        private FormatException ErrorAt(int line, int col, string message) =>
            new($"{_lexer.SourceName}:{line}:{col} {message}");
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

            // whitespace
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

            // comment
            if (c == '#')
            {
                int line = _line;
                int col = _col;
                while (_i < _text.Length && _text[_i] != '\n')
                    Advance(_text[_i]);
                return new Token(TokenKind.Trivia, "#", line, col);
            }

            // string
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

            // symbols
            if (IsSymbolChar(c))
            {
                int line = _line;
                int col = _col;
                Advance(c);
                return new Token(TokenKind.Symbol, c.ToString(), line, col);
            }

            // identifier (allow dot for names like ui.missionAcceptance)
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

        private static bool IsSymbolChar(char c) =>
            c is '{' or '}' or '(' or ')' or '[' or ']' or ';' or ',' or '!' or '&' or '|' or '=';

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
