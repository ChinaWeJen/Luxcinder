using System;
using System.Collections.Generic;
using Terraria;
using Luxcinder.Content.MainDialogueSystem.Scripting;

namespace Luxcinder.Content.MainDialogueSystem.Runtime;

/// <summary>
/// 对话 API（静态入口点）
/// </summary>
public static class DialogueAPI
{
    /// <summary>
    /// 当前对话状态
    /// </summary>
    public static DialogueState State { get; private set; }

    /// <summary>
    /// 当前对话的 NPC
    /// </summary>
    public static NPC TargetNPC { get; private set; }

    /// <summary>
    /// 当前段落
    /// </summary>
    public static Core.DialogueParagraph CurrentParagraph => State?.CurrentParagraph;

    /// <summary>
    /// 当前语言
    /// </summary>
    public static string CurrentLanguage => State?.CurrentLanguage ?? "zh";

    /// <summary>
    /// 是否有活动的对话
    /// </summary>
    public static bool IsActive => State != null;

    /// <summary>
    /// 对话开始事件
    /// </summary>
    public static event Action<Core.DialogueScript, NPC> OnDialogueStart;

    /// <summary>
    /// 对话结束事件
    /// </summary>
    public static event Action OnDialogueEnd;

    public static event Action<Core.DialogueScript, NPC> OnDialogueReachedEnd;

    /// <summary>
    /// 段落变更事件
    /// </summary>
    public static event Action<Core.DialogueParagraph> OnParagraphChanged;

    internal static event Func<DialogueState, NPC, bool> TryRestoreState;

    /// <summary>
    /// 开始对话（通过脚本路径）
    /// </summary>
    public static bool Start(string scriptPath, NPC npc, string language = null)
    {
        try
        {
            var script = DialogueScriptLoader.Load(scriptPath);
            return Start(script, npc, language);
        }
        catch (Exception ex)
        {
            Terraria.ModLoader.ModContent.GetInstance<Luxcinder>()?.Logger?.Error(
                $"Failed to start dialogue: {scriptPath}", ex);
            return false;
        }
    }

    /// <summary>
    /// 开始对话（通过脚本对象）
    /// </summary>
    public static bool Start(Core.DialogueScript script, NPC npc, string language = null)
        => StartCore(script, npc, language, null, -1);

    internal static bool StartAt(Core.DialogueScript script, NPC npc, string paragraph, int index, string language = null)
        => StartCore(script, npc, language, paragraph, index);

    private static bool StartCore(Core.DialogueScript script, NPC npc, string language, string paragraph, int index)
    {
        if (script == null)
            return false;

        State = new DialogueState(script);
        TargetNPC = npc;

        if (!string.IsNullOrEmpty(language))
        {
            State.CurrentLanguage = language;
        }
        else
        {
            // 使用游戏语言（脚本内约定使用 two-letter 语言码：zh / en）
            string two = Terraria.Localization.LanguageManager.Instance.ActiveCulture?.CultureInfo?.TwoLetterISOLanguageName;
            State.CurrentLanguage = string.Equals(two, "zh", StringComparison.OrdinalIgnoreCase) ? "zh" : "en";
        }

        // 触发原版对话
        try
        {
            if (paragraph != null || index >= 0) State.TryRestoreParagraph(paragraph, index);
            else TryRestoreState?.Invoke(State, npc);
        }
        catch { }

        if (npc != null)
        {
            Main.npcChatText = GetCurrentText();
            Main.LocalPlayer.SetTalkNPC(npc.whoAmI);
        }

        OnDialogueStart?.Invoke(script, npc);
        OnParagraphChanged?.Invoke(State.CurrentParagraph);

        return true;
    }

    internal static bool JumpTo(string paragraph, int index)
    {
        if (State == null || !State.TryRestoreParagraph(paragraph, index)) return false;
        UpdateNPCChatText();
        OnParagraphChanged?.Invoke(State.CurrentParagraph);
        return true;
    }

    /// <summary>
    /// 选择选项
    /// </summary>
    public static bool SelectOption(int index)
    {
        if (State == null)
            return false;

        if (State.SelectOption(index))
        {
            UpdateNPCChatText();
            OnParagraphChanged?.Invoke(State.CurrentParagraph);
            return true;
        }

        return false;
    }

    /// <summary>
    /// 继续对话
    /// </summary>
    public static bool Continue()
    {
        if (State == null)
            return false;

        if (State.Continue())
        {
            UpdateNPCChatText();
            OnParagraphChanged?.Invoke(State.CurrentParagraph);
            return true;
        }

        // 对话结束
        try
        {
            OnDialogueReachedEnd?.Invoke(State.Script, TargetNPC);
        }
        catch { }

        // 瀵硅瘽缁撴潫
        Close();
        return false;
    }

    /// <summary>
    /// 关闭对话
    /// </summary>
    public static void Close()
    {
        if (State == null)
            return;

        State = null;
        TargetNPC = null;
        Main.npcChatText = "";
        Main.LocalPlayer.SetTalkNPC(-1);

        OnDialogueEnd?.Invoke();
    }

    /// <summary>
    /// 获取当前可用选项
    /// </summary>
    public static List<Core.DialogueOption> GetAvailableOptions()
    {
        return State?.GetAvailableOptions() ?? new List<Core.DialogueOption>();
    }

    /// <summary>
    /// 获取当前文本
    /// </summary>
    public static string GetCurrentText()
    {
        string text = State?.CurrentParagraph?.SayText?.Get(State.CurrentLanguage);
        if (string.IsNullOrEmpty(text))
            return " "; // 防止原版认为对话结束
        return DialogueTextFormatter.FormatForDisplay(text);
    }

    private static void UpdateNPCChatText()
    {
        Main.npcChatText = GetCurrentText();
    }
}
