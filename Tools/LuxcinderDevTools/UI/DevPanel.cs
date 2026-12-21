using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework.Graphics;
using LuxcinderDevTools.Adapters;
using Terraria.GameContent;
using Terraria.UI;
using Microsoft.Xna.Framework.Input;

namespace LuxcinderDevTools.UI;

internal sealed class DevPanel : UIState
{
    private const int DarkSeaTab = 4;
    private sealed class Layout
    {
        public float X { get; set; } = 80;
        public float Y { get; set; } = 70;
        public float Width { get; set; } = 720;
        public float Height { get; set; } = 620;
    }
    private Layout _layout = new();
    private JsonElement _catalog, _status, _paragraphs;
    private JsonElement _darkSea;
    private (string Id, bool KeepOpen)? _darkSeaAction;
    private string _darkSeaGroup = "天气";
    private JsonElement _tuning, _fields, _boss;
    private bool _showParameters, _showHistory;
    private bool _replayAfterCodeReload;
    private string _script = "", _building = "", _mission = "", _stage = "", _paragraph = "";
    private string _pending = "", _search = "", _preview = "";
    private bool _foundation, _leftSide, _drag, _resize, _pressed, _rightPressed, _wasLeft, _wasRight, _typing;
    private bool _chooseBuilding = true, _chooseScript = true, _chooseParagraph, _chooseMission = true;
    private Vector2 _anchor, _origin;
    private Vector2 _mouse;
    private float _scroll, _contentHeight, _rowY;
    private Rectangle _viewport;
    private int _tick;
    private int _tab;
    private int _paragraphIndex = -1;
    private SpriteBatch _batch;
    private string SettingsPath => Path.Combine(Main.SavePath, "LuxcinderDevTools", "WorkbenchWindow.json");

    public override void OnInitialize()
    {
        try
        {
            if (File.Exists(SettingsPath)) _layout = JsonSerializer.Deserialize<Layout>(File.ReadAllText(SettingsPath)) ?? new();
            if (!float.IsFinite(_layout.X) || !float.IsFinite(_layout.Y) || !float.IsFinite(_layout.Width) || !float.IsFinite(_layout.Height)) _layout = new();
        }
        catch { _layout = new(); }
    }
    internal void Save()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)); File.WriteAllText(SettingsPath, JsonSerializer.Serialize(_layout)); }
        catch (Exception ex) { DevPanelSystem.Instance?.Notify(ex.Message); }
    }
    private JsonElement Request(string command, object payload = null)
    {
        var reply = BridgeClient.Send(command, JsonSerializer.Serialize(payload ?? new { }));
        if (!reply.Ok) { DevPanelSystem.Instance.Notify(reply.Message); return default; }
        if (reply.Data.ValueKind == JsonValueKind.Object && reply.Data.TryGetProperty("message", out var message))
            DevPanelSystem.Instance.Notify(message.GetString());
        return reply.Data;
    }
    private void Refresh()
    {
        if (!BridgeClient.Connected) BridgeClient.Connect();
        if (_tab == DarkSeaTab)
        {
            _darkSea = BridgeClient.SupportsDarkSea ? Request("crossing.catalog") : default;
            return;
        }
        if (_catalog.ValueKind != JsonValueKind.Object) _catalog = Request("workbench.catalog");
        _status = Request("workbench.status");
        if (_tab == 3)
        {
            var snapshot = BridgeClient.Send("snapshot");
            if (snapshot.Ok) { _tuning = snapshot.Data.GetProperty("tuning"); _boss = snapshot.Data.GetProperty("boss"); }
            if (_fields.ValueKind != JsonValueKind.Array)
            { var fields = BridgeClient.Send("tuning.fields"); if (fields.Ok) _fields = fields.Data; }
        }
    }
    public override void Update(GameTime time)
    {
        if (_darkSeaAction is { } action)
        {
            _darkSeaAction = null;
            var reply = BridgeClient.Send("crossing.run", action.Id);
            DevPanelSystem.Instance.Notify(reply.Message);
            if (reply.Ok && !action.KeepOpen)
            {
                _darkSea = default;
                _tick = 0;
                DevPanelSystem.Instance.CloseForWorldView();
                return;
            }
            if (reply.Ok) Refresh();
        }
        if (++_tick % 30 == 1) Refresh();
        // UpdateUI runs after SetZoom_UI: viewport and pointer are already UI units.
        float width = Main.screenWidth, height = Main.screenHeight;
        // Main.mouseX/Y are already in UI coordinates in the tModLoader UI pass.
        Vector2 mouse = _mouse = new(Main.mouseX, Main.mouseY);
        _pressed = Main.mouseLeft && !_wasLeft;
        _rightPressed = Main.mouseRight && !_wasRight;
        _wasLeft = Main.mouseLeft; _wasRight = Main.mouseRight;
        var window = new Rectangle((int)_layout.X, (int)_layout.Y, (int)_layout.Width, (int)_layout.Height);
        if (_pressed)
        {
            _resize = new Rectangle(window.Right - 22, window.Bottom - 22, 22, 22).Contains(mouse.ToPoint());
            _drag = !_resize && new Rectangle(window.X, window.Y, window.Width - 88, 38).Contains(mouse.ToPoint());
            _anchor = mouse; _origin = _resize ? new(_layout.Width, _layout.Height) : new(_layout.X, _layout.Y);
        }
        if (Main.mouseLeft && (_drag || _resize))
        {
            Vector2 value = _origin + mouse - _anchor;
            if (_drag) { _layout.X = value.X; _layout.Y = value.Y; }
            if (_resize) { _layout.Width = value.X; _layout.Height = value.Y; }
        }
        else if (_drag || _resize) { _drag = _resize = false; Save(); }
        _layout.Width = MathHelper.Clamp(_layout.Width, Math.Min(520, width), width);
        _layout.Height = MathHelper.Clamp(_layout.Height, Math.Min(280, height), height);
        _layout.X = MathHelper.Clamp(_layout.X, 0, Math.Max(0, width - _layout.Width));
        _layout.Y = MathHelper.Clamp(_layout.Y, 0, Math.Max(0, height - _layout.Height));
        if (_viewport.Contains(mouse.ToPoint())) _scroll -= Terraria.GameInput.PlayerInput.ScrollWheelDeltaForUI * .35f;
        _scroll = MathHelper.Clamp(_scroll, 0, Math.Max(0, _contentHeight - _viewport.Height));
        if (_typing)
        {
            Terraria.GameInput.PlayerInput.WritingText = true;
            Main.instance.HandleIME();
            _search = Main.GetInputText(_search);
            if (Main.keyState.IsKeyDown(Keys.Enter)) _typing = false;
        }
    }
    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        _batch = spriteBatch;
        var rect = new Rectangle((int)_layout.X, (int)_layout.Y, (int)_layout.Width, (int)_layout.Height);
        Fill(new(rect.X - 3, rect.Y - 3, rect.Width + 6, rect.Height + 6), new Color(5, 9, 15, 170));
        Fill(rect, new Color(15, 22, 33, 250));
        Fill(new(rect.X, rect.Y, rect.Width, 42), new Color(22, 35, 49, 255));
        Fill(new(rect.X, rect.Y, 3, rect.Height), new Color(57, 190, 170));
        Label("◈", rect.X + 13, rect.Y + 8, .9f, new Color(95, 224, 201));
        Label("LUXCINDER", rect.X + 37, rect.Y + 5, .72f, new Color(194, 222, 230));
        Label("调试工作台", rect.X + 37, rect.Y + 21, .78f, Color.White);
        Fill(new(rect.X + 12, rect.Y + 41, rect.Width - 24, 1), new Color(60, 91, 108));
        Button(new(rect.Right - 39, rect.Y + 7, 28, 28), "×", () => DevPanelSystem.Instance.Toggle());

        int navY = rect.Y + 49;
        string[] tabs = { "建筑", "女主对话", "剧情任务", "实时调试", "暗海" };
        int navWidth = (rect.Width - 28) / tabs.Length;
        for (int i = 0; i < tabs.Length; i++)
        {
            var tabRect = new Rectangle(rect.X + 12 + i * navWidth, navY, navWidth - 4, 30);
            int tab = i;
            NavButton(tabRect, tabs[i], _tab == i, () => { _tab = tab; _scroll = 0; _pending = ""; Refresh(); });
        }

        var searchRect = new Rectangle(rect.X + 12, rect.Y + 87, rect.Width - 24, 31);
        Fill(searchRect, _typing ? new Color(34, 54, 68) : new Color(24, 36, 49));
        Fill(new(searchRect.X, searchRect.Y, 2, searchRect.Height), _typing ? new Color(78, 211, 187) : new Color(64, 103, 119));
        Label("⌕", searchRect.X + 9, searchRect.Y + 6, .8f, new Color(132, 177, 186));
        Label(Trim((_typing ? "▌ " : "") + (_search.Length == 0 ? "筛选当前内容" : _search), searchRect.Width - 43),
            searchRect.X + 31, searchRect.Y + 7, .72f, _search.Length == 0 ? new Color(135, 157, 170) : Color.White);
        if (searchRect.Contains(_mouse.ToPoint()) && _pressed) { _pressed = false; _typing = true; }

        _viewport = new(rect.X + 10, rect.Y + 127, rect.Width - 20, rect.Height - 177);
        Fill(_viewport, new Color(12, 18, 27, 245));
        Fill(new(_viewport.X, _viewport.Y, _viewport.Width, 1), new Color(37, 56, 69));
        _rowY = _viewport.Y + 7 - _scroll;
        if (_tab == DarkSeaTab) DarkSea();
        else if (_catalog.ValueKind != JsonValueKind.Object)
            Row("连接开发桥接", () => { _catalog = default; Refresh(); });
        else
        {
            if (_tab == 0) Buildings();
            else if (_tab == 1) Dialogue();
            else if (_tab == 2) Missions();
            else LiveTools();
        }
        _contentHeight = _rowY + _scroll - (_viewport.Y + 7);

        var footer = new Rectangle(rect.X + 10, rect.Bottom - 41, rect.Width - 20, 30);
        Fill(footer, new Color(22, 33, 45));
        Fill(new(footer.X, footer.Y, 2, footer.Height), BridgeClient.Connected ? new Color(82, 207, 153) : new Color(204, 158, 82));
        Label(BridgeClient.Connected ? "●" : "○", footer.X + 9, footer.Y + 8, .65f,
            BridgeClient.Connected ? new Color(107, 221, 171) : new Color(230, 183, 105));
        string feedback = DevPanelSystem.Instance.LastMessage;
        Label(Trim(string.IsNullOrWhiteSpace(feedback) ? (BridgeClient.Connected ? "开发桥接已连接" : "开发桥接未连接") : feedback,
            footer.Width - 39), footer.X + 24, footer.Y + 7, .69f, new Color(178, 202, 210));

        Fill(new(rect.Right - 18, rect.Bottom - 18, 2, 10), new Color(86, 169, 170));
        Fill(new(rect.Right - 14, rect.Bottom - 14, 10, 2), new Color(86, 169, 170));
        Fill(new(rect.Right - 11, rect.Bottom - 11, 7, 2), new Color(86, 169, 170));
        _pressed = _rightPressed = false;
    }
    private void NavButton(Rectangle r, string text, bool selected, Action action)
    {
        bool hover = r.Contains(_mouse.ToPoint());
        Fill(r, selected ? new Color(34, 66, 78) : hover ? new Color(31, 48, 62) : new Color(21, 32, 44));
        if (selected) Fill(new(r.X, r.Bottom - 2, r.Width, 2), new Color(76, 210, 183));
        Label(text, r.X + (r.Width - FontAssets.MouseText.Value.MeasureString(text).X * .73f) / 2, r.Y + 7,
            .73f, selected ? Color.White : new Color(153, 178, 190));
        if (hover && _pressed && !_drag && !_resize) { _pressed = false; _typing = false; action(); }
    }
    private JsonElement[] Entries(string name) => _catalog.TryGetProperty(name, out var array) ? array.EnumerateArray().ToArray() : Array.Empty<JsonElement>();
    private string Value(JsonElement element, string key) => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var v) ? v.ToString() : "";
    private bool Match(string text) => string.IsNullOrWhiteSpace(_search) || text.Contains(_search, StringComparison.OrdinalIgnoreCase);
    private void DarkSea()
    {
        if (!BridgeClient.Connected)
        {
            Row("连接开发桥接", Refresh);
            return;
        }
        if (!BridgeClient.SupportsDarkSea)
        {
            Note("请更新并加载 Luxcinder 本体的开发版。");
            return;
        }
        if (_darkSea.ValueKind != JsonValueKind.Object)
        {
            Note("请在单人测试世界中使用，并确保角色存活。");
            return;
        }

        bool atSea = IsTrue(_darkSea, "active");
        bool mountainGroup = _darkSeaGroup is "山地天气" or "山地地标";
        if (IsTrue(_darkSea, "inNemo"))
        {
            Row("离开尼莫点，返回主世界", () => QueueDarkSeaAction("exit-nemo"));
        }
        else if (IsTrue(_darkSea, "canEnter"))
        {
            if (_darkSeaGroup == "深海" && IsTrue(_darkSea, "canEnterNemo"))
                Pair("进入暗海", () => QueueDarkSeaAction("enter"), "潜入尼莫点", () => QueueDarkSeaAction("enter-nemo"));
            else
                Row("进入暗海", () => QueueDarkSeaAction("enter"));
        }
        else if (mountainGroup && IsTrue(_darkSea, "canSailToMountain"))
        {
            Row("前往奥林匹斯西港", () => QueueDarkSeaAction("enter-mountain"));
        }
        else if (!atSea && !IsTrue(_darkSea, "onMountain"))
        {
            Note("请沿航线进入暗海，或从主世界发起渡海。");
        }
        else if (IsTrue(_darkSea, "previewing"))
        {
            Pair("停止预览并恢复自然天气", () => QueueDarkSeaAction("stop"),
                "回到海面（晴海）", () => QueueDarkSeaAction("clear"));
        }

        var entries = _darkSea.GetProperty("entries").EnumerateArray().ToArray();
        string[] groups = entries.Select(entry => Value(entry, "group")).Distinct().ToArray();
        AtRow(r =>
        {
            int width = r.Width / groups.Length;
            for (int i = 0; i < groups.Length; i++)
            {
                string group = groups[i];
                NavButton(new(r.X + i * width, r.Y, width - 4, r.Height), group, group == _darkSeaGroup,
                    () => { _darkSeaGroup = group; _scroll = 0; });
            }
        });
        if (_darkSeaGroup == "深海" && _darkSea.TryGetProperty("depth", out var depth) && depth.ValueKind == JsonValueKind.Number)
            Note($"当前水深 {depth.GetInt32()} 格");
        if (_darkSeaGroup == "山地天气" && _darkSea.TryGetProperty("blizzard", out var blizzard) && blizzard.ValueKind == JsonValueKind.Number)
            Note($"当前位置暴风雪强度 {blizzard.GetInt32()}%");
        var visible = entries.Where(entry => Value(entry, "group") == _darkSeaGroup &&
            (Match(Value(entry, "name")) || Match(Value(entry, "category"))));
        DarkSeaEntries(visible.Where(entry => IsTrue(entry, "spout")), atSea);
        if (_darkSeaGroup == "天气" && _darkSea.TryGetProperty("spout", out var spout) && spout.ValueKind == JsonValueKind.Object)
        {
            Note($"水龙卷离船 {Value(spout, "distanceTiles")} 格 · 离航线 {Value(spout, "offshorePercent")} %");
            Pair("靠近船（−4 格）", () => QueueDarkSeaAction("spout-x-closer", keepOpen: true),
                "远离船（+4 格）", () => QueueDarkSeaAction("spout-x-farther", keepOpen: true));
            Pair("靠近航线（−10%）", () => QueueDarkSeaAction("spout-depth-closer", keepOpen: true),
                "远离航线（+10%）", () => QueueDarkSeaAction("spout-depth-farther", keepOpen: true));
        }
        foreach (var category in visible.Where(entry => !IsTrue(entry, "spout")).GroupBy(entry => Value(entry, "category")))
        {
            if (category.Key.Length > 0) Note(category.Key);
            if (atSea && (category.Key == "漂浮建筑" || _darkSeaGroup == "建筑"))
                Note("首次查看会生成并保存建筑。");
            if (atSea && _darkSeaGroup == "深海" && category.Any(entry => Value(entry, "id") == "sunken-ruin"))
                Note("首次查看沉水遗迹会生成并保存遗迹。");
            DarkSeaEntries(category, atSea);
        }
    }

    private void DarkSeaEntries(IEnumerable<JsonElement> entries, bool atSea)
    {
        foreach (var pair in entries.Chunk(2))
        {
            AtRow(r =>
            {
                int width = (r.Width - 6) / 2;
                for (int i = 0; i < pair.Length; i++)
                {
                    string id = Value(pair[i], "id");
                    string label = Value(pair[i], "name");
                    string status = Value(pair[i], "status");
                    if (!string.IsNullOrEmpty(status)) label += $" · {status}";
                    bool enabled = pair[i].TryGetProperty("enabled", out _) ? IsTrue(pair[i], "enabled") : atSea;
                    Button(new(r.X + i * (width + 6), r.Y, width, r.Height), label, () => QueueDarkSeaAction(id), enabled);
                }
            });
        }
    }

    private void QueueDarkSeaAction(string id, bool keepOpen = false) => _darkSeaAction = (id, keepOpen);

    private void Buildings()
    {
        Note(Value(_status, "buildingTest"));
        Note("测试区仅回滚方块和容器；不回滚剧情标记，离开世界后记录失效");
        Pair(_leftSide ? "● 左侧" : "左侧", () => _leftSide = true, !_leftSide ? "● 右侧" : "右侧", () => _leftSide = false);
        Row((_foundation ? "☑ " : "☐ ") + "补齐石块地基", () => _foundation = !_foundation);
        Row("建筑：" + (_building.Length == 0 ? "选择…" : _building), () => _chooseBuilding = !_chooseBuilding);
        if (_chooseBuilding) foreach (var b in Entries("buildings"))
        {
            string id = Value(b, "id"), name = Value(b, "name");
            if (!Match(name + id)) continue;
            Row((_building == id ? "● " : "") + name + "  " + Value(b, "width") + "×" + Value(b, "height"), () => { _building = id; _chooseBuilding = false; _scroll = 0; });
        }
        Row("强制放置选中建筑", () => { if (_building.Length > 0) Request("workbench.place", new { id = _building, side = _leftSide ? "left" : "right", foundation = _foundation }); }, _building.Length > 0);
        Row("设为测试区并放置", () => Request("workbench.test-place", new { id = _building, side = _leftSide ? "left" : "right", foundation = _foundation }), _building.Length > 0);
        Confirm("覆盖测试区并重放选中建筑（读取最新模板）", "building-replay", () => Request("workbench.test-replay", new { id = _building, foundation = _foundation }));
        Confirm("恢复测试区原貌（清除区内箱子及内容）", "building-restore", () => Request("workbench.test-restore"));
    }
    private void LiveTools()
    {
        var reload = Reload.HotReloadSystem.Instance;
        Note(reload?.Summary ?? "热重载尚未初始化");
        if (_status.ValueKind == JsonValueKind.Object && _status.TryGetProperty("codeReload", out var code))
        {
            if (code.ValueKind == JsonValueKind.Object)
            {
                string message = Value(code, "message"), compiler = Value(code, "compiler"), replay = Value(code, "replay");
                foreach (string line in Wrap(message, _viewport.Width - 18)) Note(line);
                foreach (string line in Wrap(compiler, _viewport.Width - 18)) Note(line);
                foreach (string line in Wrap(Value(code, "rebuild"), _viewport.Width - 18)) Note(line);
                Row("重建模组并返回当前世界", () => { Request("workbench.code-rebuild"); Refresh(); }, IsTrue(code, "canRebuild"));
                if (replay.Length > 0)
                    foreach (string line in Wrap(replay, _viewport.Width - 18)) Note(line);
                bool pending = IsTrue(code, "replayPending");
                if (pending)
                    Row("取消排队重演", () => { Request("workbench.code-replay-cancel"); Refresh(); });
                Row(_replayAfterCodeReload ? "☑ 新差量应用后重演" : "☐ 新差量应用后重演",
                    () => _replayAfterCodeReload = !_replayAfterCodeReload,
                    _replayAfterCodeReload || IsTrue(code, "canQueue"));
            }
            else foreach (string line in Wrap(Value(_status, "codeReload"), _viewport.Width - 18)) Note(line);
        }
        Pair("刷新全部资源 / F8", () => TryLocal(() => reload.Refresh()), "保存当前参数", () => TryLocal(() => reload.SaveCurrentTuning()));
        Pair("刷新目录", () => { _catalog = default; Refresh(); }, "恢复默认参数", () => SendTune("{}"));
        Note("幽海神像 · " + Value(_boss, "attack") + " · " + Value(_boss, "life") + " / " + Value(_boss, "lifeMax"));
        Pair("召唤 Boss", () => BridgeAction("boss.spawn"), "重演当前攻击", () => Replay("current"));
        Pair("重演激光围栏", () => Replay("fence"), "重演锁定激光", () => Replay("lock"));
        Pair("重演侧翼激光", () => Replay("side"), "重演三叉戟", () => Replay("trident"));
        Pair("重演随机光路", () => Replay("ritual"), "停止并清理攻击", () => Replay("stop"));
        Pair("恢复 Boss 血量", () => BridgeAction("boss.reset"), "恢复玩家状态", () => BridgeAction("player.restore"));
        Note("固定位置循环预览 · " + Value(_status, "preview"));
        Pair("冲击波", () => Preview("impact"), "蓄力光球", () => Preview("charge"));
        Pair("裂隙", () => Preview("rift"), "曲线光束", () => Preview("beam"));
        Pair("护盾", () => Preview("barrier"), "法阵", () => Preview("sigil"));
        Pair("粒子环", () => Preview("particles"), "停止预览", () => Request("workbench.preview-stop"));
        Row((_showParameters ? "▼ " : "▶ ") + "实时参数（修改立即应用，时序下次出招使用）", () => _showParameters = !_showParameters);
        if (_showParameters && _fields.ValueKind == JsonValueKind.Array && _tuning.ValueKind == JsonValueKind.Object)
            foreach (var field in _fields.EnumerateArray())
            {
                string key = Value(field, "Key"), label = Value(field, "Label");
                if (!Match(key + label) || !_tuning.TryGetProperty(key, out var current)) continue;
                float value = current.GetSingle(), step = field.GetProperty("Step").GetSingle();
                AtRow(r =>
                {
                    Label(Trim(label + "  " + value.ToString("0.###"), r.Width - 155), r.X + 6, r.Y + 7, .72f);
                    Button(new(r.Right - 144, r.Y, 40, 30), "−", () => Adjust(field, value - step));
                    Button(new(r.Right - 99, r.Y, 40, 30), "+", () => Adjust(field, value + step));
                    Button(new(r.Right - 54, r.Y, 50, 30), "默认", () => Adjust(field, field.GetProperty("Default").GetSingle()));
                });
            }
        Row((_showHistory ? "▼ " : "▶ ") + "最近刷新记录", () => _showHistory = !_showHistory);
        if (_showHistory && reload != null)
            foreach (var entry in reload.Events)
            { Note(entry.Outcome + " · " + entry.File); foreach (string line in Wrap(entry.Detail, _viewport.Width - 18)) Note(line); }
    }
    private static bool IsTrue(JsonElement data, string key) =>
        data.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.True;

    private void Replay(string id)
    {
        Request(_replayAfterCodeReload && id != "stop" ? "workbench.code-replay" : "workbench.boss-replay", new { id });
        Refresh();
    }

    private void Preview(string id) => Request("workbench.preview", new { id });
    private void TryLocal(Action action) { try { action(); } catch (Exception ex) { DevPanelSystem.Instance.Notify(ex.GetBaseException().Message); } }
    private void BridgeAction(string command)
    { var reply = BridgeClient.Send(command); DevPanelSystem.Instance.Notify(reply.Message); }
    private void SendTune(string json)
    {
        var reply = BridgeClient.Send("tuning.apply", json);
        DevPanelSystem.Instance.Notify(reply.Ok ? "参数已应用；攻击时序下次出招使用，点击保存可写入配置" : reply.Message);
        if (reply.Ok) Refresh();
    }
    private void Adjust(JsonElement field, float value)
    {
        var values = JsonSerializer.Deserialize<Dictionary<string, float>>(_tuning.GetRawText());
        values[Value(field, "Key")] = Math.Clamp(value, field.GetProperty("Min").GetSingle(), field.GetProperty("Max").GetSingle());
        if (values["LockShotInterval"] < values["LockWarningTicks"] + 18) values["LockShotInterval"] = values["LockWarningTicks"] + 18;
        SendTune(JsonSerializer.Serialize(values));
    }
    private void Dialogue()
    {
        Note("当前：" + Value(_status, "paragraph"));
        Row("刷新并重播当前段落", () =>
        {
            Request("workbench.dialogue-reload", new { id = _script });
            _status = Request("workbench.status");
            if (_script.Length > 0) _paragraphs = Request("workbench.paragraphs", new { id = _script });
        });
        Row("脚本：" + (_script.Length == 0 ? "选择…" : Path.GetFileNameWithoutExtension(_script)), () => _chooseScript = !_chooseScript);
        if (_chooseScript) foreach (var path in Entries("scripts"))
        {
            string id = path.GetString();
            if (!Match(id)) continue;
            Row((_script == id ? "● " : "") + Path.GetFileNameWithoutExtension(id), () =>
            {
                _script = id; _paragraph = ""; _paragraphIndex = -1; _preview = ""; _chooseScript = false; _chooseParagraph = true;
                _paragraphs = Request("workbench.paragraphs", new { id });
                _scroll = 0;
            });
        }
        Row("段落：" + (_paragraph.Length == 0 ? "起始段落" : _paragraph), () => _chooseParagraph = !_chooseParagraph);
        if (_chooseParagraph && _paragraphs.ValueKind == JsonValueKind.Array)
            foreach (var p in _paragraphs.EnumerateArray())
            {
                string id = Value(p, "id"), text = Value(p, "text");
                int index = p.GetProperty("index").GetInt32();
                Row("    " + (_paragraphIndex == index ? "● " : "") + (id.Length == 0 ? Value(p, "index") : id), () => { _paragraph = id; _paragraphIndex = index; _preview = text; _chooseParagraph = false; _scroll = 0; });
            }
        if (_preview.Length > 0)
        {
            // Read-only preview does not start dialogue or execute paragraph actions.
            foreach (var line in Wrap(_preview, _viewport.Width - 18)) Note(line);
        }
        Pair("播放 / 重播", () => Request("workbench.dialogue-start", new { id = _script, paragraph = _paragraph, index = _paragraphIndex }),
            "跳转选中段落", () => Request("workbench.dialogue-jump", new { id = _script, paragraph = _paragraph, index = _paragraphIndex }));
        Row("停止对话", () => Request("workbench.dialogue-stop"));
        Confirm("重置女主全部对话断点", "dialogue", () => Request("workbench.dialogue-reset"));
    }
    private void Missions()
    {
        Note("剧情：" + Value(_status, "stage"));
        foreach (var stage in Entries("stages"))
        {
            string id = Value(stage, "id");
            Row((_stage == id ? "● " : "") + id, () => _stage = id);
        }
        Confirm("跳转选中剧情（同步关联任务）", "stage", () => Request("workbench.story-jump", new { id = _stage }));
        Row("任务：" + (_mission.Length == 0 ? "选择…" : _mission), () => _chooseMission = !_chooseMission);
        if (_chooseMission) foreach (var m in Entries("missions"))
        {
            string id = Value(m, "id"), name = Value(m, "name");
            if (!Match(id + name)) continue;
            string status = "NotAccepted";
            if (_status.ValueKind == JsonValueKind.Object && _status.TryGetProperty("missions", out var states))
                foreach (var s in states.EnumerateArray()) if (Value(s, "id") == id) status = Value(s, "status");
            Row((_mission == id ? "● " : "") + name + " · " + StatusName(status), () => { _mission = id; _chooseMission = false; _scroll = 0; });
        }
        Pair("未接取", () => SetMission("NotAccepted"), "进行中", () => SetMission("InProgress"));
        Pair("可交付", () => SetMission("CanComplete"), "已完成（不发奖励）", () => SetMission("Completed"));
        Confirm("重置全部剧情、任务和女主断点", "all", () => Request("workbench.reset-all"));
    }
    private static string StatusName(string s) => s switch { "NotAccepted" => "未接取", "InProgress" => "进行中", "CanComplete" => "可交付", "Completed" => "已完成", "Rejected" => "已拒绝", _ => s };
    private void SetMission(string status) { Request("workbench.mission-status", new { id = _mission, status }); _status = Request("workbench.status"); }
    private void Confirm(string label, string key, Action action)
    {
        Row(label + (_pending == key ? "？" : "…"), () => _pending = _pending == key ? "" : key);
        if (_pending == key) Pair("确认", () => { _pending = ""; action(); _status = Request("workbench.status"); }, "取消", () => _pending = "");
    }
    private void Note(string text) { AtRow((r) => Label(Trim(text, r.Width), r.X + 6, r.Y + 8, .75f, Color.LightSteelBlue)); }
    private void Row(string label, Action action, bool enabled = true) => AtRow(r => Button(r, label, action, enabled));
    private void Pair(string a, Action aa, string b, Action bb) => AtRow(r =>
    {
        int w = (r.Width - 6) / 2; Button(new(r.X, r.Y, w, r.Height), a, aa); Button(new(r.X + w + 6, r.Y, w, r.Height), b, bb);
    });
    private void AtRow(Action<Rectangle> draw)
    {
        var r = new Rectangle(_viewport.X, (int)_rowY, _viewport.Width, 30);
        _rowY += 36;
        if (r.Top >= _viewport.Top && r.Bottom <= _viewport.Bottom) draw(r);
    }
    private void Button(Rectangle r, string text, Action action, bool enabled = true)
    {
        bool hover = r.Contains(_mouse.ToPoint());
        Fill(r, enabled ? hover ? new Color(43, 77, 91) : new Color(27, 43, 57) : new Color(29, 34, 41));
        Fill(new(r.X, r.Y, r.Width, 1), enabled ? new Color(54, 80, 94) : new Color(40, 45, 51));
        Label(Trim(text, r.Width - 14), r.X + 8, r.Y + 7, .74f, enabled ? hover ? Color.White : new Color(209, 224, 230) : new Color(105, 117, 124));
        if (hover && _pressed && !_drag && !_resize) { _pressed = false; _typing = false; if (enabled) action(); }
    }
    private void Fill(Rectangle rect, Color color) => _batch.Draw(TextureAssets.MagicPixel.Value, rect, color);
    private void Label(string text, float x, float y, float scale, Color? color = null) => Utils.DrawBorderString(_batch, text ?? "", new(x, y), color ?? Color.White, scale);
    private string Trim(string s, float width)
    {
        s ??= ""; if (FontAssets.MouseText.Value.MeasureString(s).X * .78f <= width) return s;
        int n = s.Length; while (n > 0 && FontAssets.MouseText.Value.MeasureString(s[..n] + "…").X * .78f > width) n--;
        return s[..n] + "…";
    }
    private IEnumerable<string> Wrap(string text, float width)
    {
        string line = "";
        foreach (char ch in text.Replace("\r", ""))
        {
            if (ch == '\n' || FontAssets.MouseText.Value.MeasureString(line + ch).X * .75f > width)
            { yield return line; line = ""; if (ch == '\n') continue; }
            line += ch;
        }
        if (line.Length > 0) yield return line;
    }
}

public sealed class WorkbenchInputPlayer : Terraria.ModLoader.ModPlayer
{
    public override void SetControls()
    {
        if (Player.whoAmI == Main.myPlayer && DevPanelSystem.Instance?.CapturesInput == true) DevPanelSystem.CaptureControls();
    }
}
