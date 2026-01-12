#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Luxcinder.Functions.LuxScript;

public static class LuxScriptValidator
{
    private static readonly HashSet<string> AllowedRichTextFunctions = new(StringComparer.OrdinalIgnoreCase)
    {
        "item",
        "quest",
        "npc",
        "boss",
        "icon",
        "key",
        "warn",
        "title",
        "em",
        "hint",
    };

    public static bool TryValidate(LuxScriptScript script, out string? error, out List<string> warnings)
    {
        warnings = new List<string>();
        error = null;
        if (script == null)
        {
            error = "script is null.";
            return false;
        }

        foreach ((string entryName, LuxScriptEntry entry) in script.Entries)
        {
            if (entry == null)
                continue;

            string prefix = $"{script.SourceName} entry:{entryName}";
            if (!TryValidateBlock(entry.Body, loopDepth: 0, warnings, prefix, out error))
            {
                error = $"{prefix} {error}";
                return false;
            }
        }

        return true;
    }

    private static bool TryValidateBlock(
        LuxScriptBlock block,
        int loopDepth,
        List<string> warnings,
        string prefix,
        out string? error
    )
    {
        error = null;
        if (block == null)
            return true;

        foreach (LuxScriptStmt stmt in block.Statements)
        {
            switch (stmt)
            {
                case LuxScriptBreakStmt b:
                    if (loopDepth <= 0)
                    {
                        error = $"line {b.SourceLine}: break 不在 loop 内。";
                        return false;
                    }
                    break;

                case LuxScriptContinueStmt c:
                    if (loopDepth <= 0)
                    {
                        error = $"line {c.SourceLine}: continue 不在 loop 内。";
                        return false;
                    }
                    break;

                case LuxScriptSayStmt s:
                    if (s.TextId == null)
                        warnings.Add($"{prefix} line {s.SourceLine}: say 未声明 TextId（将使用自动生成锚点），建议写 say [id] ...;");
                    if (!TryValidateLocRichText(s.SourceLine, s.Content, out error))
                        return false;
                    break;

                case LuxScriptChooseStmt ch:
                    foreach (LuxScriptChoiceOption opt in ch.Options)
                    {
                        if (opt.IsAutoId)
                            warnings.Add($"{prefix} line {opt.SourceLine}: option 未声明 OptionId（将自动生成），涉及存档/奖励/任务分支时强烈建议显式写 option [id] ...");
                        if (!TryValidateLocRichText(ch.SourceLine, opt.Label, out error))
                            return false;
                        if (!TryValidateBlock(opt.Body, loopDepth, warnings, prefix, out error))
                            return false;
                    }
                    break;

                case LuxScriptIfStmt @if:
                    if (!TryValidateBlock(@if.Then, loopDepth, warnings, prefix, out error))
                        return false;
                    if (@if.Else != null && !TryValidateBlock(@if.Else, loopDepth, warnings, prefix, out error))
                        return false;
                    break;

                case LuxScriptLoopStmt loop:
                    if (!TryValidateBlock(loop.Body, loopDepth + 1, warnings, prefix, out error))
                        return false;
                    break;

                case LuxScriptCancelStmt cancel:
                    if (!TryValidateBlock(cancel.Handler, loopDepth, warnings, prefix, out error))
                        return false;
                    break;

                case LuxScriptDeferStmt defer:
                    if (!TryValidateBlock(defer.Handler, loopDepth, warnings, prefix, out error))
                        return false;
                    break;
            }
        }

        return true;
    }

    private static bool TryValidateLocRichText(int line, LuxScriptLocRichText text, out string? error)
    {
        error = null;
        IEnumerable<string> values =
            text.ByLocale?.Values?.Where(v => !string.IsNullOrEmpty(v)) ??
            (text.Default != null ? new[] { text.Default } : Array.Empty<string>());

        foreach (string v in values)
        {
            foreach (string fn in LuxScriptRichTextScanner.ScanFunctions(v))
            {
                if (!AllowedRichTextFunctions.Contains(fn))
                {
                    error = $"line {line}: RichText 函数未被允许：{fn}";
                    return false;
                }
            }
        }
        return true;
    }
}

