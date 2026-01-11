#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Luxcinder.Functions.Flow;
using Luxcinder.Functions.MissionSystem;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.NPCChat;
using Luxcinder.Functions.NPCChat.Scripting;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Flow.Scripting;

public enum LuxFlowV2YieldKind
{
    None = 0,
    Text = 1,
    Choice = 2,
}

public readonly record struct LuxFlowV2Yield(
    LuxFlowV2YieldKind Kind,
    string Text,
    IReadOnlyList<LuxFlowV2ChoiceOption> Options
)
{
    public static LuxFlowV2Yield None => new(LuxFlowV2YieldKind.None, string.Empty, Array.Empty<LuxFlowV2ChoiceOption>());
    public static LuxFlowV2Yield TextYield(string text) => new(LuxFlowV2YieldKind.Text, text ?? string.Empty, Array.Empty<LuxFlowV2ChoiceOption>());
    public static LuxFlowV2Yield ChoiceYield(IReadOnlyList<LuxFlowV2ChoiceOption> options) =>
        new(LuxFlowV2YieldKind.Choice, string.Empty, options ?? Array.Empty<LuxFlowV2ChoiceOption>());
}

public sealed record LuxFlowV2ChoiceOption(int SourceLine, string Id, bool IsAutoId, LuxFlowV2LocRichText Label, LuxFlowV2Block Body);

public sealed record LuxFlowV2Script(string SourceName, IReadOnlyDictionary<string, LuxFlowV2Entry> Entries);

public sealed record LuxFlowV2Entry(string Name, LuxFlowV2Block Body);

public sealed record LuxFlowV2Block(IReadOnlyList<LuxFlowV2Stmt> Statements);

public abstract record LuxFlowV2Stmt(int SourceLine);

public sealed record LuxFlowV2SayStmt(int SourceLine, string? TextId, LuxFlowV2LocRichText Content) : LuxFlowV2Stmt(SourceLine);

public sealed record LuxFlowV2IfStmt(int SourceLine, string ConditionExpr, LuxFlowV2Block Then, LuxFlowV2Block? Else) : LuxFlowV2Stmt(SourceLine);

public sealed record LuxFlowV2LoopStmt(int SourceLine, LuxFlowV2Block Body) : LuxFlowV2Stmt(SourceLine);

public sealed record LuxFlowV2ChooseStmt(int SourceLine, IReadOnlyList<LuxFlowV2ChoiceOption> Options) : LuxFlowV2Stmt(SourceLine);

public sealed record LuxFlowV2ReturnStmt(int SourceLine) : LuxFlowV2Stmt(SourceLine);

public sealed record LuxFlowV2BreakStmt(int SourceLine) : LuxFlowV2Stmt(SourceLine);

public sealed record LuxFlowV2ContinueStmt(int SourceLine) : LuxFlowV2Stmt(SourceLine);

public sealed record LuxFlowV2CancelStmt(int SourceLine, LuxFlowV2Block Handler) : LuxFlowV2Stmt(SourceLine);

public sealed record LuxFlowV2DeferStmt(int SourceLine, LuxFlowV2Block Handler) : LuxFlowV2Stmt(SourceLine);

public sealed record LuxFlowV2ActionStmt(int SourceLine, string Name, IReadOnlyList<string> Args) : LuxFlowV2Stmt(SourceLine);

public sealed record LuxFlowV2LocRichText(IReadOnlyDictionary<string, string>? ByLocale, string? Default)
{
    public static LuxFlowV2LocRichText FromDefault(string text) =>
        new(null, text ?? string.Empty);

    public static LuxFlowV2LocRichText FromMap(Dictionary<string, string> map, string? @default) =>
        new(map, @default);

    public string ResolveForCulture(string cultureName, IReadOnlyDictionary<string, string>? localeAliases = null)
    {
        if (ByLocale == null || ByLocale.Count == 0)
            return Default ?? string.Empty;

        string c = (cultureName ?? string.Empty).Trim();
        if (c.Length == 0)
            return Default ?? ByLocale.Values.FirstOrDefault() ?? string.Empty;

        // Direct match (case-insensitive).
        if (ByLocale.TryGetValue(c, out string? direct) && direct != null)
            return direct;

        // Profile aliases: prefer canonical mapping if present, e.g. "en" -> "en-US".
        if (localeAliases != null &&
            localeAliases.TryGetValue(c, out string? canonicalFromFull) &&
            !string.IsNullOrWhiteSpace(canonicalFromFull) &&
            ByLocale.TryGetValue(canonicalFromFull.Trim(), out string? canonicalFullHit) &&
            canonicalFullHit != null)
            return canonicalFullHit;

        // Short code match: "zh-Hans" -> "zh", "en-US" -> "en".
        string shortCode = ToShortLocale(c);
        if (ByLocale.TryGetValue(shortCode, out string? shortHit) && shortHit != null)
            return shortHit;

        // Canonical match via profile aliases, e.g. culture=en-GB -> short=en -> canonical=en-US.
        if (localeAliases != null &&
            localeAliases.TryGetValue(shortCode, out string? canonicalFromShort) &&
            !string.IsNullOrWhiteSpace(canonicalFromShort))
        {
            string canon = canonicalFromShort.Trim();
            if (ByLocale.TryGetValue(canon, out string? canonHit) && canonHit != null)
                return canonHit;

            string canonShort = ToShortLocale(canon);
            if (ByLocale.TryGetValue(canonShort, out string? canonShortHit) && canonShortHit != null)
                return canonShortHit;
        }

        // Inverse alias match: allow script-side keys like "zhCN" to map to "zh-Hans" at runtime.
        if (localeAliases != null)
        {
            foreach ((string alias, string canonical) in localeAliases)
            {
                if (string.IsNullOrWhiteSpace(alias) || string.IsNullOrWhiteSpace(canonical))
                    continue;
                if (!string.Equals(canonical.Trim(), c, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (ByLocale.TryGetValue(alias.Trim(), out string? aliasHit) && aliasHit != null)
                    return aliasHit;
            }
        }

        // Prefix match: allow entries like "zh" to match "zh-Hans" even if not normalized.
        foreach ((string key, string value) in ByLocale)
        {
            if (key.Length == 0)
                continue;
            if (c.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                return value ?? string.Empty;
        }

        return Default ?? ByLocale.Values.FirstOrDefault() ?? string.Empty;
    }

    private static string ToShortLocale(string cultureName)
    {
        string n = cultureName.Trim();
        int dash = n.IndexOf('-');
        if (dash > 0)
            n = n[..dash];
        return n.ToLowerInvariant();
    }
}

public sealed class LuxFlowV2RuntimeContext
{
    public LuxFlowV2RuntimeContext(Mod mod, NPC? npc, Player player, string? defaultAvatarPath, FlowProfileFile? profile = null)
    {
        Mod = mod ?? throw new ArgumentNullException(nameof(mod));
        Npc = npc;
        Player = player ?? throw new ArgumentNullException(nameof(player));
        DefaultAvatarPath = defaultAvatarPath;
        Profile = profile;
    }

    public Mod Mod { get; }
    public NPC? Npc { get; }
    public Player Player { get; }
    public string? DefaultAvatarPath { get; }
    public FlowProfileFile? Profile { get; }

    public Dictionary<string, object?> Vars { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string RenderSay(string? textId, LuxFlowV2LocRichText content)
    {
        string raw = string.Empty;

        if (!string.IsNullOrWhiteSpace(textId) &&
            FlowLocalizationStore.TryGetText(Mod, textId!, out string localized))
        {
            raw = localized;
        }
        else
        {
            raw = content.ResolveForCulture(Terraria.Localization.Language.ActiveCulture.Name, Profile?.LocaleAliases);
        }

        return LuxFlowV2RichText.Render(raw, this);
    }
}

public static class LuxFlowV2RichText
{
    private const char EscapedDollar = '\uE000';

    public static string Render(string raw, LuxFlowV2RuntimeContext ctx)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        var sb = new StringBuilder(raw.Length + 16);
        int i = 0;
        while (i < raw.Length)
        {
            char c = raw[i];
            if (c == EscapedDollar)
            {
                sb.Append('$');
                i++;
                continue;
            }
            if (c != '$')
            {
                sb.Append(c);
                i++;
                continue;
            }

            // $expr
            int start = i;
            i++;
            if (i >= raw.Length)
            {
                sb.Append('$');
                break;
            }

            string name = ReadIdent(raw, ref i);
            if (name.Length == 0)
            {
                sb.Append('$');
                continue;
            }

            // function call?
            SkipWs(raw, ref i);
            if (i < raw.Length && raw[i] == '(')
            {
                i++; // (
                var args = new List<string>();
                while (i < raw.Length)
                {
                    SkipWs(raw, ref i);
                    if (i < raw.Length && raw[i] == ')')
                    {
                        i++;
                        break;
                    }

                    string arg = ReadArg(raw, ref i);
                    args.Add(arg);
                    SkipWs(raw, ref i);
                    if (i < raw.Length && raw[i] == ',')
                    {
                        i++;
                        continue;
                    }
                    if (i < raw.Length && raw[i] == ')')
                    {
                        i++;
                        break;
                    }
                }

                sb.Append(EvalFunc(name, args, ctx));
                continue;
            }

            // property chain: $player.name
            string full = name;
            while (i < raw.Length && raw[i] == '.')
            {
                i++;
                string seg = ReadIdent(raw, ref i);
                if (seg.Length == 0)
                    break;
                full += "." + seg;
            }

            sb.Append(EvalVar(full, ctx) ?? string.Empty);
        }

        return sb.ToString();
    }

    private static void SkipWs(string s, ref int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i]))
            i++;
    }

    private static string ReadIdent(string s, ref int i)
    {
        int start = i;
        while (i < s.Length)
        {
            char c = s[i];
            if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
            {
                i++;
                continue;
            }
            break;
        }
        return i > start ? s[start..i] : string.Empty;
    }

    private static string ReadArg(string s, ref int i)
    {
        SkipWs(s, ref i);
        if (i >= s.Length)
            return string.Empty;

        if (s[i] == '"')
        {
            i++;
            var sb = new StringBuilder();
            bool escaped = false;
            while (i < s.Length)
            {
                char c = s[i++];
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
            return sb.ToString();
        }

        int start = i;
        while (i < s.Length)
        {
            char c = s[i];
            if (c == ',' || c == ')' || char.IsWhiteSpace(c))
                break;
            i++;
        }
        return s[start..i];
    }

    private static string EvalFunc(string name, IReadOnlyList<string> args, LuxFlowV2RuntimeContext ctx)
    {
        name = name.Trim();
        if (name.Length == 0)
            return string.Empty;

        if (ctx.Profile?.RichText?.Functions != null && ctx.Profile.RichText.Functions.Count > 0)
        {
            bool allowed = ctx.Profile.RichText.Functions.Any(f => string.Equals(f?.Trim(), name, StringComparison.OrdinalIgnoreCase));
            if (!allowed)
                throw new FormatException($"RichText 函数未被 profile 允许：{name}");
        }

        // MVP: degrade everything to plain text.
        if (name.Equals("item", StringComparison.OrdinalIgnoreCase))       
        {
            string raw = args.Count > 0 ? args[0] : string.Empty;
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            string aliasResolved = ResolveItemAlias(raw, ctx);
            if (!string.Equals(aliasResolved, raw, StringComparison.OrdinalIgnoreCase))
                raw = aliasResolved;

            string fullName = raw.Replace(":", "/");
            if (ModContent.TryFind(fullName, out ModItem modItem))
                return modItem.DisplayName.Value;
            return raw;
        }

        if (name.Equals("quest", StringComparison.OrdinalIgnoreCase))
        {
            string id = args.Count > 0 ? args[0] : string.Empty;
            if (string.IsNullOrWhiteSpace(id))
                return string.Empty;
            var mission = MissionRegistry.CreateMission(id);
            return mission?.Name?.Value ?? id;
        }

        if (name.Equals("npc", StringComparison.OrdinalIgnoreCase))
        {
            string id = args.Count > 0 ? args[0] : string.Empty;
            if (!string.IsNullOrWhiteSpace(id))
                return id;
            return ctx.Npc?.GivenOrTypeName ?? string.Empty;
        }

        if (name.Equals("boss", StringComparison.OrdinalIgnoreCase))
            return args.Count > 0 ? args[0] : string.Empty;

        if (name.Equals("icon", StringComparison.OrdinalIgnoreCase))
            return string.Empty;

        if (name.Equals("key", StringComparison.OrdinalIgnoreCase))
            return args.Count > 0 ? args[0] : string.Empty;

        if (name.Equals("warn", StringComparison.OrdinalIgnoreCase) ||     
            name.Equals("title", StringComparison.OrdinalIgnoreCase) ||    
            name.Equals("em", StringComparison.OrdinalIgnoreCase) ||       
            name.Equals("hint", StringComparison.OrdinalIgnoreCase))       
        {
            // Styles are semantic; MVP degrades to content itself.        
            return args.Count > 0 ? Render(args[0], ctx) : string.Empty;
        }

        return string.Empty;
    }

    private static string ResolveItemAlias(string raw, LuxFlowV2RuntimeContext ctx)
    {
        FlowProfileFile? profile = ctx.Profile;
        string key = raw.Trim();
        if (profile?.RichText?.ItemAliases == null || profile.RichText.ItemAliases.Count == 0)
            return key;

        if (profile.RichText.ItemAliases.TryGetValue(key, out string? mapped) && !string.IsNullOrWhiteSpace(mapped))
            return mapped.Trim();

        return key;
    }

    private static string? EvalVar(string path, LuxFlowV2RuntimeContext ctx)
    {
        string p = path.Trim();
        if (p.Length == 0)
            return string.Empty;

        if (p.Equals("player", StringComparison.OrdinalIgnoreCase))
            return ctx.Player.name;
        if (p.Equals("npc", StringComparison.OrdinalIgnoreCase))
            return ctx.Npc?.GivenOrTypeName ?? string.Empty;

        if (p.Equals("player.name", StringComparison.OrdinalIgnoreCase))
            return ctx.Player.name;
        if (p.Equals("npc.name", StringComparison.OrdinalIgnoreCase))
            return ctx.Npc?.GivenOrTypeName ?? string.Empty;

        // vars.<name>
        const string varsPrefix = "vars.";
        if (p.StartsWith(varsPrefix, StringComparison.OrdinalIgnoreCase))
        {
            string key = p[varsPrefix.Length..];
            if (ctx.Vars.TryGetValue(key, out object? v))
                return Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty;
            return string.Empty;
        }

        return string.Empty;
    }

    public static string AutoIdFromContent(string scopeHint, string content)
    {
        string s = (scopeHint ?? string.Empty).Trim();
        string c = Canonicalize(content);
        string input = $"{s}|{c}";
        byte[] bytes = Encoding.UTF8.GetBytes(input);
        byte[] hash = SHA1.HashData(bytes);
        string prefix = string.IsNullOrWhiteSpace(s) ? "auto" : s;
        return $"{prefix}.{ToHex(hash.AsSpan(0, 4))}";
    }

    public static IEnumerable<string> ScanFunctions(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            yield break;

        int i = 0;
        while (i < raw.Length)
        {
            char c = raw[i];
            if (c == EscapedDollar)
            {
                i++;
                continue;
            }
            if (c != '$')
            {
                i++;
                continue;
            }

            i++;
            string name = ReadIdent(raw, ref i);
            if (name.Length == 0)
                continue;

            SkipWs(raw, ref i);
            if (i < raw.Length && raw[i] == '(')
                yield return name;
        }
    }

    private static string Canonicalize(string s)
    {
        if (string.IsNullOrEmpty(s))
            return string.Empty;

        // Normalize whitespace to reduce accidental churn.
        var sb = new StringBuilder(s.Length);
        bool pendingSpace = false;
        foreach (char c in s.Trim())
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = true;
                continue;
            }

            if (pendingSpace)
            {
                sb.Append(' ');
                pendingSpace = false;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    private static string ToHex(ReadOnlySpan<byte> bytes)
    {
        const string hex = "0123456789abcdef";
        var chars = new char[bytes.Length * 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            byte b = bytes[i];
            chars[i * 2] = hex[b >> 4];
            chars[i * 2 + 1] = hex[b & 0xF];
        }
        return new string(chars);
    }
}

public sealed class LuxFlowV2ActionInvoker
{
    private readonly HashSet<string> _allow;
    private readonly Dictionary<string, string> _aliases;

    public LuxFlowV2ActionInvoker(IEnumerable<string> allowedNames, IReadOnlyDictionary<string, string>? aliases = null)
    {
        _allow = new HashSet<string>(allowedNames ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        _aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (aliases != null)
        {
            foreach ((string k, string v) in aliases)
            {
                if (!string.IsNullOrWhiteSpace(k) && !string.IsNullOrWhiteSpace(v))
                    _aliases[k.Trim()] = v.Trim();
            }
        }
    }

    public bool TryInvoke(LuxFlowV2RuntimeContext ctx, string name, IReadOnlyList<string> args, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            error = "Empty action name.";
            return false;
        }

        string mapped = name.Trim();
        if (_aliases.TryGetValue(mapped, out string? aliasTarget) && !string.IsNullOrWhiteSpace(aliasTarget))
            mapped = aliasTarget.Trim();

        if (_allow.Count > 0 && !_allow.Contains(mapped))
        {
            error = $"Action not allowed: {mapped}";
            return false;
        }

        var actionCtx = new DialogueActionContext
        {
            Context = new DialogueScriptContext(ctx.Mod, ctx.Npc, ctx.Player, ctx.DefaultAvatarPath),
            ActionName = mapped,
            Args = args ?? Array.Empty<string>(),
        };

        return DialogueActionRegistry.TryInvoke(mapped, actionCtx, out error);
    }
}
