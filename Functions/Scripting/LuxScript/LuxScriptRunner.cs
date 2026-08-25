#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Luxcinder.Functions.Scripting.LuxScript;

public enum LuxScriptEndStatus
{
    None = 0,
    Completed = 1,
    Canceled = 2,
    Faulted = 3,
}

public sealed class LuxScriptRunner
{
    private sealed class Frame
    {
        public required LuxScriptBlock Block { get; init; }
        public required int StartLine { get; init; }
        public int Ip { get; set; }
        public bool IsLoop { get; init; }
        public bool NoYield { get; init; }
        public Stack<LuxScriptBlock> Defers { get; } = new();
        public LuxScriptBlock? CancelHandler { get; set; }
    }

    private readonly LuxScriptScript _script;
    private readonly LuxScriptRuntimeContext _ctx;
    private readonly ILuxScriptActionInvoker _actions;
    private readonly ILuxScriptConditionEvaluator _conditions;
    private readonly Stack<Frame> _stack = new();

    private LuxScriptYield _yield = LuxScriptYield.None;
    private int? _pendingChoice;
    private IReadOnlyList<LuxScriptChoiceOption>? _pendingOptions;

    public LuxScriptRunner(
        LuxScriptScript script,
        LuxScriptRuntimeContext ctx,
        ILuxScriptActionInvoker actions,
        ILuxScriptConditionEvaluator conditions)
    {
        _script = script ?? throw new ArgumentNullException(nameof(script));    
        _ctx = ctx ?? throw new ArgumentNullException(nameof(ctx));
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        _conditions = conditions ?? throw new ArgumentNullException(nameof(conditions));
    }

    public LuxScriptYield CurrentYield => _yield;
    public bool IsEnded => EndStatus != LuxScriptEndStatus.None;
    public LuxScriptEndStatus EndStatus { get; private set; } = LuxScriptEndStatus.None;
    public string? LastError { get; private set; }

    public void Start(string entryName = "start")
    {
        EndStatus = LuxScriptEndStatus.None;
        LastError = null;
        _yield = LuxScriptYield.None;
        _pendingChoice = null;
        _pendingOptions = null;
        _stack.Clear();

        if (!_script.Entries.TryGetValue(entryName, out LuxScriptEntry? entry) || entry == null)
            throw new FormatException($"{_script.SourceName} entry 不存在：{entryName}");

        _stack.Push(new Frame { Block = entry.Body, StartLine = 1 });
        RunUntilYieldOrEnd();
    }

    public void SelectOption(int index) => _pendingChoice = index;

    public void Advance()
    {
        if (IsEnded)
            return;

        if (_yield.Kind == LuxScriptYieldKind.Choice)
        {
            int chosen = _pendingChoice ?? -1;
            _pendingChoice = null;

            if (_pendingOptions != null && chosen >= 0 && chosen < _pendingOptions.Count)
            {
                var opt = _pendingOptions[chosen];
                _stack.Push(new Frame { Block = opt.Body, StartLine = opt.Body.Statements.FirstOrDefault()?.SourceLine ?? 1 });
            }
        }

        _yield = LuxScriptYield.None;
        _pendingOptions = null;
        RunUntilYieldOrEnd();
    }

    public void Cancel()
    {
        if (IsEnded)
            return;

        var cancelHandler = FindNearestCancelHandler();
        var defers = CollectAllDefers();
        _stack.Clear();

        _yield = LuxScriptYield.None;
        _pendingOptions = null;
        _pendingChoice = null;

        if (cancelHandler != null)
            ExecuteBlockNoYield(cancelHandler);

        foreach (LuxScriptBlock d in defers)
            ExecuteBlockNoYield(d);

        EndStatus = LuxScriptEndStatus.Canceled;
    }

    private void RunUntilYieldOrEnd()
    {
        try
        {
            const int maxSteps = 20000;
            int steps = 0;
            while (true)
            {
                if (steps++ >= maxSteps)
                    throw new InvalidOperationException($"Script step budget exceeded: {maxSteps}");

                if (_stack.Count == 0)
                {
                    EndStatus = LuxScriptEndStatus.Completed;
                    return;
                }

                Frame f = _stack.Peek();
                if (f.Ip >= f.Block.Statements.Count)
                {
                    if (f.IsLoop)
                    {
                        f.Ip = 0;
                        continue;
                    }

                    PopFrame();
                    continue;
                }

                LuxScriptStmt stmt = f.Block.Statements[f.Ip];
                f.Ip++;

                switch (stmt)
                {
                    case LuxScriptSayStmt say:
                        if (f.NoYield)
                            continue;
                        string sayId =
                            say.TextId ?? LuxScriptIds.AutoIdFromContent("say", say.Content.Default ?? string.Empty);
                        string text = _ctx.RenderSay(_script.SourceName, sayId, say.Content);
                        _yield = LuxScriptYield.TextYield(text);
                        return;

                    case LuxScriptIfStmt @if:
                    {
                        if (!_conditions.TryEvaluate(_ctx, @if.ConditionExpr, out bool ok, out string? condError))
                            throw new FormatException($"{_script.SourceName}:{stmt.SourceLine} 条件解析/执行失败：{condError}");
                        _stack.Push(new Frame
                        {
                            Block = ok ? @if.Then : (@if.Else ?? new LuxScriptBlock(Array.Empty<LuxScriptStmt>())),
                            StartLine = stmt.SourceLine,
                        });
                        continue;
                    }

                    case LuxScriptLoopStmt loop:
                        _stack.Push(new Frame
                        {
                            Block = loop.Body,
                            StartLine = stmt.SourceLine,
                            IsLoop = true,
                        });
                        continue;

                    case LuxScriptChooseStmt choose:
                        if (f.NoYield)
                            continue;
                        _pendingOptions = choose.Options;
                        _yield = LuxScriptYield.ChoiceYield(choose.Options.Select(o =>
                            _ctx.RenderOption(_script.SourceName, o.Id, o.Label)).ToArray());
                        return;

                    case LuxScriptWaitStmt wait:
                        if (f.NoYield)
                            continue;
                        _yield = LuxScriptYield.Wait(wait.Ticks);
                        return;

                    case LuxScriptWaitUntilStmt waitUntil:
                    {
                        if (f.NoYield)
                            continue;

                        if (!_conditions.TryEvaluate(_ctx, waitUntil.ConditionExpr, out bool ok, out _))
                            ok = false;

                        if (ok)
                            continue;

                        _yield = LuxScriptYield.Wait(1);
                        f.Ip = Math.Max(0, f.Ip - 1);
                        return;
                    }

                    case LuxScriptReturnStmt:
                        FinalizeEnd(LuxScriptEndStatus.Completed);
                        return;

                    case LuxScriptBreakStmt:
                        if (!UnwindToLoop(popLoop: true))
                            throw new FormatException($"{_script.SourceName}:{stmt.SourceLine} break 不在 loop 内。");
                        continue;

                    case LuxScriptContinueStmt:
                        if (!UnwindToLoop(popLoop: false))
                            throw new FormatException($"{_script.SourceName}:{stmt.SourceLine} continue 不在 loop 内。");
                        continue;

                    case LuxScriptGotoStmt g:
                    {
                        if (!_script.Entries.TryGetValue(g.TargetEntry, out LuxScriptEntry? targetEntry) ||
                            targetEntry == null)
                            throw new FormatException($"{_script.SourceName}:{g.SourceLine} goto 目标入口不存在：{g.TargetEntry}");

                        LuxScriptBlock? cancel = FindNearestCancelHandler();

                        _stack.Clear();
                        _yield = LuxScriptYield.None;
                        _pendingOptions = null;
                        _pendingChoice = null;

                        _stack.Push(new Frame
                        {
                            Block = targetEntry.Body,
                            StartLine = targetEntry.Body.Statements.FirstOrDefault()?.SourceLine ?? 1,
                            CancelHandler = cancel,
                        });
                        continue;
                    }

                    case LuxScriptCancelStmt cancel:
                        f.CancelHandler = cancel.Handler;
                        continue;

                    case LuxScriptDeferStmt defer:
                        f.Defers.Push(defer.Handler);
                        continue;

                    case LuxScriptActionStmt act:
                    {
                        if (_actions.TryInvoke(_ctx, act.Name, act.Args, out string? error))
                            continue;

                        LastError = error ?? "Action failed.";
                        FinalizeEnd(LuxScriptEndStatus.Faulted);
                        return;
                    }

                    default:
                        throw new FormatException($"{_script.SourceName}:{stmt.SourceLine} 未支持的语句：{stmt.GetType().Name}");
                }
            }
        }
        catch (Exception ex)
        {
            LastError = $"{ex.GetType().Name}: {ex.Message}";
            FinalizeEnd(LuxScriptEndStatus.Faulted);
        }
    }

    private void PopFrame()
    {
        Frame f = _stack.Pop();
        while (f.Defers.Count > 0)
        {
            LuxScriptBlock d = f.Defers.Pop();
            _stack.Push(new Frame
            {
                Block = d,
                StartLine = d.Statements.FirstOrDefault()?.SourceLine ?? f.StartLine,
                NoYield = true,
            });
        }
    }

    private bool UnwindToLoop(bool popLoop)
    {
        int guard = 4096;
        while (_stack.Count > 0 && guard-- > 0)
        {
            Frame f = _stack.Peek();
            if (!f.IsLoop)
            {
                PopFrame();
                continue;
            }

            if (popLoop)
            {
                PopFrame();
            }
            else
            {
                f.Ip = 0;
            }
            return true;
        }
        return false;
    }

    private LuxScriptBlock? FindNearestCancelHandler()
    {
        foreach (Frame f in _stack)
        {
            if (f.CancelHandler != null)
                return f.CancelHandler;
        }
        return null;
    }

    private List<LuxScriptBlock> CollectAllDefers()
    {
        var defers = new List<LuxScriptBlock>();
        foreach (Frame f in _stack)
        {
            foreach (LuxScriptBlock d in f.Defers)
                defers.Add(d);
        }
        return defers;
    }

    private void FinalizeEnd(LuxScriptEndStatus status)
    {
        var defers = CollectAllDefers();
        _stack.Clear();
        _yield = LuxScriptYield.None;
        _pendingOptions = null;
        _pendingChoice = null;

        foreach (LuxScriptBlock d in defers)
            ExecuteBlockNoYield(d);

        EndStatus = status;
    }

    private void ExecuteBlockNoYield(LuxScriptBlock block)
    {
        const int maxSteps = 4096;
        int steps = 0;

        var stack = new Stack<(LuxScriptBlock Block, int Ip, bool IsLoop)>();
        stack.Push((block, 0, false));

        while (stack.Count > 0 && steps++ < maxSteps)
        {
            (LuxScriptBlock b, int ip, bool isLoop) = stack.Pop();
            if (ip >= b.Statements.Count)
                continue;

            LuxScriptStmt stmt = b.Statements[ip];
            ip++;
            stack.Push((b, ip, isLoop));

            switch (stmt)
            {
                case LuxScriptSayStmt:
                case LuxScriptChooseStmt:
                    continue;

                case LuxScriptGotoStmt:
                    return;

                case LuxScriptActionStmt act:
                    _actions.TryInvoke(_ctx, act.Name, act.Args, out _);
                    continue;

                case LuxScriptIfStmt @if:
                {
                    if (!_conditions.TryEvaluate(_ctx, @if.ConditionExpr, out bool ok, out _))
                        ok = false;
                    LuxScriptBlock next = ok ? @if.Then : (@if.Else ?? new LuxScriptBlock(Array.Empty<LuxScriptStmt>()));
                    stack.Push((next, 0, false));
                    continue;
                }

                case LuxScriptLoopStmt loop:
                    stack.Push((loop.Body, 0, false));
                    continue;

                case LuxScriptReturnStmt:
                    return;

                case LuxScriptBreakStmt:
                case LuxScriptContinueStmt:
                case LuxScriptWaitStmt:
                case LuxScriptWaitUntilStmt:
                case LuxScriptCancelStmt:
                case LuxScriptDeferStmt:
                    continue;
            }
        }
    }
}
