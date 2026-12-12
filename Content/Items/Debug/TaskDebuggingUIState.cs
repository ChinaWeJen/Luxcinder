using System;
using Luxcinder.Common.Systems;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Content.MainDialogueSystem.UI;
using Luxcinder.Functions.Features.Missions.API;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Runtime;
using Luxcinder.Functions.Networking;
using Luxcinder.Content.MainDialogueSystem.Runtime;
using Luxcinder.Functions.UI.Runtime;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Layout;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

/// <summary>
/// 任务调试面板：用于快速重置/切换任务状态，避免“卡进度 / UI 卡死”。
/// </summary>
public sealed class TaskDebuggingUIState : LuxUIState
{
    private static readonly Color ButtonHoverColor = new(154, 149, 232);

    private static string GetText(string key, string fallbackZh, string fallbackEn, params object[] args)
    {
        bool isZh = LuxcinderLanguageSystem.CultureName.StartsWith("zh");
        string fallback = isZh ? fallbackZh : fallbackEn;
        string value = Language.GetTextValue(key, args);
        if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
            return args != null && args.Length > 0 ? string.Format(fallback, args) : fallback;
        return value;
    }

    private Asset<Texture2D> _panelTexture;
    private LuxUIPanel _panel;

    private LuxUIText _infoText;
    private LuxUIText _selectedText;
    private LuxUIText _feedbackText;
    private LuxUIVerticalAlign _missionList;

    private string _selectedMissionId;
    private readonly List<(string Id, LuxUIText Text)> _missionEntries = new();

    public override void OnInitialize()
    {
        _panelTexture = ModContent.Request<Texture2D>(DialogueAssetPaths.DialoguePanel, AssetRequestMode.ImmediateLoad);

        _panel = new LuxUIPanel(_panelTexture, 32, 32, 32, 32);
        _panel.Width.Set(720, 0f);
        _panel.Height.SetAuto(true);
        _panel.SetPadding(24f);
        _panel.OverflowHidden = true;

        var anchor = new LuxUIAnchor(_panel, Vector2.One * 0.5f, Vector2.One * 0.5f);
        AddChild(anchor);

        var root = new LuxUIVerticalAlign();
        root.Width.Set(0, 1f);
        root.Height.SetAuto(true);
        _panel.AddChild(root);

        var title = new LuxUIText(GetText("Mods.Luxcinder.Debug.TaskDebugger.Title", "任务调试面板", "Mission Debug Panel"));
        title.Width.Set(0, 1f);
        title.TextColor = Color.Gold;
        root.AddChild(title);

        _infoText = new LuxUIText("");
        _infoText.Width.Set(0, 1f);
        _infoText.TextLayout = TextLayout.AutoWrap;
        _infoText.MarginTop = 8f;
        root.AddChild(_infoText);

        _selectedText = new LuxUIText("");
        _selectedText.Width.Set(0, 1f);
        _selectedText.TextLayout = TextLayout.AutoWrap;
        _selectedText.MarginTop = 10f;
        root.AddChild(_selectedText);

        // 操作按钮（文本按钮：简单、稳定）
        var actions = new LuxUIHorizontalAlign(autoHeight: true);
        actions.Width.Set(0, 1f);
        actions.Height.SetAuto(true);
        actions.MarginTop = 10f;
        root.AddChild(actions);

        actions.AddChild(MakeButton(GetText("Mods.Luxcinder.Debug.TaskDebugger.Button.ResetMissionsOnly", "重置任务", "Reset missions"), ResetMissionsOnly));
        actions.AddChild(MakeSpacer(18f));
        actions.AddChild(MakeButton(GetText("Mods.Luxcinder.Debug.TaskDebugger.Button.ResetRaniaDialogue", "重置 Rania 对话", "Reset Rania dialogue"), ResetRaniaDialogueProgress));
        actions.AddChild(MakeSpacer(18f));
        actions.AddChild(MakeButton(GetText("Mods.Luxcinder.Debug.TaskDebugger.Button.ResetAllRania", "全部重置", "Reset all"), ResetAllRaniaProgress, hover: Color.Orange));

        var actions2 = new LuxUIHorizontalAlign(autoHeight: true);
        actions2.Width.Set(0, 1f);
        actions2.Height.SetAuto(true);
        actions2.MarginTop = 10f;
        root.AddChild(actions2);

        actions2.AddChild(MakeButton(GetText("Mods.Luxcinder.Debug.TaskDebugger.Button.SetJustAccepted", "设为刚接取（弹出任务 UI）", "Set as just accepted (show UI)"), SetSelectedAsJustAccepted));
        actions2.AddChild(MakeSpacer(18f));
        actions2.AddChild(MakeButton(GetText("Mods.Luxcinder.Debug.TaskDebugger.Button.SetNotAccepted", "设为未接取", "Set to not accepted"), () => SetSelectedStatus(MissionStatus.NotAccepted)));
        actions2.AddChild(MakeSpacer(18f));
        actions2.AddChild(MakeButton(GetText("Mods.Luxcinder.Debug.TaskDebugger.Button.SetCanComplete", "设为可交付", "Set to ready to turn in"), () => SetSelectedStatus(MissionStatus.CanComplete)));
        actions2.AddChild(MakeSpacer(18f));
        actions2.AddChild(MakeButton(GetText("Mods.Luxcinder.Debug.TaskDebugger.Button.SetCompleted", "设为已完成（不发奖励）", "Set to completed (no rewards)"), () => SetSelectedStatus(MissionStatus.Completed)));

        var actions3 = new LuxUIHorizontalAlign(autoHeight: true);
        actions3.Width.Set(0, 1f);
        actions3.Height.SetAuto(true);
        actions3.MarginTop = 10f;
        root.AddChild(actions3);

        actions3.AddChild(MakeButton(GetText("Mods.Luxcinder.Debug.TaskDebugger.Button.ResetRaniaFlags", "仅重置 Rania 世界 Flag", "Reset Rania world flags only"), ResetRaniaFlags));
        actions3.AddChild(MakeSpacer(18f));
        actions3.AddChild(MakeButton(GetText("Mods.Luxcinder.Debug.TaskDebugger.Button.ToggleStoryIndicator", "切换世界剧情提示", "Toggle world story indicator"), ToggleStoryIndicator));
        actions3.AddChild(MakeSpacer(18f));
        actions3.AddChild(MakeButton(GetText("Mods.Luxcinder.Debug.TaskDebugger.Button.Close", "关闭", "Close"), () => LuxUIManagerSystem.SetActive<TaskDebuggingLayer>(false), hover: Color.Red));

        var messengerActions = new LuxUIHorizontalAlign(autoHeight: true);
        messengerActions.Width.Set(0, 1f);
        messengerActions.Height.SetAuto(true);
        messengerActions.MarginTop = 10f;
        root.AddChild(messengerActions);

        messengerActions.AddChild(MakeButton(GetText("Mods.Luxcinder.Debug.TaskDebugger.Button.AddGloomMessenger", "添加幽光行者（重播动画）", "Add Gloom Messenger (replay animation)"), AddGloomMessenger, hover: Color.LightGreen));
        messengerActions.AddChild(MakeSpacer(18f));
        messengerActions.AddChild(MakeButton(GetText("Mods.Luxcinder.Debug.TaskDebugger.Button.RemoveGloomMessenger", "移除幽光行者", "Remove Gloom Messenger"), RemoveGloomMessenger, hover: Color.OrangeRed));

        _feedbackText = new LuxUIText("");
        _feedbackText.Width.Set(0, 1f);
        _feedbackText.TextLayout = TextLayout.AutoWrap;
        _feedbackText.MarginTop = 8f;
        _feedbackText.TextColor = Color.LightGreen;
        root.AddChild(_feedbackText);

        var listTitle = new LuxUIText(GetText("Mods.Luxcinder.Debug.TaskDebugger.ListTitle", "任务列表（点选）", "Mission list (click to select)"));
        listTitle.Width.Set(0, 1f);
        listTitle.MarginTop = 14f;
        listTitle.TextColor = Color.White;
        root.AddChild(listTitle);

        _missionList = new LuxUIVerticalAlign();
        _missionList.Width.Set(0, 1f);
        _missionList.Height.SetAuto(true);
        _missionList.MarginTop = 6f;
        root.AddChild(_missionList);
    }

    public override void OnActivate()
    {
        Refresh();
        base.OnActivate();
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        // 单击 ESC 关闭调试面板（不干扰任务 UI 的“连按 ESC 退出”）
        if (PlayerInput.Triggers.JustPressed.Inventory)
        {
            LuxUIManagerSystem.SetActive<TaskDebuggingLayer>(false);
            return;
        }

        // 防止鼠标穿透（避免点按钮时误操作游戏）
        if (_panel?.IsMouseHovering == true)
            Main.LocalPlayer.mouseInterface = true;

        UpdateInfoText();
        UpdateMissionEntryColors();
    }

    private void Refresh()
    {
        _missionEntries.Clear();
        _missionList.ClearChildren();

        var ids = MissionRegistry.AllMissionIds?.OrderBy(x => x, StringComparer.Ordinal).ToList() ?? new List<string>();
        if (ids.Count == 0)
        {
            var empty = new LuxUIText(GetText("Mods.Luxcinder.Debug.TaskDebugger.Empty", "（没有已注册的任务）", "(No missions registered)"));
            empty.Width.Set(0, 1f);
            empty.TextColor = Color.Gray;
            _missionList.AddChild(empty);
            return;
        }

        foreach (string id in ids)
        {
            if (string.IsNullOrWhiteSpace(id))
                continue;

            var line = new LuxUIText(id);
            line.Width.Set(0, 1f);
            line.MarginTop = 2f;

            line.OnLeftClick += (evt, elem) =>
            {
                _selectedMissionId = id;
                SoundEngine.PlaySound(SoundID.MenuTick);
            };
            line.OnMouseOver += (evt, elem) =>
            {
                if (elem is LuxUIText t && !string.Equals(id, _selectedMissionId, StringComparison.Ordinal))
                    t.TextColor = ButtonHoverColor;
            };
            line.OnMouseOut += (evt, elem) =>
            {
                // 颜色在 UpdateMissionEntryColors 里统一刷新
            };

            _missionEntries.Add((id, line));
            _missionList.AddChild(line);

            // 默认选中第一个
            _selectedMissionId ??= id;
        }

        UpdateInfoText();
        UpdateMissionEntryColors();
    }

    private void UpdateInfoText()
    {
        string mode = Main.netMode switch
        {
            NetmodeID.SinglePlayer => GetText("Mods.Luxcinder.Debug.TaskDebugger.Mode.SinglePlayer", "单机", "Single player"),
            NetmodeID.MultiplayerClient => GetText("Mods.Luxcinder.Debug.TaskDebugger.Mode.MultiplayerClient", "多人客户端", "Multiplayer client"),
            NetmodeID.Server => GetText("Mods.Luxcinder.Debug.TaskDebugger.Mode.Server", "服务器", "Server"),
            _ => Main.netMode.ToString(),
        };

        string dialogueProgress = Main.netMode == NetmodeID.MultiplayerClient
            ? GetText("Mods.Luxcinder.Debug.TaskDebugger.DialogueProgress.Server", "Rania 对话断点：存储于服务器", "Rania dialogue checkpoints: stored on server")
            : GetText(
                "Mods.Luxcinder.Debug.TaskDebugger.DialogueProgress.Count",
                "Rania 对话断点：{0} 条",
                "Rania dialogue checkpoints: {0}",
                ModContent.GetInstance<DialogueProgressWorldSystem>().CountForNpc(ModContent.NPCType<Rania>()));

        _infoText.SetText(GetText(
            "Mods.Luxcinder.Debug.TaskDebugger.Info",
            "模式：{0}\n{1}\n提示：多人模式下，“重置/强制状态”需要主机权限；若无效请用主机执行。",
            "Mode: {0}\n{1}\nHint: In multiplayer, reset/force actions require host authority; if it does nothing, run it on the host.",
            mode,
            dialogueProgress));

        if (string.IsNullOrWhiteSpace(_selectedMissionId))
        {
            _selectedText.SetText(GetText("Mods.Luxcinder.Debug.TaskDebugger.SelectedNone", "当前选择：无", "Selected: none"));
            return;
        }

        var mission = MissionAPI.Get(_selectedMissionId);
        var st = mission?.Status ?? MissionStatus.NotAccepted;
        string statusText = st.ToString();
        _selectedText.SetText(GetText("Mods.Luxcinder.Debug.TaskDebugger.Selected", "当前选择：{0}（状态：{1}）", "Selected: {0} (Status: {1})", _selectedMissionId, statusText));
    }

    private void UpdateMissionEntryColors()
    {
        for (int i = 0; i < _missionEntries.Count; i++)
        {
            var (id, text) = _missionEntries[i];
            if (text == null)
                continue;

            if (string.Equals(id, _selectedMissionId, StringComparison.Ordinal))
            {
                text.TextColor = ButtonHoverColor;
                continue;
            }

            var mission = MissionAPI.Get(id);
            text.TextColor = mission?.Status switch
            {
                MissionStatus.InProgress => Color.White,
                MissionStatus.CanComplete => Color.LightGreen,
                MissionStatus.Completed => Color.Gray,
                MissionStatus.Rejected => Color.OrangeRed,
                _ => Color.Silver
            };
        }
    }

    private LuxUIContainer MakeSpacer(float width)
    {
        var spacer = new LuxUIContainer();
        spacer.Width.Set(width, 0f);
        spacer.Height.Set(1f, 0f);
        spacer.IgnoresMouseInteraction = true;
        return spacer;
    }

    private LuxUIText MakeButton(string label, Action onClick, Color? hover = null)
    {
        var btn = new LuxUIText(label);
        btn.MarginTop = 2f;
        btn.MarginBottom = 2f;
        btn.TextColor = Color.White;
        btn.OnLeftClick += (evt, elem) =>
        {
            SoundEngine.PlaySound(SoundID.MenuTick);
            onClick?.Invoke();
        };
        btn.OnMouseOver += (evt, elem) =>
        {
            btn.TextColor = hover ?? ButtonHoverColor;
        };
        btn.OnMouseOut += (evt, elem) =>
        {
            btn.TextColor = Color.White;
        };
        return btn;
    }

    private void CloseMissionUIs()
    {
        global::Luxcinder.Functions.Features.GloomMessenger.GloomMessengerSystem.CloseRecordPanel();
    }

    private void ResetMissionsOnly()
    {
        CloseMissionUIs();

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            LuxNet.RequestDebugMissionResetAll(ModContent.GetInstance<Luxcinder>());
            LuxNet.RequestMissionSyncAll(ModContent.GetInstance<Luxcinder>());
            SetFeedback(GetText(
                "Mods.Luxcinder.Debug.TaskDebugger.Feedback.MissionsRequested",
                "已请求服务器重置任务。",
                "Requested the server to reset missions."));
            return;
        }

        ModContent.GetInstance<MissionWorldSystem>().DebugResetAllMissions();
        SetFeedback(GetText("Mods.Luxcinder.Debug.TaskDebugger.Feedback.MissionsReset", "任务重置已执行。", "Mission reset executed."));
        Refresh();
    }

    private void ResetAllRaniaProgress()
    {
        // 必须先关闭旧对话。否则后续状态清理期间，当前段落仍可能继续推进并重新写入任务或断点。
        CloseCurrentRaniaDialogue();
        ResetMissionsOnly();
        ResetRaniaFlags();
        ResetRaniaDialogueProgress();
        SetFeedback(Main.netMode == NetmodeID.MultiplayerClient
            ? GetText(
                "Mods.Luxcinder.Debug.TaskDebugger.Feedback.AllRequested",
                "已请求服务器重置任务、Rania 世界 Flag 与全部 Rania 对话断点。",
                "Requested the server to reset missions, Rania world flags, and all Rania dialogue checkpoints.")
            : GetText(
                "Mods.Luxcinder.Debug.TaskDebugger.Feedback.AllReset",
                "已重置任务、Rania 世界 Flag 与全部 Rania 对话断点。",
                "Missions, Rania world flags, and all Rania dialogue checkpoints were reset."));
    }

    private void ResetRaniaFlags()
    {
        // 单机/服务器才能改世界 Flag，多人客户端需要请求服务器
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            LuxNet.RequestDebugResetRaniaFlags(ModContent.GetInstance<Luxcinder>());
            SetFeedback(GetText(
                "Mods.Luxcinder.Debug.TaskDebugger.Feedback.RaniaFlagsRequested",
                "已请求服务器重置 Rania 世界 Flag。",
                "Requested the server to reset Rania world flags."));
            return;
        }

        TaskDebugActions.ResetRaniaWorldFlags();
        SetFeedback(GetText("Mods.Luxcinder.Debug.TaskDebugger.Feedback.RaniaFlagsReset", "Rania 世界 Flag 已重置。", "Rania world flags were reset."));

        if (Main.netMode == NetmodeID.Server)
        {
            // 主动推送世界数据，避免客户端仍显示旧 Flag（调试用，性能无所谓）
            NetMessage.SendData(MessageID.WorldData);
        }
    }

    private void ResetRaniaDialogueProgress()
    {
        int raniaType = ModContent.NPCType<Rania>();
        CloseCurrentRaniaDialogue();

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            LuxNet.RequestDebugResetRaniaDialogue(ModContent.GetInstance<Luxcinder>());
            SetFeedback(GetText(
                "Mods.Luxcinder.Debug.TaskDebugger.Feedback.RaniaDialogueRequested",
                "已请求服务器清除全部 Rania 对话断点，并关闭当前 Rania 对话。",
                "Requested the server to clear all Rania dialogue checkpoints and closed the current Rania dialogue."));
            return;
        }

        int removed = ModContent.GetInstance<DialogueProgressWorldSystem>().ClearAllForNpc(raniaType);
        if (Main.netMode == NetmodeID.Server)
            LuxNet.BroadcastDebugRaniaDialogueReset(ModContent.GetInstance<Luxcinder>());

        SetFeedback(GetText(
            "Mods.Luxcinder.Debug.TaskDebugger.Feedback.RaniaDialogueReset",
            "已清除 {0} 条 Rania 对话断点，并关闭当前 Rania 对话。",
            "Cleared {0} Rania dialogue checkpoints and closed the current Rania dialogue.",
            removed));
    }

    private static void CloseCurrentRaniaDialogue()
    {
        DialogueProgressSystem.ResetClientStateForNpc(ModContent.NPCType<Rania>());
    }

    private void AddGloomMessenger()
    {
        TaskDebugActions.AddGloomMessenger(Main.LocalPlayer);
        SetFeedback(GetText(
            "Mods.Luxcinder.Debug.TaskDebugger.Feedback.GloomMessengerAdded",
            "幽光行者已添加，生长动画已从头播放。",
            "Gloom Messenger added; the growth animation restarted."));
    }

    private void RemoveGloomMessenger()
    {
        TaskDebugActions.RemoveGloomMessenger(Main.LocalPlayer);
        SetFeedback(GetText(
            "Mods.Luxcinder.Debug.TaskDebugger.Feedback.GloomMessengerRemoved",
            "幽光行者已移除；对话历史与已读记录已保留。",
            "Gloom Messenger removed; dialogue history and seen-message records were preserved."));
    }

    private void ToggleStoryIndicator()
    {
        var world = ModContent.GetInstance<MissionWorldSystem>();
        bool enabled = !world.HasStartedStory;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            LuxNet.RequestDebugSetStoryIndicator(ModContent.GetInstance<Luxcinder>(), enabled);
            SetFeedback(GetText(
                "Mods.Luxcinder.Debug.TaskDebugger.Feedback.StoryIndicatorRequested",
                "已请求服务器切换世界剧情提示。",
                "Requested the server to toggle the world story indicator."));
            return;
        }

        world.DebugSetStoryIndicator(enabled);
        SetFeedback(enabled
            ? GetText("Mods.Luxcinder.Debug.TaskDebugger.Feedback.StoryIndicatorEnabled", "世界剧情提示已开启。", "World story indicator enabled.")
            : GetText("Mods.Luxcinder.Debug.TaskDebugger.Feedback.StoryIndicatorDisabled", "世界剧情提示已关闭。", "World story indicator disabled."));
    }

    private void SetFeedback(string text)
    {
        _feedbackText?.SetText(text ?? string.Empty);
    }

    private void SetSelectedAsJustAccepted()
    {
        if (string.IsNullOrWhiteSpace(_selectedMissionId))
            return;

        CloseMissionUIs();

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            LuxNet.RequestDebugMissionSetJustAccepted(ModContent.GetInstance<Luxcinder>(), _selectedMissionId);
            SetFeedback(GetText(
                "Mods.Luxcinder.Debug.TaskDebugger.Feedback.MissionRequested",
                "已请求服务器将任务 {0} 设为刚接取。",
                "Requested the server to set mission {0} as just accepted.",
                _selectedMissionId));
            return;
        }

        // 先确保“未接取”，再接取，模拟“刚接收”的时刻
        SetSelectedStatus(MissionStatus.NotAccepted);
        ModContent.GetInstance<MissionWorldSystem>().TryAccept(_selectedMissionId, Main.myPlayer, bypassAccessRule: true);
        SetFeedback(GetText(
            "Mods.Luxcinder.Debug.TaskDebugger.Feedback.MissionAccepted",
            "任务 {0} 已设为刚接取。",
            "Mission {0} was set as just accepted.",
            _selectedMissionId));
        Refresh();
    }

    private void SetSelectedStatus(MissionStatus status)
    {
        if (string.IsNullOrWhiteSpace(_selectedMissionId))
        {
            SetFeedback(GetText(
                "Mods.Luxcinder.Debug.TaskDebugger.Feedback.NoMissionSelected",
                "请先在列表中选中一个任务。",
                "Select a mission first."));
            return;
        }

        SetMissionStatus(_selectedMissionId, status);
    }

    private void SetMissionStatus(string missionId, MissionStatus status)
    {
        CloseMissionUIs();

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            LuxNet.RequestDebugMissionSetStatus(ModContent.GetInstance<Luxcinder>(), missionId, status);
            LuxNet.RequestMissionSyncAll(ModContent.GetInstance<Luxcinder>());
            SetFeedback(GetText(
                "Mods.Luxcinder.Debug.TaskDebugger.Feedback.StatusRequested",
                "已请求服务器将任务 {0} 设为 {1}。",
                "Requested the server to set mission {0} to {1}.",
                missionId,
                status));
            return;
        }

        ModContent.GetInstance<MissionWorldSystem>()
            .DebugSetMissionStatus(missionId, status, requestClient: -1);
        SetFeedback(GetText(
            "Mods.Luxcinder.Debug.TaskDebugger.Feedback.StatusChanged",
            "任务 {0} 已设为 {1}。",
            "Mission {0} was set to {1}.",
            missionId,
            status));
        Refresh();
    }
}
