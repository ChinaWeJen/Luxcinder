#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Luxcinder.Functions.Flow.Scripting;

public static class LuxFlowV2Validator
{
    public static bool TryValidate(
        LuxFlowV2Script script,
        global::Luxcinder.Functions.Flow.FlowProfileFile? profile,
        out string? error
    )
    {
        return TryValidate(script, profile, out error, out _);
    }

    public static bool TryValidate(
        LuxFlowV2Script script,
        global::Luxcinder.Functions.Flow.FlowProfileFile? profile,
        out string? error,
        out List<string> warnings
    )
    {
        warnings = new List<string>();
        error = null;
        if (script == null)
        {
            error = "script is null.";
            return false;
        }

        var allowedActions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var actionAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var allowedRichFuncs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (profile?.Actions?.Allow != null)
        {
            foreach (string s in profile.Actions.Allow)
            {
                if (!string.IsNullOrWhiteSpace(s))
                    allowedActions.Add(s.Trim());
            }
        }

        if (profile?.Actions?.Aliases != null)
        {
            foreach ((string k, string v) in profile.Actions.Aliases)
            {
                if (!string.IsNullOrWhiteSpace(k) && !string.IsNullOrWhiteSpace(v))
                    actionAliases[k.Trim()] = v.Trim();
            }
        }

        if (profile?.RichText?.Functions != null)
        {
            foreach (string s in profile.RichText.Functions)
            {
                if (!string.IsNullOrWhiteSpace(s))
                    allowedRichFuncs.Add(s.Trim());
            }
        }

        foreach ((string entryName, LuxFlowV2Entry entry) in script.Entries)
        {
            if (entry == null)
                continue;

            string prefix = $"{script.SourceName} entry:{entryName}";
            if (!TryValidateBlock(
                    entry.Body,
                    loopDepth: 0,
                    allowedActions,
                    actionAliases,
                    allowedRichFuncs,
                    warnings,
                    prefix,
                    out error
                ))
            {
                error = $"{prefix} {error}";
                return false;
            }
        }

        return true;
    }

    private static bool TryValidateBlock(
        LuxFlowV2Block block,
        int loopDepth,
        HashSet<string> allowedActions,
        Dictionary<string, string> actionAliases,
        HashSet<string> allowedRichFuncs,
        List<string> warnings,
        string prefix,
        out string? error
    )
    {
        error = null;
        if (block == null)
            return true;

        foreach (LuxFlowV2Stmt stmt in block.Statements)
        {
            switch (stmt)
            {
                case LuxFlowV2BreakStmt b:
                    if (loopDepth <= 0)
                    {
                        error = $"line {b.SourceLine}: break 不在 loop 内。";
                        return false;
                    }
                    break;

                case LuxFlowV2ContinueStmt c:
                    if (loopDepth <= 0)
                    {
                        error = $"line {c.SourceLine}: continue 不在 loop 内。";
                        return false;
                    }
                    break;

                case LuxFlowV2ActionStmt a:
                {
                    string mapped = MapAction(a.Name, actionAliases);
                    if (allowedActions.Count > 0 && !allowedActions.Contains(mapped))
                    {
                        error = $"line {a.SourceLine}: 动作未被 profile 允许：{mapped}";
                        return false;
                    }
                    break;
                }

                case LuxFlowV2SayStmt s:
                    if (s.TextId == null)
                        warnings.Add($"{prefix} line {s.SourceLine}: say 未声明 TextId（将使用自动生成锚点），建议写 say [id] ...;");
                    if (!TryValidateLocRichText(s.SourceLine, s.Content, allowedRichFuncs, out error))
                        return false;
                    break;

                case LuxFlowV2ChooseStmt ch:
                    foreach (LuxFlowV2ChoiceOption opt in ch.Options)
                    {
                        if (opt.IsAutoId)
                            warnings.Add($"{prefix} line {opt.SourceLine}: option 未声明 OptionId（将自动生成），涉及存档/奖励/任务分支时强烈建议显式写 option [id] ...");
                        if (!TryValidateLocRichText(ch.SourceLine, opt.Label, allowedRichFuncs, out error))
                            return false;
                        if (!TryValidateBlock(
                                opt.Body,
                                loopDepth,
                                allowedActions,
                                actionAliases,
                                allowedRichFuncs,
                                warnings,
                                prefix,
                                out error
                            ))
                            return false;
                    }
                    break;

                case LuxFlowV2IfStmt @if:
                    if (!TryValidateBlock(
                            @if.Then,
                            loopDepth,
                            allowedActions,
                            actionAliases,
                            allowedRichFuncs,
                            warnings,
                            prefix,
                            out error
                        ))
                        return false;
                    if (@if.Else != null &&
                        !TryValidateBlock(
                            @if.Else,
                            loopDepth,
                            allowedActions,
                            actionAliases,
                            allowedRichFuncs,
                            warnings,
                            prefix,
                            out error
                        ))
                        return false;
                    break;

                case LuxFlowV2LoopStmt loop:
                    if (!TryValidateBlock(
                            loop.Body,
                            loopDepth + 1,
                            allowedActions,
                            actionAliases,
                            allowedRichFuncs,
                            warnings,
                            prefix,
                            out error
                        ))
                        return false;
                    break;

                case LuxFlowV2CancelStmt cancel:
                    if (!TryValidateBlock(
                            cancel.Handler,
                            loopDepth,
                            allowedActions,
                            actionAliases,
                            allowedRichFuncs,
                            warnings,
                            prefix,
                            out error
                        ))
                        return false;
                    break;

                case LuxFlowV2DeferStmt defer:
                    if (!TryValidateBlock(
                            defer.Handler,
                            loopDepth,
                            allowedActions,
                            actionAliases,
                            allowedRichFuncs,
                            warnings,
                            prefix,
                            out error
                        ))
                        return false;
                    break;

                default:
                    break;
            }
        }

        return true;
    }

    private static string MapAction(string name, Dictionary<string, string> aliases)
    {
        string n = (name ?? string.Empty).Trim();
        if (aliases.TryGetValue(n, out string? mapped) && !string.IsNullOrWhiteSpace(mapped))
            return mapped.Trim();
        return n;
    }

    private static bool TryValidateLocRichText(int line, LuxFlowV2LocRichText text, HashSet<string> allowedRichFuncs, out string? error)
    {
        error = null;
        if (allowedRichFuncs.Count == 0)
            return true;

        IEnumerable<string> values =
            text.ByLocale?.Values?.Where(v => !string.IsNullOrEmpty(v)) ??
            (text.Default != null ? new[] { text.Default } : Array.Empty<string>());

        foreach (string v in values)
        {
            foreach (string fn in LuxFlowV2RichText.ScanFunctions(v))
            {
                if (!allowedRichFuncs.Contains(fn))
                {
                    error = $"line {line}: RichText 函数未被 profile 允许：{fn}";
                    return false;
                }
            }
        }

        return true;
    }
}
