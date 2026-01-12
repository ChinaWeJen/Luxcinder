#nullable enable
using System;
using System.Collections.Generic;
using Luxcinder.Functions.MissionSystem;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat.Scripting;

public sealed class DialogueCondition
{
    private readonly List<List<Term>> _orGroups;

    private DialogueCondition(List<List<Term>> orGroups)
    {
        _orGroups = orGroups;
    }

    public bool Evaluate(DialogueScriptContext ctx)
    {
        foreach (List<Term> andGroup in _orGroups)
        {
            bool andOk = true;
            foreach (Term term in andGroup)
            {
                bool termOk = term.Eval(ctx);
                if (!termOk)
                {
                    andOk = false;
                    break;
                }
            }
            if (andOk)
                return true;
        }
        return false;
    }

    public static DialogueCondition Parse(string expr)
    {
        if (string.IsNullOrWhiteSpace(expr))
            return new DialogueCondition(new List<List<Term>> { new List<Term>() });

        List<string> tokens = Tokenize(expr);
        var orGroups = new List<List<Term>>();
        var currentAnd = new List<Term>();

        int i = 0;
        while (i < tokens.Count)
        {
            string t = tokens[i];
            if (t == "||")
            {
                orGroups.Add(currentAnd);
                currentAnd = new List<Term>();
                i++;
                continue;
            }
            if (t == "&&")
            {
                i++;
                continue;
            }

            bool negate = false;
            if (t == "!")
            {
                negate = true;
                i++;
                if (i >= tokens.Count)
                    throw new FormatException("Invalid condition: trailing '!'.");
                t = tokens[i];
            }

            string fn = t;
            var args = new List<string>();
            i++;
            while (i < tokens.Count && tokens[i] != "&&" && tokens[i] != "||")
            {
                args.Add(Unquote(tokens[i]));
                i++;
            }

            currentAnd.Add(new Term(fn, args, negate));
        }
        orGroups.Add(currentAnd);

        return new DialogueCondition(orGroups);
    }

    private sealed record Term(string Fn, List<string> Args, bool Negate)
    {
        public bool Eval(DialogueScriptContext ctx)
        {
            bool raw = EvalRaw(ctx);
            return Negate ? !raw : raw;
        }

        private bool EvalRaw(DialogueScriptContext ctx)
        {
            string fn = Fn;
            IReadOnlyList<string> args = Args;

            if (fn.Equals("mission.accepted", StringComparison.OrdinalIgnoreCase))
                return GetMissionPlayer(ctx).IsMissionAccepted(args.Count > 0 ? args[0] : "");
            if (fn.Equals("mission.completed", StringComparison.OrdinalIgnoreCase))
                return GetMissionPlayer(ctx).IsMissionCompleted(args.Count > 0 ? args[0] : "");
            if (fn.Equals("mission.canComplete", StringComparison.OrdinalIgnoreCase))
                return GetMissionPlayer(ctx).IsMissionCanComplete(args.Count > 0 ? args[0] : "");

            if (fn.Equals("pflag.has", StringComparison.OrdinalIgnoreCase))
                return ctx.PlayerState.HasFlag(args.Count > 0 ? args[0] : "");
            if (fn.Equals("wflag.has", StringComparison.OrdinalIgnoreCase))
                return ctx.WorldState.HasFlag(args.Count > 0 ? args[0] : "");

            if (fn.Equals("pvar.equals", StringComparison.OrdinalIgnoreCase))
            {
                if (args.Count < 2)
                    return false;
                return ctx.PlayerState.TryGetVar(args[0], out string v) &&
                       string.Equals(v, args[1], StringComparison.OrdinalIgnoreCase);
            }
            if (fn.Equals("wvar.equals", StringComparison.OrdinalIgnoreCase))
            {
                if (args.Count < 2)
                    return false;
                return ctx.WorldState.TryGetVar(args[0], out string v) &&
                       string.Equals(v, args[1], StringComparison.OrdinalIgnoreCase);
            }

            if (fn.Equals("player.hasItem", StringComparison.OrdinalIgnoreCase))
            {
                if (args.Count == 0)
                    return false;

                string raw = args[0];
                if (int.TryParse(raw, out int itemType))
                    return ctx.Player.HasItem(itemType);

                string fullName = raw.Replace(":", "/");
                if (ModContent.TryFind(fullName, out ModItem modItem))
                    return ctx.Player.HasItem(modItem.Type);

                return false;
            }

            if (fn.Equals("var.equals", StringComparison.OrdinalIgnoreCase))
            {
                if (args.Count < 2)
                    return false;
                return ctx.Vars.TryGetValue(args[0], out object? value) &&
                       string.Equals(Convert.ToString(value), args[1], StringComparison.OrdinalIgnoreCase);
            }

            return false;
        }

        private static MissionPlayer GetMissionPlayer(DialogueScriptContext ctx) =>
            ctx.Player.GetModPlayer<MissionPlayer>();
    }

    private static List<string> Tokenize(string expr)
    {
        var tokens = new List<string>();
        int i = 0;
        while (i < expr.Length)
        {
            while (i < expr.Length && char.IsWhiteSpace(expr[i]))
                i++;
            if (i >= expr.Length)
                break;

            if (expr[i] == '"')
            {
                int start = i;
                i++;
                bool escaped = false;
                while (i < expr.Length)
                {
                    char c = expr[i++];
                    if (escaped)
                    {
                        escaped = false;
                        continue;
                    }
                    if (c == '\\')
                    {
                        escaped = true;
                        continue;
                    }
                    if (c == '"')
                        break;
                }
                tokens.Add(expr[start..i]);
                continue;
            }

            if (expr[i] == '!')
            {
                tokens.Add("!");
                i++;
                continue;
            }
            if (i + 1 < expr.Length && expr[i] == '&' && expr[i + 1] == '&')
            {
                tokens.Add("&&");
                i += 2;
                continue;
            }
            if (i + 1 < expr.Length && expr[i] == '|' && expr[i + 1] == '|')
            {
                tokens.Add("||");
                i += 2;
                continue;
            }

            int j = i;
            while (j < expr.Length &&
                   !char.IsWhiteSpace(expr[j]) &&
                   expr[j] != '!' &&
                   expr[j] != '&' &&
                   expr[j] != '|')
            {
                j++;
            }
            tokens.Add(expr[i..j]);
            i = j;
        }
        return tokens;
    }

    private static string Unquote(string token)
    {
        token = token.Trim();
        if (token.StartsWith("\"", StringComparison.Ordinal) &&
            token.EndsWith("\"", StringComparison.Ordinal) &&
            token.Length >= 2)
        {
            return token[1..^1].Replace("\\\"", "\"");
        }
        return token;
    }
}
