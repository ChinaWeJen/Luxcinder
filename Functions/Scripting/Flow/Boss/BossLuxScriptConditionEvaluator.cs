#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Luxcinder.Functions.Scripting.LuxScript;
using Microsoft.Xna.Framework;

namespace Luxcinder.Functions.Scripting.Flow.Boss;

public sealed class BossLuxScriptConditionEvaluator : ILuxScriptConditionEvaluator
{
    private readonly IBossScriptHost _host;

    public BossLuxScriptConditionEvaluator(IBossScriptHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    public bool TryEvaluate(LuxScriptRuntimeContext ctx, string expr, out bool result, out string? error)
    {
        result = false;
        error = null;

        try
        {
            var tokens = Tokenize(expr ?? string.Empty);
            int i = 0;
            result = ParseOr(tokens, ref i, ctx);
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private bool ParseOr(List<Token> tokens, ref int i, LuxScriptRuntimeContext ctx)
    {
        bool left = ParseAnd(tokens, ref i, ctx);
        while (Match(tokens, ref i, TokenKind.Or))
        {
            bool right = ParseAnd(tokens, ref i, ctx);
            left = left || right;
        }
        return left;
    }

    private bool ParseAnd(List<Token> tokens, ref int i, LuxScriptRuntimeContext ctx)
    {
        bool left = ParseUnary(tokens, ref i, ctx);
        while (Match(tokens, ref i, TokenKind.And))
        {
            bool right = ParseUnary(tokens, ref i, ctx);
            left = left && right;
        }
        return left;
    }

    private bool ParseUnary(List<Token> tokens, ref int i, LuxScriptRuntimeContext ctx)
    {
        if (Match(tokens, ref i, TokenKind.Not))
            return !ParseUnary(tokens, ref i, ctx);
        return ParseComparison(tokens, ref i, ctx);
    }

    private bool ParseComparison(List<Token> tokens, ref int i, LuxScriptRuntimeContext ctx)
    {
        Value left = ParseValue(tokens, ref i, ctx);

        if (Peek(tokens, i).Kind is TokenKind.Lt or TokenKind.Le or TokenKind.Gt or TokenKind.Ge or TokenKind.Eq or TokenKind.Ne)
        {
            TokenKind op = tokens[i++].Kind;
            Value right = ParseValue(tokens, ref i, ctx);
            return Compare(left, op, right);
        }

        if (left.Kind == ValueKind.Bool)
            return left.Bool;
        if (left.Kind == ValueKind.Number)
            return Math.Abs(left.Number) > 0.000001;
        if (left.Kind == ValueKind.String)
            return !string.IsNullOrEmpty(left.String);
        return false;
    }

    private Value ParseValue(List<Token> tokens, ref int i, LuxScriptRuntimeContext ctx)
    {
        Token t = Peek(tokens, i);

        if (Match(tokens, ref i, TokenKind.LParen))
        {
            bool v = ParseOr(tokens, ref i, ctx);
            Expect(tokens, ref i, TokenKind.RParen);
            return Value.FromBool(v);
        }

        if (Match(tokens, ref i, TokenKind.String, out Token str))
            return Value.FromString(str.Text);

        if (Match(tokens, ref i, TokenKind.Ident, out Token id))
        {
            if (double.TryParse(id.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n))
                return Value.FromNumber(n);
            return ResolveIdent(ctx, id.Text);
        }

        throw new FormatException($"Unexpected token: {t.Kind} '{t.Text}'");
    }

    private Value ResolveIdent(LuxScriptRuntimeContext ctx, string ident)
    {
        string k = (ident ?? string.Empty).Trim();
        if (k.Length == 0)
            return Value.None;

        if (k.Equals("true", StringComparison.OrdinalIgnoreCase))
            return Value.FromBool(true);
        if (k.Equals("false", StringComparison.OrdinalIgnoreCase))
            return Value.FromBool(false);

        if (k.Equals("boss.hpPct", StringComparison.OrdinalIgnoreCase))
        {
            int max = Math.Max(1, _host.Npc.lifeMax);
            return Value.FromNumber(_host.Npc.life / (double)max);
        }

        if (k.Equals("boss.hp", StringComparison.OrdinalIgnoreCase))
            return Value.FromNumber(_host.Npc.life);
        if (k.Equals("boss.hpMax", StringComparison.OrdinalIgnoreCase))
            return Value.FromNumber(_host.Npc.lifeMax);

        if (k.Equals("boss.distanceToPlayer", StringComparison.OrdinalIgnoreCase) ||
            k.Equals("boss.distanceToPlayerPx", StringComparison.OrdinalIgnoreCase))
        {
            float dist = Vector2.Distance(_host.Npc.Center, _host.TargetPlayer.Center);
            return Value.FromNumber(dist);
        }

        if (k.Equals("boss.distanceToPlayerTiles", StringComparison.OrdinalIgnoreCase))
        {
            float dist = Vector2.Distance(_host.Npc.Center, _host.TargetPlayer.Center) / 16f;
            return Value.FromNumber(dist);
        }

        if (k.Equals("boss.inAttackRange", StringComparison.OrdinalIgnoreCase) ||
            k.Equals("boss.inRange", StringComparison.OrdinalIgnoreCase))
            return Value.FromBool(_host.IsPlayerInAttackRange);

        if (k.Equals("boss.outOfAttackRange", StringComparison.OrdinalIgnoreCase) ||
            k.Equals("boss.outOfRange", StringComparison.OrdinalIgnoreCase))
            return Value.FromBool(_host.IsPlayerOutOfAttackRange);

        if (k.Equals("boss.outOfAttackRangeTicks", StringComparison.OrdinalIgnoreCase) ||
            k.Equals("boss.outOfRangeTicks", StringComparison.OrdinalIgnoreCase))
            return Value.FromNumber(_host.OutOfAttackRangeTicks);

        if (k.Equals("boss.phase", StringComparison.OrdinalIgnoreCase))
            return Value.FromString(_host.PhaseId ?? string.Empty);

        if (k.Equals("boss.busy", StringComparison.OrdinalIgnoreCase))
            return Value.FromBool(_host.IsBusy);

        if (k.Equals("boss.busySkill", StringComparison.OrdinalIgnoreCase) ||
            k.Equals("boss.skill", StringComparison.OrdinalIgnoreCase))
            return Value.FromString(_host.BusySkillId ?? string.Empty);

        const string varsPrefix = "vars.";
        if (k.StartsWith(varsPrefix, StringComparison.OrdinalIgnoreCase))       
        {
            string key = k[varsPrefix.Length..];
            if (ctx.Context.Vars.TryGetValue(key, out object? v))
            {
                if (v is bool b)
                    return Value.FromBool(b);
                if (v is int iv)
                    return Value.FromNumber(iv);
                if (v is float fv)
                    return Value.FromNumber(fv);
                if (v is double dv)
                    return Value.FromNumber(dv);
                return Value.FromString(Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty);
            }
        }

        return Value.None;
    }

    private static bool Compare(Value left, TokenKind op, Value right)
    {
        if (left.Kind == ValueKind.String || right.Kind == ValueKind.String)
        {
            string a = left.AsString();
            string b = right.AsString();
            return op switch
            {
                TokenKind.Eq => string.Equals(a, b, StringComparison.OrdinalIgnoreCase),
                TokenKind.Ne => !string.Equals(a, b, StringComparison.OrdinalIgnoreCase),
                _ => false,
            };
        }

        double aN = left.AsNumber();
        double bN = right.AsNumber();
        return op switch
        {
            TokenKind.Lt => aN < bN,
            TokenKind.Le => aN <= bN,
            TokenKind.Gt => aN > bN,
            TokenKind.Ge => aN >= bN,
            TokenKind.Eq => Math.Abs(aN - bN) < 0.000001,
            TokenKind.Ne => Math.Abs(aN - bN) >= 0.000001,
            _ => false,
        };
    }

    private static Token Peek(List<Token> tokens, int i) => i >= 0 && i < tokens.Count ? tokens[i] : new Token(TokenKind.Eof, string.Empty);

    private static bool Match(List<Token> tokens, ref int i, TokenKind kind) => Match(tokens, ref i, kind, out _);

    private static bool Match(List<Token> tokens, ref int i, TokenKind kind, out Token token)
    {
        token = default;
        if (i < 0 || i >= tokens.Count)
            return false;
        if (tokens[i].Kind != kind)
            return false;
        token = tokens[i];
        i++;
        return true;
    }

    private static void Expect(List<Token> tokens, ref int i, TokenKind kind)
    {
        if (!Match(tokens, ref i, kind, out _))
            throw new FormatException($"Expected token: {kind}");
    }

    private static List<Token> Tokenize(string expr)
    {
        var tokens = new List<Token>();
        int i = 0;
        while (i < expr.Length)
        {
            char c = expr[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            static int SkipWs(string s, int idx)
            {
                while (idx < s.Length && char.IsWhiteSpace(s[idx]))
                    idx++;
                return idx;
            }

            bool TryMatchOp2(char second, TokenKind kind)
            {
                int j = SkipWs(expr, i + 1);
                if (j < expr.Length && expr[j] == second)
                {
                    tokens.Add(new Token(kind, $"{c}{second}"));
                    i = j + 1;
                    return true;
                }
                return false;
            }

            if (c == '"')
            {
                i++;
                var sb = new System.Text.StringBuilder();
                bool escaped = false;
                while (i < expr.Length)
                {
                    char ch = expr[i++];
                    if (escaped)
                    {
                        escaped = false;
                        sb.Append(ch switch
                        {
                            'n' => '\n',
                            't' => '\t',
                            'r' => '\r',
                            '"' => '"',
                            '\\' => '\\',
                            _ => ch,
                        });
                        continue;
                    }
                    if (ch == '\\')
                    {
                        escaped = true;
                        continue;
                    }
                    if (ch == '"')
                        break;
                    sb.Append(ch);
                }
                tokens.Add(new Token(TokenKind.String, sb.ToString()));
                continue;
            }

            // LuxScriptParser 的 ReadRawUntilBlockStart / ReadRawUntilSemicolon 会把符号 token 用空格连接：
            // 例如 >= 会变成 "> ="，&& 会变成 "& &"。这里需要允许中间有空白。
            if (c == '&' && TryMatchOp2('&', TokenKind.And))
                continue;
            if (c == '|' && TryMatchOp2('|', TokenKind.Or))
                continue;
            if (c == '=' && TryMatchOp2('=', TokenKind.Eq))
                continue;
            if (c == '!' && TryMatchOp2('=', TokenKind.Ne))
                continue;
            if (c == '<' && TryMatchOp2('=', TokenKind.Le))
                continue;
            if (c == '>' && TryMatchOp2('=', TokenKind.Ge))
                continue;

            switch (c)
            {
                case '!':
                    tokens.Add(new Token(TokenKind.Not, "!"));
                    i++;
                    continue;
                case '<':
                    tokens.Add(new Token(TokenKind.Lt, "<"));
                    i++;
                    continue;
                case '>':
                    tokens.Add(new Token(TokenKind.Gt, ">"));
                    i++;
                    continue;
                case '(':
                    tokens.Add(new Token(TokenKind.LParen, "("));
                    i++;
                    continue;
                case ')':
                    tokens.Add(new Token(TokenKind.RParen, ")"));
                    i++;
                    continue;
            }

            int start = i;
            while (i < expr.Length)
            {
                c = expr[i];
                if (char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-')
                {
                    i++;
                    continue;
                }
                break;
            }
            if (i == start)
                throw new FormatException($"Unexpected character: '{expr[i]}'");

            tokens.Add(new Token(TokenKind.Ident, expr[start..i]));
        }

        tokens.Add(new Token(TokenKind.Eof, string.Empty));
        return tokens;
    }

    private enum TokenKind
    {
        Eof = 0,
        Ident = 1,
        String = 2,
        And = 3,
        Or = 4,
        Not = 5,
        LParen = 6,
        RParen = 7,
        Lt = 8,
        Le = 9,
        Gt = 10,
        Ge = 11,
        Eq = 12,
        Ne = 13,
    }

    private readonly record struct Token(TokenKind Kind, string Text);

    private enum ValueKind
    {
        None = 0,
        Bool = 1,
        Number = 2,
        String = 3,
    }

    private readonly record struct Value(ValueKind Kind, bool Bool, double Number, string? String)
    {
        public static Value None => new(ValueKind.None, false, 0, null);
        public static Value FromBool(bool v) => new(ValueKind.Bool, v, v ? 1 : 0, null);
        public static Value FromNumber(double v) => new(ValueKind.Number, false, v, null);
        public static Value FromString(string v) => new(ValueKind.String, false, 0, v ?? string.Empty);

        public double AsNumber()
        {
            if (Kind == ValueKind.Number)
                return Number;
            if (Kind == ValueKind.Bool)
                return Bool ? 1 : 0;
            if (Kind == ValueKind.String && double.TryParse(String ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out double n))
                return n;
            return 0;
        }

        public string AsString()
        {
            if (Kind == ValueKind.String)
                return String ?? string.Empty;
            if (Kind == ValueKind.Bool)
                return Bool ? "true" : "false";
            if (Kind == ValueKind.Number)
                return Number.ToString(CultureInfo.InvariantCulture);
            return string.Empty;
        }
    }
}
