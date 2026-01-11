#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Functions.NPCChat.Scripting;

namespace Luxcinder.Functions.Flow.Scripting;

public enum LuxFlowV2EndStatus
{
    None = 0,
    Completed = 1,
    Canceled = 2,
    Faulted = 3,
}

public sealed class LuxFlowV2Runner
{
    private sealed class Frame
    {
        public required LuxFlowV2Block Block { get; init; }
        public required int StartLine { get; init; }
        public int Ip { get; set; }
        public bool IsLoop { get; init; }
        public bool NoYield { get; init; }
        public Stack<LuxFlowV2Block> Defers { get; } = new();
        public LuxFlowV2Block? CancelHandler { get; set; }
    }

    private readonly LuxFlowV2Script _script;
    private readonly LuxFlowV2RuntimeContext _ctx;
    private readonly LuxFlowV2ActionInvoker _actions;
    private readonly Stack<Frame> _stack = new();

    private LuxFlowV2Yield _yield = LuxFlowV2Yield.None;
    private int? _pendingChoice;
    private IReadOnlyList<LuxFlowV2ChoiceOption>? _pendingOptions;

    public LuxFlowV2Runner(LuxFlowV2Script script, LuxFlowV2RuntimeContext ctx, LuxFlowV2ActionInvoker actions)
    {
        _script = script ?? throw new ArgumentNullException(nameof(script));
        _ctx = ctx ?? throw new ArgumentNullException(nameof(ctx));
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
    }

    public LuxFlowV2Yield CurrentYield => _yield;
    public bool IsEnded => EndStatus != LuxFlowV2EndStatus.None;
    public LuxFlowV2EndStatus EndStatus { get; private set; } = LuxFlowV2EndStatus.None;
    public string? LastError { get; private set; }

    public void Start(string entryName = "start")
    {
        EndStatus = LuxFlowV2EndStatus.None;
        LastError = null;
        _yield = LuxFlowV2Yield.None;
        _pendingChoice = null;
        _pendingOptions = null;
        _stack.Clear();

        if (!_script.Entries.TryGetValue(entryName, out LuxFlowV2Entry? entry) || entry == null)
            throw new FormatException($"{_script.SourceName} entry 不存在：{entryName}");

        _stack.Push(new Frame { Block = entry.Body, StartLine = 1 });
        RunUntilYieldOrEnd();
    }

    public void SelectOption(int index) => _pendingChoice = index;

    public void Advance()
    {
        if (IsEnded)
            return;

        if (_yield.Kind == LuxFlowV2YieldKind.Choice)
        {
            int chosen = _pendingChoice ?? -1;
            _pendingChoice = null;

            if (_pendingOptions != null && chosen >= 0 && chosen < _pendingOptions.Count)
            {
                var opt = _pendingOptions[chosen];
                _stack.Push(new Frame { Block = opt.Body, StartLine = opt.Body.Statements.FirstOrDefault()?.SourceLine ?? 1 });
            }
        }

        _yield = LuxFlowV2Yield.None;
        _pendingOptions = null;
        RunUntilYieldOrEnd();
    }

    public void Cancel()
    {
        if (IsEnded)
            return;

        // Cancel is an external abort signal (e.g. user closed NPCChat).
        // We do NOT keep running normal logic after cancellation; we only run
        // nearest cancel handler (if any) and then run all defers (LIFO), without yielding.
        var cancelHandler = FindNearestCancelHandler();
        var defers = CollectAllDefers();
        _stack.Clear();

        _yield = LuxFlowV2Yield.None;
        _pendingOptions = null;
        _pendingChoice = null;

        if (cancelHandler != null)
            ExecuteBlockNoYield(cancelHandler);

        foreach (LuxFlowV2Block d in defers)
            ExecuteBlockNoYield(d);

        EndStatus = LuxFlowV2EndStatus.Canceled;
    }

    private void RunUntilYieldOrEnd()
    {
        try
        {
            while (true)
            {
                if (_stack.Count == 0)
                {
                    EndStatus = LuxFlowV2EndStatus.Completed;
                    return;
                }

                Frame f = _stack.Peek();
                if (f.Ip >= f.Block.Statements.Count)
                {
                    // End of block
                    if (f.IsLoop)
                    {
                        f.Ip = 0;
                        continue;
                    }

                    PopFrame();
                    continue;
                }

                LuxFlowV2Stmt stmt = f.Block.Statements[f.Ip];
                f.Ip++;

                switch (stmt)
                {
                    case LuxFlowV2SayStmt say:
                        if (f.NoYield)
                            continue;
                        string text = _ctx.RenderSay(
                            say.TextId ?? LuxFlowV2RichText.AutoIdFromContent("say", say.Content.Default ?? string.Empty),
                            say.Content
                        );
                        _yield = LuxFlowV2Yield.TextYield(text);
                        return;

                    case LuxFlowV2IfStmt @if:
                    {
                        bool ok = DialogueCondition.Parse(@if.ConditionExpr).Evaluate(
                            new DialogueScriptContext(_ctx.Mod, _ctx.Npc, _ctx.Player, _ctx.DefaultAvatarPath)
                        );
                        _stack.Push(new Frame
                        {
                            Block = ok ? @if.Then : (@if.Else ?? new LuxFlowV2Block(Array.Empty<LuxFlowV2Stmt>())),
                            StartLine = stmt.SourceLine,
                        });
                        continue;
                    }

                    case LuxFlowV2LoopStmt loop:
                        _stack.Push(new Frame
                        {
                            Block = loop.Body,
                            StartLine = stmt.SourceLine,
                            IsLoop = true,
                        });
                        continue;

                    case LuxFlowV2ChooseStmt choose:
                        if (f.NoYield)
                            continue;
                        _pendingOptions = choose.Options;
                        _yield = LuxFlowV2Yield.ChoiceYield(choose.Options);
                        return;

                    case LuxFlowV2ReturnStmt:
                        FinalizeEnd(LuxFlowV2EndStatus.Completed);
                        return;

                    case LuxFlowV2BreakStmt:
                        if (!UnwindToLoop(popLoop: true))
                            throw new FormatException($"{_script.SourceName}:{stmt.SourceLine} break 不在 loop 内。");
                        continue;

                    case LuxFlowV2ContinueStmt:
                        if (!UnwindToLoop(popLoop: false))
                            throw new FormatException($"{_script.SourceName}:{stmt.SourceLine} continue 不在 loop 内。");
                        continue;

                    case LuxFlowV2CancelStmt cancel:
                        // Register cancel handler for current scope.
                        f.CancelHandler = cancel.Handler;
                        continue;

                    case LuxFlowV2DeferStmt defer:
                        f.Defers.Push(defer.Handler);
                        continue;

                    case LuxFlowV2ActionStmt act:
                    {
                        if (_actions.TryInvoke(_ctx, act.Name, act.Args, out string? error))
                            continue;

                        // Unknown/blocked actions are errors in MVP (fail fast).
                        LastError = error ?? "Action failed.";
                        FinalizeEnd(LuxFlowV2EndStatus.Faulted);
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
            FinalizeEnd(LuxFlowV2EndStatus.Faulted);
        }
    }

    private void PopFrame()
    {
        Frame f = _stack.Pop();
        while (f.Defers.Count > 0)
        {
            LuxFlowV2Block d = f.Defers.Pop();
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
                PopFrame(); // executes loop frame defers then removes it
            }
            else
            {
                f.Ip = 0;
            }
            return true;
        }
        return false;
    }

    private LuxFlowV2Block? FindNearestCancelHandler()
    {
        foreach (Frame f in _stack)
        {
            if (f.CancelHandler != null)
                return f.CancelHandler;
        }
        return null;
    }

    private List<LuxFlowV2Block> CollectAllDefers()
    {
        var defers = new List<LuxFlowV2Block>();
        foreach (Frame f in _stack)
        {
            // Each frame's defers are LIFO.
            foreach (LuxFlowV2Block d in f.Defers)
                defers.Add(d);
        }
        return defers;
    }

    private void FinalizeEnd(LuxFlowV2EndStatus status)
    {
        var defers = CollectAllDefers();
        _stack.Clear();
        _yield = LuxFlowV2Yield.None;
        _pendingOptions = null;
        _pendingChoice = null;

        foreach (LuxFlowV2Block d in defers)
            ExecuteBlockNoYield(d);

        EndStatus = status;
    }

    private void ExecuteBlockNoYield(LuxFlowV2Block block)
    {
        // Cancel/defer blocks are not allowed to yield (say/choose are ignored).
        // This executor is intentionally small: it runs only what we need for MVP.
        const int maxSteps = 4096;
        int steps = 0;

        var stack = new Stack<(LuxFlowV2Block Block, int Ip, bool IsLoop)>();
        stack.Push((block, 0, false));

        while (stack.Count > 0 && steps++ < maxSteps)
        {
            (LuxFlowV2Block b, int ip, bool isLoop) = stack.Pop();
            if (ip >= b.Statements.Count)
                continue;

            LuxFlowV2Stmt stmt = b.Statements[ip];
            ip++;
            stack.Push((b, ip, isLoop));

            switch (stmt)
            {
                case LuxFlowV2SayStmt:
                case LuxFlowV2ChooseStmt:
                    continue;

                case LuxFlowV2ActionStmt act:
                    _actions.TryInvoke(_ctx, act.Name, act.Args, out _);
                    continue;

                case LuxFlowV2IfStmt @if:
                {
                    bool ok = DialogueCondition.Parse(@if.ConditionExpr).Evaluate(
                        new DialogueScriptContext(_ctx.Mod, _ctx.Npc, _ctx.Player, _ctx.DefaultAvatarPath)
                    );
                    LuxFlowV2Block next = ok ? @if.Then : (@if.Else ?? new LuxFlowV2Block(Array.Empty<LuxFlowV2Stmt>()));
                    stack.Push((next, 0, false));
                    continue;
                }

                case LuxFlowV2LoopStmt loop:
                    // Best-effort: run loop body once to allow typical "cleanup loops" to be written defensively.
                    stack.Push((loop.Body, 0, false));
                    continue;

                case LuxFlowV2ReturnStmt:
                    return;

                case LuxFlowV2BreakStmt:
                case LuxFlowV2ContinueStmt:
                case LuxFlowV2CancelStmt:
                case LuxFlowV2DeferStmt:
                    continue;
            }
        }
    }
}
