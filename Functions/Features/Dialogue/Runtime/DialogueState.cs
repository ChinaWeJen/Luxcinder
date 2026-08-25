using System;
using System.Collections.Generic;
using System.Linq;

namespace Luxcinder.Functions.Features.Dialogue.Runtime;

/// <summary>
/// 对话运行时状态
/// </summary>
public class DialogueState
{
    private const int MaxReturnStackSize = 16;

    /// <summary>
    /// 当前脚本
    /// </summary>
    public Core.DialogueScript Script { get; }

    /// <summary>
    /// 当前段落
    /// </summary>
    public Core.DialogueParagraph CurrentParagraph { get; private set; }

    /// <summary>
    /// 返回栈（用于 => 跳转）
    /// </summary>
    private readonly Stack<string> _returnStack = new();

    /// <summary>
    /// 已穷尽的选项（段落名 + 选项索引）
    /// </summary>
    private readonly HashSet<string> _exhaustedOptions = new();

    /// <summary>
    /// 当前语言代码
    /// </summary>
    public string CurrentLanguage { get; set; } = "zh";

    public DialogueState(Core.DialogueScript script)
    {
        Script = script ?? throw new ArgumentNullException(nameof(script));
        CurrentParagraph = script.GetBeginParagraph();
    }

    public int GetCurrentParagraphIndexSafe() => CurrentParagraph?.Index ?? 0;

    public string GetCurrentParagraphNameSafe() => CurrentParagraph?.Name ?? string.Empty;

    public string[] GetReturnStackSnapshot()
        => _returnStack.Count == 0 ? Array.Empty<string>() : _returnStack.ToArray();

    public string[] GetExhaustedOptionsSnapshot()
        => _exhaustedOptions.Count == 0 ? Array.Empty<string>() : _exhaustedOptions.ToArray();

    public void RestoreStacks(IReadOnlyList<string> returnStackTopToBottom, IReadOnlyList<string> exhaustedOptions)
    {
        _returnStack.Clear();
        _exhaustedOptions.Clear();

        if (exhaustedOptions != null)
        {
            for (int i = 0; i < exhaustedOptions.Count; i++)
            {
                var key = exhaustedOptions[i];
                if (!string.IsNullOrWhiteSpace(key))
                    _exhaustedOptions.Add(key);
            }
        }

        if (returnStackTopToBottom == null || returnStackTopToBottom.Count == 0)
            return;

        // Stack.ToArray() gives [top..bottom]. To restore the same stack, push bottom->top.
        for (int i = returnStackTopToBottom.Count - 1; i >= 0; i--)
        {
            string name = returnStackTopToBottom[i];
            if (string.IsNullOrWhiteSpace(name))
                continue;

            if (_returnStack.Count >= MaxReturnStackSize)
                break;

            _returnStack.Push(name);
        }
    }

    public bool TryRestoreParagraph(string paragraphName, int paragraphIndex)
    {
        if (Script == null)
            return false;

        Core.DialogueParagraph target = null;

        if (!string.IsNullOrWhiteSpace(paragraphName))
            target = Script.GetParagraph(paragraphName);

        if (target == null && paragraphIndex >= 0 && paragraphIndex < Script.ParagraphList.Count)
            target = Script.ParagraphList[paragraphIndex];

        if (target == null)
            return false;

        CurrentParagraph = target;
        return true;
    }

    /// <summary>
    /// 获取当前段落的有效头像 ID
    /// </summary>
    public string GetCurrentAvatarId()
    {
        return CurrentParagraph?.AvatarId ?? Script.DefaultAvatarId;
    }

    /// <summary>
    /// 获取当前段落的可用选项（排除已穷尽的）
    /// </summary>
    public List<Core.DialogueOption> GetAvailableOptions()
    {
        if (CurrentParagraph == null)
            return new List<Core.DialogueOption>();

        var result = new List<Core.DialogueOption>();
        for (int i = 0; i < CurrentParagraph.Options.Count; i++)
        {
            var option = CurrentParagraph.Options[i];
            if (CurrentParagraph.Exhaust)
            {
                string key = GetExhaustKey(CurrentParagraph, i);
                if (_exhaustedOptions.Contains(key))
                    continue;
            }
            result.Add(option);
        }
        return result;
    }

    /// <summary>
    /// 检查当前段落是否已完成（所有选项都已穷尽或无选项）
    /// </summary>
    public bool IsCurrentParagraphComplete()
    {
        if (CurrentParagraph == null)
            return true;

        if (!CurrentParagraph.Exhaust)
            return CurrentParagraph.Options.Count == 0;

        // 穷尽模式：检查是否所有选项都被点击
        for (int i = 0; i < CurrentParagraph.Options.Count; i++)
        {
            string key = GetExhaustKey(CurrentParagraph, i);
            if (!_exhaustedOptions.Contains(key))
                return false;
        }
        return true;
    }

    /// <summary>
    /// 选择选项
    /// </summary>
    public bool SelectOption(int index)
    {
        if (CurrentParagraph == null)
            return false;

        var availableOptions = GetAvailableOptions();
        if (index < 0 || index >= availableOptions.Count)
            return false;

        var option = availableOptions[index];

        // 标记为已穷尽
        if (CurrentParagraph.Exhaust)
        {
            // 找到原始索引
            int originalIndex = CurrentParagraph.Options.IndexOf(option);
            if (originalIndex >= 0)
            {
                string key = GetExhaustKey(CurrentParagraph, originalIndex);
                _exhaustedOptions.Add(key);
            }
        }

        // 如果可返回，压入返回栈
        if (option.CanReturn && CurrentParagraph.Name != null)
        {
            PushReturn(CurrentParagraph.Name);
        }

        // 跳转到目标段落（空目标=下一段落）
        if (string.IsNullOrEmpty(option.TargetParagraph))
        {
            // 无目标，自动进入下一段落
            var next = Script.GetNextParagraph(CurrentParagraph);
            if (next != null)
            {
                CurrentParagraph = next;
                return true;
            }
            return false;
        }

        var target = Script.GetParagraph(option.TargetParagraph);
        if (target != null)
        {
            CurrentParagraph = target;
            return true;
        }

        return false;
    }

    /// <summary>
    /// 继续到下一步（无选项时调用）
    /// </summary>
    public bool Continue()
    {
        if (CurrentParagraph == null)
            return false;

        // 执行动作
        foreach (var action in CurrentParagraph.Actions)
        {
            switch (action.Type)
            {
                case Core.DialogueActionType.Jump:
                    var jumpTarget = Script.GetParagraph(action.Parameter);
                    if (jumpTarget != null)
                    {
                        CurrentParagraph = jumpTarget;
                        return true;
                    }
                    break;

                case Core.DialogueActionType.JumpWithReturn:
                    if (CurrentParagraph.Name != null)
                        PushReturn(CurrentParagraph.Name);
                    var jumpReturnTarget = Script.GetParagraph(action.Parameter);
                    if (jumpReturnTarget != null)
                    {
                        CurrentParagraph = jumpReturnTarget;
                        return true;
                    }
                    break;

                case Core.DialogueActionType.Return:
                    return Return();

                case Core.DialogueActionType.AddMission:
                    DialogueActionRegistry.AddMission(action.Parameter);
                    break;

                case Core.DialogueActionType.AccomplishMission:
                    DialogueActionRegistry.AccomplishMission(action.Parameter);
                    break;

                case Core.DialogueActionType.CompleteMission:
                    DialogueActionRegistry.CompleteMission(action.Parameter);
                    break;

                case Core.DialogueActionType.GiveItem:
                    DialogueActionRegistry.GiveItem(action.Parameter, action.SecondParameter);
                    break;
            }
        }

        // 如果没有显式跳转，进入下一段落
        var next = Script.GetNextParagraph(CurrentParagraph);
        if (next != null)
        {
            CurrentParagraph = next;
            return true;
        }

        // 无下一段，结束
        return false;
    }

    /// <summary>
    /// 返回上一层
    /// </summary>
    public bool Return()
    {
        if (_returnStack.Count == 0)
            return false;

        string returnTo = _returnStack.Pop();
        var target = Script.GetParagraph(returnTo);
        if (target != null)
        {
            CurrentParagraph = target;

            // 如果该段落使用 exhaust 模式且所有选项都已耗尽，自动执行 Continue（执行 jump 等动作）
            if (IsCurrentParagraphComplete() && target.Exhaust)
            {
                return Continue();
            }

            return true;
        }

        return false;
    }

    private void PushReturn(string paragraphName)
    {
        if (_returnStack.Count >= MaxReturnStackSize)
        {
            // 移除最旧的
            var temp = new Stack<string>();
            while (_returnStack.Count > 1)
                temp.Push(_returnStack.Pop());
            _returnStack.Clear();
            while (temp.Count > 0)
                _returnStack.Push(temp.Pop());
        }
        _returnStack.Push(paragraphName);
    }

    private static string GetExhaustKey(Core.DialogueParagraph paragraph, int optionIndex)
    {
        return $"{paragraph.Name ?? paragraph.Index.ToString()}_{optionIndex}";
    }
}
