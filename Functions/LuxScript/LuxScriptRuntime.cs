#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Luxcinder.Functions.Defs;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.NPCChat.Scripting; 
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.LuxScript;

public enum LuxScriptYieldKind
{
    None = 0,
    Text = 1,
    Choice = 2,
}

public readonly record struct LuxScriptYield(
    LuxScriptYieldKind Kind,
    string Text,
    IReadOnlyList<string> Options
)
{
    public static LuxScriptYield None => new(LuxScriptYieldKind.None, string.Empty, Array.Empty<string>());
    public static LuxScriptYield TextYield(string text) =>
        new(LuxScriptYieldKind.Text, text ?? string.Empty, Array.Empty<string>());
    public static LuxScriptYield ChoiceYield(IReadOnlyList<string> options) =>
        new(LuxScriptYieldKind.Choice, string.Empty, options ?? Array.Empty<string>());
}

public sealed class LuxScriptRuntimeContext
{
    public LuxScriptRuntimeContext(Mod mod, NPC? npc, Player player, string? defaultPortraitPath)
    {
        Mod = mod ?? throw new ArgumentNullException(nameof(mod));
        Npc = npc;
        Player = player ?? throw new ArgumentNullException(nameof(player));
        DefaultPortraitPath = defaultPortraitPath;
        ScriptContext = new DialogueScriptContext(mod, npc, player, defaultPortraitPath);
    }

    public Mod Mod { get; }
    public NPC? Npc { get; }
    public Player Player { get; }
    public string? DefaultPortraitPath { get; }

    public DialogueScriptContext ScriptContext { get; }

    public string RenderSay(string scriptSourceName, string textId, LuxScriptLocRichText content)
    {
        return RenderLocalized(scriptSourceName, "say", textId, content);
    }

    public string RenderOption(string scriptSourceName, string optionId, LuxScriptLocRichText label)
    {
        return RenderLocalized(scriptSourceName, "option", optionId, label);
    }

    private string RenderLocalized(string scriptSourceName, string kind, string id, LuxScriptLocRichText content)
    {
        string rawFallback = content.ResolveForCulture(Language.ActiveCulture.Name, localeAliases: null);
        string raw = rawFallback;

        if (!string.IsNullOrWhiteSpace(scriptSourceName) &&
            !string.IsNullOrWhiteSpace(kind) &&
            !string.IsNullOrWhiteSpace(id))
        {
            string defsRel = DefsPaths.NormalizeDefsRelativePath(scriptSourceName);
            string path = defsRel.Replace('\\', '/');

            const string ext = ".luxscript";
            if (path.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                path = path[..^ext.Length];

            path = path.Replace('/', '.');

            string key = $"LuxScript.{path}.{kind}.{id}";
            string fullKey = $"Mods.{Mod.Name}.{key}";
            if (Language.Exists(fullKey))
            {
                string v = Language.GetTextValue(fullKey);
                if (!string.IsNullOrEmpty(v))
                    raw = v;
            }
        }

        return LuxScriptRichText.Render(raw, this);
    }
}

public static class LuxScriptRichText
{
    private const char EscapedDollar = '\uE000';

    public static string Render(string raw, LuxScriptRuntimeContext ctx)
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

            SkipWs(raw, ref i);
            if (i < raw.Length && raw[i] == '(')
            {
                i++;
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
            if (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.')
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

    private static string EvalFunc(string name, IReadOnlyList<string> args, LuxScriptRuntimeContext ctx)
    {
        name = name.Trim();
        if (name.Length == 0)
            return string.Empty;

        if (name.Equals("item", StringComparison.OrdinalIgnoreCase))
        {
            string raw = args.Count > 0 ? args[0] : string.Empty;
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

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
            return args.Count > 0 ? Render(args[0], ctx) : string.Empty;
        }

        return string.Empty;
    }

    private static string? EvalVar(string path, LuxScriptRuntimeContext ctx)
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

        const string varsPrefix = "vars.";
        if (p.StartsWith(varsPrefix, StringComparison.OrdinalIgnoreCase))
        {
            string key = p[varsPrefix.Length..];
            if (ctx.ScriptContext.Vars.TryGetValue(key, out object? v))
                return Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty;
            return string.Empty;
        }

        const string pvarsPrefix = "pvars.";
        if (p.StartsWith(pvarsPrefix, StringComparison.OrdinalIgnoreCase))
        {
            string key = p[pvarsPrefix.Length..];
            return ctx.ScriptContext.PlayerState.TryGetVar(key, out string v) ? v : string.Empty;
        }

        const string wvarsPrefix = "wvars.";
        if (p.StartsWith(wvarsPrefix, StringComparison.OrdinalIgnoreCase))
        {
            string key = p[wvarsPrefix.Length..];
            return ctx.ScriptContext.WorldState.TryGetVar(key, out string v) ? v : string.Empty;
        }

        return string.Empty;
    }
}

public sealed class LuxScriptActionInvoker
{
    private static readonly Dictionary<string, string> BuiltInAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["accept"] = "mission.accept",
        ["complete"] = "mission.complete",
    };

    public bool TryInvoke(LuxScriptRuntimeContext ctx, string name, IReadOnlyList<string> args, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            error = "Empty action name.";
            return false;
        }

        string mapped = name.Trim();
        if (BuiltInAliases.TryGetValue(mapped, out string? aliasTarget) && !string.IsNullOrWhiteSpace(aliasTarget))
            mapped = aliasTarget.Trim();

        var actionCtx = new DialogueActionContext
        {
            Context = ctx.ScriptContext,
            ActionName = mapped,
            Args = args ?? Array.Empty<string>(),
        };

        return DialogueActionRegistry.TryInvoke(mapped, actionCtx, out error);
    }
}
