#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Luxcinder.Functions.NPCChat.Scripting;

public sealed class DialogueRunner
{
    private readonly DialogueScript _script;
    private readonly DialogueScriptContext _ctx;
    private int _ip;
    private int? _pendingChoiceIndex;

    public DialogueRunner(DialogueScript script, DialogueScriptContext ctx)
    {
        _script = script ?? throw new ArgumentNullException(nameof(script));
        _ctx = ctx ?? throw new ArgumentNullException(nameof(ctx));
    }

    public bool IsEnded { get; private set; }
    public string CurrentText { get; private set; } = string.Empty;
    public IReadOnlyList<string> CurrentOptions { get; private set; } = Array.Empty<string>();
    public string? CurrentAvatarPath { get; private set; }

    public void Start(string entryLabel = "start")
    {
        if (_script.Labels.TryGetValue(entryLabel, out int index))
            _ip = index;
        else
            _ip = 0;

        IsEnded = false;
        _pendingChoiceIndex = null;
        CurrentText = string.Empty;
        RunUntilYield();
    }

    public void SelectOption(int index) => _pendingChoiceIndex = index;

    public void Advance()
    {
        if (IsEnded)
            return;

        if (_ip < 0 || _ip >= _script.Instructions.Count)
        {
            IsEnded = true;
            return;
        }

        DialogueInstruction inst = _script.Instructions[_ip];
        if (inst.Op == DialogueOp.Say)
        {
            _ip++;
        }
        else if (inst.Op == DialogueOp.Choice)
        {
            int chosen = _pendingChoiceIndex ?? -1;
            _pendingChoiceIndex = null;

            if (inst.ChoiceOptions == null || inst.ChoiceOptions.Count == 0)
            {
                _ip++;
            }
            else
            {
                if (chosen < 0 || chosen >= inst.ChoiceOptions.Count)
                {
                    _ip++; // 边界保护：按“继续”处理
                }
                else
                {
                    int target = inst.ChoiceOptions[chosen].TargetIndex;
                    if (target == -2)
                    {
                        IsEnded = true;
                        return;
                    }

                    _ip = target;
                }
            }
        }
        else
        {
            _ip++;
        }

        RunUntilYield();
    }

    private void RunUntilYield()
    {
        CurrentOptions = Array.Empty<string>();
        CurrentAvatarPath = _ctx.DefaultAvatarPath;

        while (true)
        {
            if (_ip < 0 || _ip >= _script.Instructions.Count)
            {
                IsEnded = true;
                return;
            }

            DialogueInstruction inst = _script.Instructions[_ip];
            switch (inst.Op)
            {
                case DialogueOp.Say:
                    CurrentText = _ctx.ResolveText(inst.SayText);
                    CurrentOptions = Array.Empty<string>();
                    return;

                case DialogueOp.Choice:
                    if (inst.ChoiceOptions == null)
                    {
                        CurrentOptions = Array.Empty<string>();
                        return;
                    }

                    CurrentOptions = inst.ChoiceOptions.Select(o => _ctx.ResolveText(o.Text)).ToArray();
                    return;

                case DialogueOp.Set:
                    if (!string.IsNullOrWhiteSpace(inst.SetVarName))
                        _ctx.Vars[inst.SetVarName] = inst.SetValue;
                    _ip++;
                    continue;

                case DialogueOp.Call:
                {
                    string name = inst.CallName ?? string.Empty;
                    var args = (IReadOnlyList<string>?)inst.CallArgs ?? Array.Empty<string>();
                    var actionCtx = new DialogueActionContext
                    {
                        Context = _ctx,
                        ActionName = name,
                        Args = args,
                    };

                    DialogueActionRegistry.TryInvoke(name, actionCtx, out _);
                    _ip++;
                    continue;
                }

                case DialogueOp.Jump:
                    if (inst.JumpTargetIndex == -2)
                    {
                        IsEnded = true;
                        return;
                    }
                    _ip = inst.JumpTargetIndex;
                    continue;

                case DialogueOp.If:
                {
                    bool ok = inst.IfCondition?.Evaluate(_ctx) ?? false;
                    if (ok)
                        _ip++;
                    else
                        _ip = inst.IfJumpIfFalseIndex;
                    continue;
                }

                case DialogueOp.End:
                default:
                    IsEnded = true;
                    return;
            }
        }
    }
}

