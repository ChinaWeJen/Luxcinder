#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Luxcinder.Functions.Scripting.LuxScript;

public enum LuxScriptArgKind
{
    Identifier = 0,
    String = 1,
}

public sealed record LuxScriptArg(LuxScriptArgKind Kind, string Text)
{
    public static LuxScriptArg Ident(string text) => new(LuxScriptArgKind.Identifier, text ?? string.Empty);
    public static LuxScriptArg Str(string text) => new(LuxScriptArgKind.String, text ?? string.Empty);

    public override string ToString() => Text ?? string.Empty;
}

public sealed record LuxScriptChoiceOption(
    int SourceLine,
    string Id,
    bool IsAutoId,
    LuxScriptLocRichText Label,
    LuxScriptBlock Body
);

public sealed record LuxScriptScript(string SourceName, IReadOnlyDictionary<string, LuxScriptEntry> Entries);

public sealed record LuxScriptEntry(string Name, LuxScriptBlock Body);

public sealed record LuxScriptBlock(IReadOnlyList<LuxScriptStmt> Statements);

public abstract record LuxScriptStmt(int SourceLine);

public sealed record LuxScriptSayStmt(int SourceLine, string? TextId, LuxScriptLocRichText Content)
    : LuxScriptStmt(SourceLine);

public sealed record LuxScriptIfStmt(
    int SourceLine,
    string ConditionExpr,
    LuxScriptBlock Then,
    LuxScriptBlock? Else
) : LuxScriptStmt(SourceLine);

public sealed record LuxScriptLoopStmt(int SourceLine, LuxScriptBlock Body) : LuxScriptStmt(SourceLine);

public sealed record LuxScriptChooseStmt(int SourceLine, IReadOnlyList<LuxScriptChoiceOption> Options)
    : LuxScriptStmt(SourceLine);

public sealed record LuxScriptReturnStmt(int SourceLine) : LuxScriptStmt(SourceLine);

public sealed record LuxScriptBreakStmt(int SourceLine) : LuxScriptStmt(SourceLine);

public sealed record LuxScriptContinueStmt(int SourceLine) : LuxScriptStmt(SourceLine);

public sealed record LuxScriptGotoStmt(int SourceLine, string TargetEntry) : LuxScriptStmt(SourceLine);

public sealed record LuxScriptWaitStmt(int SourceLine, int Ticks) : LuxScriptStmt(SourceLine);

public sealed record LuxScriptWaitUntilStmt(int SourceLine, string ConditionExpr) : LuxScriptStmt(SourceLine);

public sealed record LuxScriptCancelStmt(int SourceLine, LuxScriptBlock Handler) : LuxScriptStmt(SourceLine);

public sealed record LuxScriptDeferStmt(int SourceLine, LuxScriptBlock Handler) : LuxScriptStmt(SourceLine);

public sealed record LuxScriptActionStmt(int SourceLine, string Name, IReadOnlyList<LuxScriptArg> Args) : LuxScriptStmt(SourceLine);

public sealed record LuxScriptLocRichText(IReadOnlyDictionary<string, string>? ByLocale, string? Default)
{
    public static LuxScriptLocRichText FromDefault(string text) => new(null, text ?? string.Empty);

    public static LuxScriptLocRichText FromMap(Dictionary<string, string> map, string? @default) => new(map, @default);

    public string ResolveForCulture(string cultureName, IReadOnlyDictionary<string, string>? localeAliases = null)
    {
        if (ByLocale == null || ByLocale.Count == 0)
            return Default ?? string.Empty;

        string c = (cultureName ?? string.Empty).Trim();
        if (c.Length == 0)
            return Default ?? ByLocale.Values.FirstOrDefault() ?? string.Empty;

        if (ByLocale.TryGetValue(c, out string? direct) && direct != null)
            return direct;

        if (localeAliases != null &&
            localeAliases.TryGetValue(c, out string? canonicalFromFull) &&
            !string.IsNullOrWhiteSpace(canonicalFromFull) &&
            ByLocale.TryGetValue(canonicalFromFull.Trim(), out string? canonicalFullHit) &&
            canonicalFullHit != null)
            return canonicalFullHit;

        string shortCode = ToShortLocale(c);
        if (ByLocale.TryGetValue(shortCode, out string? shortHit) && shortHit != null)
            return shortHit;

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
