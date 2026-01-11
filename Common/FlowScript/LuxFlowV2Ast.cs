#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Luxcinder.Functions.Flow.Scripting;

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
