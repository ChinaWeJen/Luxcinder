#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Luxcinder.Functions.Scripting.LuxScript;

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
            if (!TryValidateBlock(
                script.Entries,
                entry.Body,
                loopDepth: 0,
                isInCancelOrDeferHandler: false,
                warnings,
                prefix,
                out error))
            {
                error = $"{prefix} {error}";
                return false;
            }
        }

        return true;
    }

    private static bool TryValidateBlock(
        IReadOnlyDictionary<string, LuxScriptEntry> entries,
        LuxScriptBlock block,
        int loopDepth,
        bool isInCancelOrDeferHandler,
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
                case LuxScriptGotoStmt g:
                    if (isInCancelOrDeferHandler)
                    {
                        error = $"line {g.SourceLine}: goto 不允许出现在 cancel/defer 处理块内。";
                        return false;
                    }
                    if (string.IsNullOrWhiteSpace(g.TargetEntry))
                    {
                        error = $"line {g.SourceLine}: goto 目标为空。";
                        return false;
                    }
                    if (!entries.ContainsKey(g.TargetEntry))
                    {
                        error = $"line {g.SourceLine}: goto 目标入口不存在：{g.TargetEntry}";
                        return false;
                    }
                    break;

                case LuxScriptWaitStmt wait:
                    if (isInCancelOrDeferHandler)
                    {
                        error = $"line {wait.SourceLine}: wait 不允许出现在 cancel/defer 处理块内。";
                        return false;
                    }
                    if (wait.Ticks <= 0)
                        warnings.Add($"{prefix} line {wait.SourceLine}: wait({wait.Ticks}) 是空等待；若非刻意，建议删掉或改成正数。");
                    break;

                case LuxScriptWaitUntilStmt waitUntil:
                    if (isInCancelOrDeferHandler)
                    {
                        error = $"line {waitUntil.SourceLine}: wait until 不允许出现在 cancel/defer 处理块内。";
                        return false;
                    }
                    if (string.IsNullOrWhiteSpace(waitUntil.ConditionExpr))
                        warnings.Add($"{prefix} line {waitUntil.SourceLine}: wait until 条件为空；若非刻意，建议删掉。");
                    break;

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
                        if (!TryValidateBlock(
                                entries,
                                opt.Body,
                                loopDepth,
                                isInCancelOrDeferHandler,
                                warnings,
                                prefix,
                                out error
                            ))
                            return false;
                    }
                    break;

                case LuxScriptIfStmt @if:
                    if (!TryValidateBlock(
                            entries,
                            @if.Then,
                            loopDepth,
                            isInCancelOrDeferHandler,
                            warnings,
                            prefix,
                            out error
                        ))
                        return false;
                    if (@if.Else != null &&
                        !TryValidateBlock(
                            entries,
                            @if.Else,
                            loopDepth,
                            isInCancelOrDeferHandler,
                            warnings,
                            prefix,
                            out error
                        ))
                        return false;
                    break;

                case LuxScriptLoopStmt loop:
                    if (!TryValidateBlock(
                            entries,
                            loop.Body,
                            loopDepth + 1,
                            isInCancelOrDeferHandler,
                            warnings,
                            prefix,
                            out error
                        ))
                        return false;
                    break;

                case LuxScriptCancelStmt cancel:
                    if (!TryValidateBlock(
                            entries,
                            cancel.Handler,
                            loopDepth,
                            isInCancelOrDeferHandler: true,
                            warnings,
                            prefix,
                            out error
                        ))
                        return false;
                    break;

                case LuxScriptDeferStmt defer:
                    if (!TryValidateBlock(
                            entries,
                            defer.Handler,
                            loopDepth,
                            isInCancelOrDeferHandler: true,
                            warnings,
                            prefix,
                            out error
                        ))
                        return false;
                    break;

                case LuxScriptActionStmt act:
                    if (act.Name.Equals("skill.cast", StringComparison.OrdinalIgnoreCase))
                    {
                        if (act.Args.Count < 1)
                        {
                            error = $"line {act.SourceLine}: skill.cast 缺少 skillId 参数。";
                            return false;
                        }
                        if (act.Args[0].Kind != LuxScriptArgKind.Identifier || string.IsNullOrWhiteSpace(act.Args[0].Text))
                        {
                            error = $"line {act.SourceLine}: skill.cast 的 skillId 必须是裸标识符（不要加引号）。";
                            return false;
                        }
                    }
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
