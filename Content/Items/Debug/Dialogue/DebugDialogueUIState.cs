#nullable enable
using System;
using Luxcinder.Common.Systems;
using System.Collections.Generic;
using Luxcinder.Content.MainDialogueSystem.Runtime;
using Luxcinder.Content.MainDialogueSystem.Scripting;
using Luxcinder.Functions.UI.Assets;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Layout;
using Luxcinder.Functions.UI.Runtime;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug.Dialogue;

public sealed class DebugDialogueUIState : LuxUIState
{
    private const float PanelWidth = 560f;
    private const float PanelPadding = 20f;
    private const float ItemHeight = 32f;
    private const float ItemSpacing = 4f;
    private const int ItemsPerPage = 8;
    private const string ScriptExtension = ".luxscript2";

    private readonly List<int> _modNpcTypes = new();
    private readonly List<string> _scriptPaths = new();

    private LuxUIText _contextText = null!;
    private LuxUIVerticalAlign _listContainer = null!;
    private LuxUIVerticalAlign _actionContainer = null!;
    private LuxUIText _pageIndicator = null!;

    private bool _showNpcList = true;
    private int _selectedNpcType = -1;
    private int _currentPage;
    private int _totalPages = 1;

    public override void OnInitialize()
    {
        var panel = new LuxUIPanel(TextureAssets.MagicPixel, 0, 0, 0, 0);
        panel.Width.Set(PanelWidth, 0f);
        panel.Height.SetAuto(true);
        panel.SetPadding(PanelPadding);

        var content = new LuxUIVerticalAlign();
        content.Width.Set(0f, 1f);
        content.Height.SetAuto(true);

        var title = new LuxUIText(Text("Title", "便携对话调试器", "Portable Dialogue Debugger"), 1.2f)
        {
            TextColor = Color.Gold,
            MarginBottom = 8f,
        };
        content.AddChild(title);

        _contextText = new LuxUIText(string.Empty)
        {
            TextColor = Color.LightGray,
            MarginBottom = 8f,
        };
        content.AddChild(_contextText);

        _listContainer = new LuxUIVerticalAlign();
        _listContainer.Width.Set(0f, 1f);
        _listContainer.Height.SetAuto(true);
        content.AddChild(_listContainer);

        var navigation = new LuxUIHorizontalAlign();
        navigation.Width.Set(0f, 1f);
        navigation.Height.Set(32f, 0f);
        navigation.MarginTop = 10f;
        navigation.AddChild(MakeButton(Text("PrevPage", "◀ 上一页", "◀ Previous"), () => ChangePage(-1)));

        _pageIndicator = new LuxUIText("1 / 1")
        {
            TextColor = Color.White,
            MarginLeft = 16f,
            MarginRight = 16f,
        };
        navigation.AddChild(_pageIndicator);
        navigation.AddChild(MakeButton(Text("NextPage", "下一页 ▶", "Next ▶"), () => ChangePage(1)));
        content.AddChild(navigation);

        _actionContainer = new LuxUIVerticalAlign();
        _actionContainer.Width.Set(0f, 1f);
        _actionContainer.Height.SetAuto(true);
        _actionContainer.MarginTop = 8f;
        content.AddChild(_actionContainer);

        panel.AddChild(content);
        AddChild(new LuxUIAnchor(panel, new Vector2(0.5f), new Vector2(0.5f)));
    }

    public override void OnActivate()
    {
        ShowNpcList();
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (PlayerInput.Triggers.JustPressed.Inventory)
        {
            Close();
            return;
        }

        if (!_showNpcList && Main.GameUpdateCount % 30 == 0)
            RefreshContext();

        Main.LocalPlayer.mouseInterface = true;
    }

    private void ShowNpcList()
    {
        _showNpcList = true;
        _selectedNpcType = -1;
        _currentPage = 0;
        LoadModNpcTypes();
        RefreshPage();
    }

    private void SelectNpc(int npcType)
    {
        _showNpcList = false;
        _selectedNpcType = npcType;
        _currentPage = 0;
        LoadScriptPaths();
        RefreshPage();
    }

    private void LoadModNpcTypes()
    {
        _modNpcTypes.Clear();
        Mod mod = ModContent.GetInstance<global::Luxcinder.Luxcinder>();

        foreach (NPC sample in ContentSamples.NpcsByNetId.Values)
        {
            if (sample.ModNPC?.Mod == mod)
                _modNpcTypes.Add(sample.type);
        }

        _modNpcTypes.Sort((left, right) => string.Compare(
            GetNpcDisplayName(left),
            GetNpcDisplayName(right),
            StringComparison.CurrentCultureIgnoreCase));
        SetPagination(_modNpcTypes.Count);
    }

    private void LoadScriptPaths()
    {
        var allScripts = new List<string>();
        Mod mod = ModContent.GetInstance<global::Luxcinder.Luxcinder>();

        foreach (string fileName in mod.GetFileNames())
        {
            if (fileName.EndsWith(ScriptExtension, StringComparison.OrdinalIgnoreCase))
                allScripts.Add(fileName);
        }

        allScripts.Sort(StringComparer.OrdinalIgnoreCase);
        string npcName = GetNpcInternalName(_selectedNpcType);
        _scriptPaths.Clear();
        foreach (string script in allScripts)
        {
            if (script.Contains(npcName, StringComparison.OrdinalIgnoreCase))
                _scriptPaths.Add(script);
        }

        // Some scripts are shared or use a different folder name. Keep the
        // debugger usable, but make the fallback explicit in the context line.
        if (_scriptPaths.Count == 0)
            _scriptPaths.AddRange(allScripts);

        SetPagination(_scriptPaths.Count);
    }

    private void SetPagination(int itemCount)
    {
        _totalPages = Math.Max(1, (itemCount + ItemsPerPage - 1) / ItemsPerPage);
        _currentPage = Math.Clamp(_currentPage, 0, _totalPages - 1);
    }

    private void ChangePage(int delta)
    {
        int nextPage = _currentPage + delta;
        if (nextPage < 0 || nextPage >= _totalPages)
            return;

        _currentPage = nextPage;
        RefreshPage();
    }

    private void RefreshPage()
    {
        _listContainer.ClearChildren();
        _actionContainer.ClearChildren();

        if (_showNpcList)
            RefreshNpcPage();
        else
            RefreshScriptPage();

        RefreshContext();
        RefreshActions();
    }

    private void RefreshNpcPage()
    {
        if (_modNpcTypes.Count == 0)
        {
            AddEmptyRow(Text("NoModNpcs", "未找到模组 NPC。", "No mod NPCs found."));
            _pageIndicator.SetText("0 / 0");
            return;
        }

        int start = _currentPage * ItemsPerPage;
        int end = Math.Min(start + ItemsPerPage, _modNpcTypes.Count);
        for (int i = start; i < end; i++)
        {
            int npcType = _modNpcTypes[i];
            int activeCount = CountActiveInstances(npcType);
            string label = $"{GetNpcDisplayName(npcType)}  [{GetNpcInternalName(npcType)}]  ×{activeCount}";
            _listContainer.AddChild(MakeRow(label, () => SelectNpc(npcType)));
        }

        UpdatePageIndicator();
    }

    private void RefreshScriptPage()
    {
        if (_scriptPaths.Count == 0)
        {
            AddEmptyRow(Text("Empty", "未找到对话脚本。", "No dialogue scripts found."));
            _pageIndicator.SetText("0 / 0");
            return;
        }

        int start = _currentPage * ItemsPerPage;
        int end = Math.Min(start + ItemsPerPage, _scriptPaths.Count);
        for (int i = start; i < end; i++)
        {
            string packagedPath = _scriptPaths[i];
            string scriptPath = packagedPath[..^ScriptExtension.Length];
            _listContainer.AddChild(MakeRow(GetScriptDisplayPath(packagedPath), () => RunScript(scriptPath)));
        }

        UpdatePageIndicator();
    }

    private void RefreshContext()
    {
        if (_showNpcList)
        {
            _contextText.SetText(Text(
                "SelectNpc",
                "选择要调试的模组 NPC。末尾数字为当前存活实例数。",
                "Select a mod NPC. The trailing number is its active instance count."));
            return;
        }

        NPC? target = ResolveNearestTarget();
        string targetState = target == null
            ? Text("NotActive", "当前没有存活实例", "No active instance")
            : Text(
                "NearestTarget",
                "最近实例 #{0}，距离 {1:0} 像素",
                "Nearest instance #{0}, {1:0} pixels away",
                target.whoAmI,
                Vector2.Distance(Main.LocalPlayer.Center, target.Center));

        int checkpoints = Main.netMode == NetmodeID.MultiplayerClient
            ? -1
            : ModContent.GetInstance<DialogueProgressWorldSystem>().CountForNpc(_selectedNpcType);
        string checkpointState = checkpoints < 0
            ? Text("ServerStored", "断点由服务器保存", "Checkpoints stored by server")
            : Text("CheckpointCount", "{0} 个对话断点", "{0} dialogue checkpoints", checkpoints);

        string scriptScope = _scriptPaths.Count > 0 && _scriptPaths.Exists(path =>
            path.Contains(GetNpcInternalName(_selectedNpcType), StringComparison.OrdinalIgnoreCase))
            ? Text("NpcScripts", "已筛选该 NPC 脚本", "NPC-specific scripts")
            : Text("SharedScripts", "未找到专属脚本，当前显示全部脚本", "No NPC-specific scripts; showing all scripts");

        _contextText.SetText($"{GetNpcDisplayName(_selectedNpcType)} [{GetNpcInternalName(_selectedNpcType)}] · {targetState} · {checkpointState} · {scriptScope}");
    }

    private void RefreshActions()
    {
        if (!_showNpcList)
        {
            _actionContainer.AddChild(MakeButton(Text("BackToNpcList", "← 返回 NPC 列表", "← Back to NPC list"), ShowNpcList));
            _actionContainer.AddChild(MakeButton(Text("Refresh", "刷新实例状态", "Refresh instance status"), RefreshPage));
            _actionContainer.AddChild(MakeButton(Text("Spawn", "在玩家附近生成一个实例", "Spawn an instance near player"), SpawnSelectedNpc, Color.LightGreen));
            _actionContainer.AddChild(MakeButton(Text("Reset", "清除该 NPC 的全部对话断点", "Clear all dialogue checkpoints for this NPC"), ResetSelectedNpcProgress, Color.Orange));
        }

        _actionContainer.AddChild(MakeButton(Text("Close", "关闭", "Close"), Close, Color.IndianRed));
    }

    private LuxUIContainer MakeRow(string label, Action onClick)
    {
        var row = new LuxUIHorizontalAlign();
        row.Width.Set(0f, 1f);
        row.Height.Set(ItemHeight, 0f);
        row.MarginTop = ItemSpacing;

        var text = new LuxUIText("▶ " + label)
        {
            TextLayout = TextLayout.Inline,
            TextColor = Color.White,
        };
        row.AddChild(text);
        row.OnLeftClick += (_, _) =>
        {
            SoundEngine.PlaySound(SoundID.MenuTick);
            onClick();
        };
        row.OnMouseOver += (_, _) => text.TextColor = Color.Yellow;
        row.OnMouseOut += (_, _) => text.TextColor = Color.White;
        return row;
    }

    private LuxUIText MakeButton(string label, Action onClick, Color? hoverColor = null)
    {
        var button = new LuxUIText(label)
        {
            TextColor = Color.White,
            MarginTop = 2f,
            MarginBottom = 2f,
        };
        button.OnLeftClick += (_, _) =>
        {
            SoundEngine.PlaySound(SoundID.MenuTick);
            onClick();
        };
        button.OnMouseOver += (_, _) => button.TextColor = hoverColor ?? Color.Yellow;
        button.OnMouseOut += (_, _) => button.TextColor = Color.White;
        return button;
    }

    private void AddEmptyRow(string message)
    {
        _listContainer.AddChild(new LuxUIText(message) { TextColor = Color.Gray });
    }

    private void UpdatePageIndicator()
    {
        _pageIndicator.SetText($"{_currentPage + 1} / {_totalPages}");
    }

    private NPC? ResolveNearestTarget()
    {
        if (_selectedNpcType <= 0)
            return null;

        NPC? nearest = null;
        float nearestDistanceSquared = float.MaxValue;
        Vector2 playerCenter = Main.LocalPlayer.Center;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != _selectedNpcType)
                continue;

            float distanceSquared = Vector2.DistanceSquared(playerCenter, npc.Center);
            if (distanceSquared >= nearestDistanceSquared)
                continue;

            nearest = npc;
            nearestDistanceSquared = distanceSquared;
        }

        return nearest;
    }

    private static int CountActiveInstances(int npcType)
    {
        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (Main.npc[i].active && Main.npc[i].type == npcType)
                count++;
        }
        return count;
    }

    private void SpawnSelectedNpc()
    {
        if (_selectedNpcType <= 0)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            Main.NewText(Text(
                "SpawnSinglePlayerOnly",
                "[对话调试器] 生成 NPC 暂仅支持单机模式。",
                "[Dialogue Debugger] NPC spawning is currently single-player only."), Color.Orange);
            return;
        }

        Player player = Main.LocalPlayer;
        Vector2 spawnPosition = player.Bottom + new Vector2(player.direction * 160f, 0f);
        int npcIndex = NPC.NewNPC(player.GetSource_FromThis(), (int)spawnPosition.X, (int)spawnPosition.Y, _selectedNpcType);
        if (npcIndex < 0 || npcIndex >= Main.maxNPCs)
        {
            Main.NewText(Text("SpawnFailed", "[对话调试器] NPC 生成失败。", "[Dialogue Debugger] Failed to spawn NPC."), Color.Red);
            return;
        }

        Main.npc[npcIndex].netUpdate = true;
        Main.NewText(Text(
            "Spawned",
            "[对话调试器] 已生成 {0}，实例 #{1}。",
            "[Dialogue Debugger] Spawned {0} as instance #{1}.",
            GetNpcDisplayName(_selectedNpcType),
            npcIndex), Color.LightGreen);
        RefreshPage();
    }

    private void ResetSelectedNpcProgress()
    {
        if (_selectedNpcType <= 0)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            Main.NewText(Text(
                "ResetSinglePlayerOnly",
                "[对话调试器] 通用断点重置暂仅支持单机模式。",
                "[Dialogue Debugger] Generic checkpoint reset is currently single-player only."), Color.Orange);
            return;
        }

        int removed = ModContent.GetInstance<DialogueProgressWorldSystem>().ClearAllForNpc(_selectedNpcType);
        DialogueProgressSystem.ResetClientStateForNpc(_selectedNpcType);
        Main.NewText(Text(
            "ResetDone",
            "[对话调试器] 已清除 {0} 个对话断点。",
            "[Dialogue Debugger] Cleared {0} dialogue checkpoints.",
            removed), Color.LightGreen);
        RefreshContext();
    }

    private void RunScript(string scriptPath)
    {
        NPC? target = ResolveNearestTarget();
        if (target == null)
        {
            Main.NewText(Text(
                "NoTargetNpc",
                "[对话调试器] 所选 NPC 当前没有存活实例。",
                "[Dialogue Debugger] The selected NPC has no active instance."), Color.Red);
            RefreshContext();
            return;
        }

        DialogueScriptLoader.ClearCache();
        if (!DialogueAPI.Start(scriptPath, target))
        {
            Main.NewText(Text(
                "StartFailed",
                "[对话调试器] 脚本启动失败：{0}",
                "[Dialogue Debugger] Failed to start script: {0}",
                scriptPath), Color.Red);
            return;
        }

        Close();
        Main.NewText(Text(
            "Started",
            "[对话调试器] 已为 {0} 启动：{1}",
            "[Dialogue Debugger] Started for {0}: {1}",
            target.FullName,
            scriptPath), Color.LightGreen);
    }

    private static string GetNpcDisplayName(int npcType)
    {
        return ContentSamples.NpcsByNetId.TryGetValue(npcType, out NPC? sample)
            ? sample.ModNPC?.DisplayName.Value ?? sample.FullName
            : npcType.ToString();
    }

    private static string GetNpcInternalName(int npcType)
    {
        return ContentSamples.NpcsByNetId.TryGetValue(npcType, out NPC? sample)
            ? sample.ModNPC?.Name ?? npcType.ToString()
            : npcType.ToString();
    }

    private static string GetScriptDisplayPath(string packagedPath)
    {
        string path = packagedPath[..^ScriptExtension.Length];
        const string contentPrefix = "Content/NPCs/";
        return path.StartsWith(contentPrefix, StringComparison.OrdinalIgnoreCase)
            ? path[contentPrefix.Length..]
            : path;
    }

    private static void Close()
    {
        LuxUIManagerSystem.SetActive<DebugDialogueLayer>(false);
    }

    private static string Text(string suffix, string fallbackZh, string fallbackEn, params object[] args)
    {
        string key = "Mods.Luxcinder.Debug.DialogueDebugger." + suffix;
        string localized = Language.GetTextValue(key, args);
        if (!string.IsNullOrWhiteSpace(localized) && !string.Equals(localized, key, StringComparison.Ordinal))
            return localized;

        string fallback = LuxcinderLanguageSystem.CultureName.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? fallbackZh
            : fallbackEn;
        return args.Length > 0 ? string.Format(fallback, args) : fallback;
    }
}
