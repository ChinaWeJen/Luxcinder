using System.Collections.Generic;
using Luxcinder.Functions.NPCChat2.Runtime;
using Luxcinder.Functions.UISystem;
using Luxcinder.Functions.UISystem.UICore;
using Luxcinder.Functions.UISystem.UINodes;
using Luxcinder.Functions.UISystem.UINodes.Layout;
using Luxcinder.Functions.UISystem.Utils;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

/// <summary>
/// 调试对话脚本选择器 UI 状态
/// </summary>
public class DebugDialogueUIState : LuxUIState
{
    private const float PanelWidth = 460f;
    private const float PanelPadding = 20f;
    private const float ItemHeight = 32f;
    private const float ItemSpacing = 4f;
    private const int ItemsPerPage = 8;

    private LuxUIVertialAlign _listContainer;
    private LuxUIText _pageIndicator;
    private NPC _targetNPC;
    private List<string> _allScriptPaths = new();
    private int _currentPage = 0;
    private int _totalPages = 1;

    private static string GetText(string key, string fallbackZh, string fallbackEn, params object[] args)
    {
        bool isZh = Language.ActiveCulture.Name.StartsWith("zh");
        string fallback = isZh ? fallbackZh : fallbackEn;
        string value = Language.GetTextValue(key, args);
        if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
            return args != null && args.Length > 0 ? string.Format(fallback, args) : fallback;
        return value;
    }

    /// <summary>
    /// 设置目标 NPC
    /// </summary>
    public void SetNPC(NPC npc)
    {
        _targetNPC = npc;
    }

    public override void OnInitialize()
    {
        // 背景面板（使用默认纹理）
        var panel = new LuxUIPanel(Terraria.GameContent.TextureAssets.MagicPixel, 0, 0, 0, 0);
        panel.Width.Set(PanelWidth, 0);
        panel.Height.SetAuto(true);
        panel.SetPadding(PanelPadding);

        // 居中放置
        var anchor = new LuxUIAnchor(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        // 内容垂直布局
        var contentContainer = new LuxUIVertialAlign();
        contentContainer.Width.Set(0, 1f);
        contentContainer.Height.SetAuto(true);

        // 标题
        var title = new LuxUIText(GetText("Mods.Luxcinder.Debug.DialogueDebugger.Title", "对话脚本调试器", "Dialogue Script Debugger"), 1.2f);
        title.TextColor = Color.Gold;
        title.MarginBottom = 12f;
        contentContainer.AddChild(title);

        // 脚本列表容器
        _listContainer = new LuxUIVertialAlign();
        _listContainer.Width.Set(0, 1f);
        _listContainer.Height.SetAuto(true);
        contentContainer.AddChild(_listContainer);

        // 翻页导航栏
        var navBar = new LuxUIHorizontalAlign();
        navBar.Width.Set(0, 1f);
        navBar.Height.Set(32f, 0);
        navBar.MarginTop = 12f;

        var prevBtn = new LuxUIText(GetText("Mods.Luxcinder.Debug.DialogueDebugger.PrevPage", "◀ 上一页", "◀ Previous"));
        prevBtn.TextColor = new Color(180, 180, 180);
        prevBtn.OnLeftClick += (evt, elem) => { ChangePage(-1); };
        prevBtn.OnMouseOver += (evt, elem) => ((LuxUIText)elem).TextColor = Color.Yellow;
        prevBtn.OnMouseOut += (evt, elem) => ((LuxUIText)elem).TextColor = new Color(180, 180, 180);
        navBar.AddChild(prevBtn);

        _pageIndicator = new LuxUIText("1 / 1");
        _pageIndicator.TextColor = Color.White;
        _pageIndicator.MarginLeft = 16f;
        _pageIndicator.MarginRight = 16f;
        navBar.AddChild(_pageIndicator);

        var nextBtn = new LuxUIText(GetText("Mods.Luxcinder.Debug.DialogueDebugger.NextPage", "下一页 ▶", "Next ▶"));
        nextBtn.TextColor = new Color(180, 180, 180);
        nextBtn.OnLeftClick += (evt, elem) => { ChangePage(1); };
        nextBtn.OnMouseOver += (evt, elem) => ((LuxUIText)elem).TextColor = Color.Yellow;
        nextBtn.OnMouseOut += (evt, elem) => ((LuxUIText)elem).TextColor = new Color(180, 180, 180);
        navBar.AddChild(nextBtn);

        contentContainer.AddChild(navBar);

        // 关闭按钮
        var closeBtn = new LuxUIText(GetText("Mods.Luxcinder.Debug.DialogueDebugger.Close", "[ 关闭 ]", "[ Close ]"));
        closeBtn.TextColor = new Color(200, 200, 200);
        closeBtn.MarginTop = 12f;
        closeBtn.OnLeftClick += (evt, elem) => LuxUISystem.SetActive<DebugDialogueLayer>(false);
        closeBtn.OnMouseOver += (evt, elem) => ((LuxUIText)elem).TextColor = Color.Red;
        closeBtn.OnMouseOut += (evt, elem) => ((LuxUIText)elem).TextColor = new Color(200, 200, 200);
        contentContainer.AddChild(closeBtn);

        panel.AddChild(contentContainer);
        AddChild(anchor);
    }

    /// <summary>
    /// 激活时刷新脚本列表
    /// </summary>
    public override void OnActivate()
    {
        _currentPage = 0;
        LoadScriptPaths();
        RefreshPage();
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        // ESC 关闭
        if (PlayerInput.Triggers.JustPressed.Inventory)
        {
            LuxUISystem.SetActive<DebugDialogueLayer>(false);
            return;
        }

        // 阻止鼠标穿透
        Main.LocalPlayer.mouseInterface = true;
    }

    /// <summary>
    /// 加载全部脚本路径
    /// </summary>
    private void LoadScriptPaths()
    {
        Mod mod = Terraria.ModLoader.ModContent.GetInstance<global::Luxcinder.Luxcinder>();
        _allScriptPaths = GetDialogueScriptPaths(mod);
        _totalPages = System.Math.Max(1, (_allScriptPaths.Count + ItemsPerPage - 1) / ItemsPerPage);
    }

    /// <summary>
    /// 翻页
    /// </summary>
    private void ChangePage(int delta)
    {
        int newPage = _currentPage + delta;
        if (newPage >= 0 && newPage < _totalPages)
        {
            _currentPage = newPage;
            RefreshPage();
        }
    }

    /// <summary>
    /// 刷新当前页的脚本列表
    /// </summary>
    private void RefreshPage()
    {
        _listContainer.ClearChildren();

        if (_allScriptPaths.Count == 0)
        {
            var empty = new LuxUIText(GetText("Mods.Luxcinder.Debug.DialogueDebugger.Empty", "（未找到脚本文件）", "(No scripts found)"));
            empty.TextColor = Color.Gray;
            _listContainer.AddChild(empty);
            _pageIndicator?.SetText("0 / 0");
            return;
        }

        int start = _currentPage * ItemsPerPage;
        int end = System.Math.Min(start + ItemsPerPage, _allScriptPaths.Count);

        for (int i = start; i < end; i++)
        {
            var path = _allScriptPaths[i];

            // 显示名：去掉目录前缀和扩展名
            string displayName = path;
            int lastSlash = path.LastIndexOf('/');
            if (lastSlash >= 0)
                displayName = path.Substring(lastSlash + 1);
            if (displayName.EndsWith(".luxscript2"))
                displayName = displayName.Substring(0, displayName.Length - ".luxscript2".Length);

            string scriptPath = path.EndsWith(".luxscript2")
                ? path.Substring(0, path.Length - ".luxscript2".Length)
                : path;

            var item = CreateScriptItem(displayName, scriptPath);
            _listContainer.AddChild(item);
        }

        _pageIndicator?.SetText($"{_currentPage + 1} / {_totalPages}");
    }

    /// <summary>
    /// 枚举 Mod 内的对话脚本文件
    /// </summary>
    private List<string> GetDialogueScriptPaths(Mod mod)
    {
        var result = new List<string>();
        const string prefix = "Content/NPCs/TownNPCs/Siay/Dialogues/";

        foreach (var fileName in mod.GetFileNames())
        {
            if (fileName.StartsWith(prefix) && fileName.EndsWith(".luxscript2"))
            {
                result.Add(fileName);
            }
        }

        result.Sort();
        return result;
    }

    /// <summary>
    /// 创建单个脚本按钮
    /// </summary>
    private LuxUIContainer CreateScriptItem(string displayName, string scriptPath)
    {
        var container = new LuxUIHorizontalAlign();
        container.Width.Set(0, 1f);
        container.Height.Set(ItemHeight, 0);
        container.MarginTop = ItemSpacing;

        var text = new LuxUIText("▸ " + displayName);
        text.TextLayout = TextLayout.Inline;
        text.TextColor = Color.White;
        container.AddChild(text);

        container.OnLeftClick += (evt, elem) => RunScript(scriptPath);
        container.OnMouseOver += (evt, elem) => text.TextColor = Color.Yellow;
        container.OnMouseOut += (evt, elem) => text.TextColor = Color.White;

        return container;
    }

    /// <summary>
    /// 运行选中的脚本
    /// </summary>
    private void RunScript(string scriptPath)
    {
        // 关闭调试 UI
        LuxUISystem.SetActive<DebugDialogueLayer>(false);

        if (_targetNPC == null)
        {
            Main.NewText(GetText("Mods.Luxcinder.Debug.DialogueDebugger.NoTargetNpc", "[调试器] 没有目标 NPC", "[Debugger] No target NPC"), Color.Red);
            return;
        }

        // 清除脚本缓存以确保加载最新版本
        Functions.NPCChat2.DialogueScripting.DialogueScriptLoader.ClearCache();

        // 启动对话
        if (!DialogueAPI.Start(scriptPath, _targetNPC))
        {
            Main.NewText(GetText("Mods.Luxcinder.Debug.DialogueDebugger.StartFailed", "[调试器] 脚本启动失败：{0}", "[Debugger] Failed to start script: {0}", scriptPath), Color.Red);
        }
        else
        {
            Main.NewText(GetText("Mods.Luxcinder.Debug.DialogueDebugger.Started", "[调试器] 已启动：{0}", "[Debugger] Started: {0}", scriptPath), Color.Green);
        }
    }
}
