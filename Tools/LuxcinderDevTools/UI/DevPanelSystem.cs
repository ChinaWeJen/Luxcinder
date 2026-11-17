using System.Text.Json;
using LuxcinderDevTools.Adapters;
using LuxcinderDevTools.Reload;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;

namespace LuxcinderDevTools.UI;

public sealed class DevPanelSystem : ModSystem
{
    internal static DevPanelSystem Instance { get; private set; }
    private UserInterface _interface;
    private DevPanel _panel;
    private ModKeybind _toggle;
    internal bool Visible { get; private set; }
    internal string LastMessage { get; private set; } = "F10 开关面板 · F8 刷新资源";
    internal string HeroStatus { get; set; } = "HERO’s Mod：未加载，使用 F10";

    public override void Load()
    {
        Instance = this;
        if (!Main.dedServ) _toggle = KeybindLoader.RegisterKeybind(Mod, "ToggleDevelopmentPanel", "F10");
    }

    public override void PostSetupContent()
    {
        if (Main.dedServ) return;
        _interface = new UserInterface();
        _panel = new DevPanel(); _panel.Activate();
        _interface.SetState(_panel);
        HeroAdapter.Register(Mod, this);
    }

    internal void Toggle()
    {
        if (Main.gameMenu) return;
        Visible = !Visible;
        if (Visible && !BridgeClient.Connected) BridgeClient.Connect();
    }

    internal void Execute(string command)
    {
        try
        {
            var reload = HotReloadSystem.Instance;
            switch (command)
            {
                case "reload": reload.Refresh(); LastMessage = "已排队刷新，稍后查看状态"; break;
                case "disable": reload.Disable(); LastMessage = "监听已停止，资源与参数已恢复"; break;
                case "save": reload.SaveCurrentTuning(); LastMessage = "当前参数已保存至独立开发配置"; break;
                case "connect":
                    if (reload.Enabled) reload.Disable();
                    if (BridgeClient.Connect()) reload.Enable();
                    LastMessage = BridgeClient.Status; break;
                default:
                    var reply = BridgeClient.Send(command); LastMessage = reply.Message;
                    break;
            }
        }
        catch (Exception ex) { LastMessage = ex.GetBaseException().Message; Mod.Logger.Warn("[DevPanel] " + LastMessage); }
    }

    internal void Adjust(string key, float delta)
    {
        BridgeReply reply = BridgeClient.Send("snapshot");
        if (!reply.Ok) { LastMessage = reply.Message; return; }
        var values = JsonSerializer.Deserialize<Dictionary<string, float>>(reply.Data.GetProperty("tuning").GetRawText());
        if (values == null || !values.ContainsKey(key)) return;
        values[key] = MathF.Round(values[key] + delta, 3);
        var applied = BridgeClient.Send("tuning.apply", JsonSerializer.Serialize(values));
        LastMessage = applied.Ok ? $"{key} = {values[key]:0.###}（临时；点击保存写入配置）" : applied.Message;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.dedServ) return;
        if (_toggle?.JustPressed == true) Toggle();
        if (Visible && !Main.gameMenu) _interface?.Update(gameTime);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(x => x.Name == "Vanilla: Mouse Text");
        if (index < 0) index = layers.Count;
        layers.Insert(index, new LegacyGameInterfaceLayer("LuxcinderDevTools: Panel", () =>
        {
            if (Visible && !Main.gameMenu) _interface?.Draw(Main.spriteBatch, new GameTime());
            return true;
        }, InterfaceScaleType.UI));
    }

    public override void OnWorldUnload() { Visible = false; }
    public override void Unload()
    {
        HeroAdapter.Reset();
        Visible = false; _interface?.SetState(null); _interface = null; _panel = null; _toggle = null; Instance = null;
    }
}

internal sealed class DevPanel : UIState
{
    private UIPanel _window;
    private UIElement _content, _viewport;
    private UIText _connection, _message;
    private float _scroll;
    private readonly List<Action<JsonElement>> _refresh = new();
    private int _updates;

    public override void OnInitialize()
    {
        _window = new UIPanel { BackgroundColor = new Color(20, 29, 43, 245), BorderColor = new Color(68, 130, 158) };
        _window.Width.Set(650, 0); _window.Height.Set(540, 0);
        _window.Left.Set(30, 0); _window.Top.Set(50, 0); _window.SetPadding(16);
        Append(_window);
        Text(_window, "LUXCINDER / 开发工具", 0, 0, 1f);
        Button(_window, "关闭", 548, 0, 66, () => DevPanelSystem.Instance.Toggle());
        _connection = Text(_window, "正在查询连接状态…", 0, 40, .8f);
        Button(_window, "BOSS 测试", 0, 72, 140, () => ShowTab(0));
        Button(_window, "实时参数", 152, 72, 140, () => ShowTab(1));
        Button(_window, "资源与连接", 304, 72, 140, () => ShowTab(2));
        _viewport = new UIElement { OverflowHidden = true };
        _viewport.Top.Set(116, 0); _viewport.Width.Set(0, 1); _viewport.Height.Set(330, 0); _window.Append(_viewport);
        _content = new UIElement(); _content.Width.Set(0, 1); _content.Height.Set(330, 0); _viewport.Append(_content);
        _message = Text(_window, "", 0, 462, .75f); _message.IsWrapped = true; _message.Width.Set(0, 1);
        ShowTab(0);
    }

    private void ShowTab(int tab)
    {
        _scroll = 0; _content.RemoveAllChildren(); _refresh.Clear();
        if (tab == 0)
        {
            var boss = Text(_content, "", 0, 0); var ritual = Text(_content, "", 0, 30);
            _refresh.Add(data =>
            {
                if (data.ValueKind != JsonValueKind.Object) { boss.SetText("需要兼容的 Luxcinder 开发构建"); ritual.SetText(""); return; }
                var b = data.GetProperty("boss"); var r = data.GetProperty("ritual");
                boss.SetText(b.GetProperty("id").GetInt32() < 0 ? "AquariusMirus：尚未生成" : $"AquariusMirus  #{b.GetProperty("id")}  HP {b.GetProperty("life")} / {b.GetProperty("lifeMax")}");
                ritual.SetText($"光路：{r.GetProperty("phase")}  ·  Tick {r.GetProperty("tick")}  ·  进度 {r.GetProperty("progress")}/{r.GetProperty("length")}");
            });
            ActionButton("召唤 AquariusMirus", 0, 76, "boss.spawn");
            ActionButton("开始随机光路", 310, 76, "boss.ritual");
            ActionButton("取消当前光路", 0, 122, "boss.cancel");
            ActionButton("恢复 BOSS 测试状态", 310, 122, "boss.reset");
            ActionButton("恢复玩家生命与魔力", 0, 168, "player.restore");
            Text(_content, "操作仅限单人；入场和石柱就绪后可开始光路。", 0, 224, .8f);
            Text(_content, "验证失败伤害前，请关闭 HERO’s Mod 无敌模式。", 0, 254, .8f);
        }
        else if (tab == 1)
        {
            var options = new[] { ("LaserVolume", "激光音量", .05f), ("ShockwaveVolume", "冲击波音量", .05f),
                ("BeamBrightness", "激光亮度", .1f), ("WaveBrightness", "冲击波亮度", .1f),
                ("GrabRadius", "光球抓取范围", 4f), ("BossHoverOffsetY", "BOSS 悬浮偏移", 10f) };
            for (int i = 0; i < options.Length; i++)
            {
                var (key, label, step) = options[i];
                Text(_content, label, 0, i * 39 + 8, .85f);
                var value = Text(_content, "—", 270, i * 39 + 8, .85f);
                _refresh.Add(data => value.SetText(data.ValueKind == JsonValueKind.Object ? data.GetProperty("tuning").GetProperty(key).GetSingle().ToString("0.###") : "—"));
                Button(_content, "−", 400, i * 39, 60, () => DevPanelSystem.Instance.Adjust(key, -step));
                Button(_content, "+", 472, i * 39, 60, () => DevPanelSystem.Instance.Adjust(key, step));
            }
            ActionButton("保存当前参数", 0, 252, "save");
            Text(_content, "其余参数可编辑独立 JSON；非法值保留上次有效配置。", 0, 306, .75f);
        }
        else
        {
            var status = Text(_content, "", 0, 0, .8f); status.Width.Set(0, 1); status.IsWrapped = true;
            var hero = Text(_content, "", 0, 72, .8f);
            _refresh.Add(_ => { status.SetText("热重载：" + (HotReloadSystem.Instance?.Status ?? "未就绪")); hero.SetText(DevPanelSystem.Instance.HeroStatus); });
            ActionButton("刷新 / 开启监听（F8）", 0, 112, "reload");
            ActionButton("停止并恢复默认", 310, 112, "disable");
            ActionButton("重新连接开发桥接", 0, 158, "connect");
            Text(_content, "配置：tModLoader/LuxcinderDevTools/Profiles/AquariusMirus.json", 0, 222, .72f);
            Text(_content, "支持贴图、音效和已有着色器；C# 修改仍需构建。", 0, 254, .78f);
            Text(_content, "建筑生成与粒子试验场将在后续版本加入。", 0, 284, .78f);
        }
        RefreshSnapshot();
    }

    private void ActionButton(string label, float x, float y, string command)
        => Button(_content, label, x, y, 294, () => DevPanelSystem.Instance.Execute(command));

    private static UIText Text(UIElement parent, string text, float x, float y, float scale = .9f)
    {
        var item = new UIText(text, scale); item.Left.Set(x, 0); item.Top.Set(y, 0); parent.Append(item); return item;
    }

    private static void Button(UIElement parent, string label, float x, float y, float width, Action action)
    {
        var button = new UITextPanel<string>(label, .82f) { BackgroundColor = new Color(38, 65, 84), BorderColor = new Color(72, 108, 128) };
        button.Left.Set(x, 0); button.Top.Set(y, 0); button.Width.Set(width, 0); button.Height.Set(34, 0);
        button.OnLeftClick += (_, _) => action();
        parent.Append(button);
    }

    private void RefreshSnapshot()
    {
        BridgeReply reply = BridgeClient.Send("snapshot");
        _connection.SetText(BridgeClient.Status);
        foreach (var action in _refresh) action(reply.Ok ? reply.Data : default);
    }

    public override void Update(GameTime gameTime)
    {
        float width = Main.screenWidth / Main.UIScale, height = Main.screenHeight / Main.UIScale;
        float panelHeight = Math.Min(540, Math.Max(280, height - 20));
        _window.Height.Set(panelHeight, 0);
        // Native UI coordinates follow the user's UI scale; scrolling is not captured outside the panel.
        _window.Left.Set(Math.Max(0, Math.Min(30, width - 650)), 0);
        _window.Top.Set(Math.Max(0, Math.Min(50, height - panelHeight)), 0);
        float visibleHeight = panelHeight - 210;
        _viewport.Height.Set(visibleHeight, 0); _message.Top.Set(panelHeight - 78, 0);
        if (_viewport.IsMouseHovering)
            _scroll = MathHelper.Clamp(_scroll - Terraria.GameInput.PlayerInput.ScrollWheelDeltaForUI * .3f, 0, Math.Max(0, 330 - visibleHeight));
        _content.Top.Set(-_scroll, 0); _window.Recalculate();
        if (_window.IsMouseHovering) Main.LocalPlayer.mouseInterface = true;
        if (++_updates % 12 == 0) RefreshSnapshot();
        _message.SetText(DevPanelSystem.Instance.LastMessage);
        base.Update(gameTime);
    }
}
