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
    private sealed class Layout
    {
        public float X { get; set; } = 80;
        public float Y { get; set; } = 70;
        public float Width { get; set; } = 720;
        public float Height { get; set; } = 620;
        public bool[] Expanded { get; set; } = { true, false, false };
    }
    private Layout _layout = new();
    private JsonElement _catalog, _status, _paragraphs;
    private string _script = "", _building = "", _mission = "", _stage = "", _paragraph = "";
    private string _pending = "", _search = "", _preview = "";
    private bool _foundation, _leftSide, _drag, _resize, _pressed, _rightPressed, _wasLeft, _wasRight, _typing;
    private bool _chooseBuilding = true, _chooseScript = true, _chooseParagraph, _chooseMission = true;
    private Vector2 _anchor, _origin;
    private float _scroll, _contentHeight, _rowY;
    private Rectangle _viewport;
    private int _tick;
    private int _paragraphIndex = -1;
    private SpriteBatch _batch;
    private string SettingsPath => Path.Combine(Main.SavePath, "LuxcinderDevTools", "WorkbenchWindow.json");

    public override void OnInitialize()
    {
        try
        {
            if (File.Exists(SettingsPath)) _layout = JsonSerializer.Deserialize<Layout>(File.ReadAllText(SettingsPath)) ?? new();
            if (_layout.Expanded?.Length != 3) _layout.Expanded = new[] { true, false, false };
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
        if (_catalog.ValueKind != JsonValueKind.Object) _catalog = Request("workbench.catalog");
        _status = Request("workbench.status");
    }
    public override void Update(GameTime time)
    {
        if (++_tick % 30 == 1) Refresh();
        float width = Main.screenWidth / Main.UIScale, height = Main.screenHeight / Main.UIScale;
        Vector2 mouse = new(Main.mouseX / Main.UIScale, Main.mouseY / Main.UIScale);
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
        if (Main.mouseLeft)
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
        Fill(rect, new Color(17, 25, 38, 250));
        Fill(new(rect.X, rect.Y, rect.Width, 38), new Color(36, 65, 86));
        Label("Luxcinder · 调试工作台", rect.X + 12, rect.Y + 10, .88f);
        Button(new(rect.Right - 74, rect.Y + 4, 68, 30), "关闭", () => DevPanelSystem.Instance.Toggle());
        Button(new(rect.X + 12, rect.Y + 46, rect.Width - 24, 30), (_typing ? "搜索 ▌ " : "搜索  ") + _search,
            () => _typing = !_typing);
        _viewport = new(rect.X + 12, rect.Y + 86, rect.Width - 24, rect.Height - 138);
        _rowY = _viewport.Y - _scroll;
        if (_catalog.ValueKind != JsonValueKind.Object)
            Row("连接开发桥接", () => { _catalog = default; Refresh(); });
        else
        {
            Group(0, "建筑调试", Buildings);
            Group(1, "女主对话", Dialogue);
            Group(2, "剧情任务", Missions);
        }
        _contentHeight = _rowY - (_viewport.Y - _scroll);
        Label(Trim(DevPanelSystem.Instance.LastMessage, rect.Width - 42), rect.X + 12, rect.Bottom - 34, .72f, Color.LightSteelBlue);
        Fill(new(rect.Right - 17, rect.Bottom - 17, 12, 12), Color.SlateGray);
        _pressed = _rightPressed = false;
    }
    private void Group(int index, string title, Action body)
    {
        Row((_layout.Expanded[index] ? "▼ " : "▶ ") + title, () => { _layout.Expanded[index] = !_layout.Expanded[index]; _pending = ""; Save(); });
        if (_layout.Expanded[index]) body();
    }
    private JsonElement[] Entries(string name) => _catalog.TryGetProperty(name, out var array) ? array.EnumerateArray().ToArray() : Array.Empty<JsonElement>();
    private string Value(JsonElement element, string key) => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var v) ? v.ToString() : "";
    private bool Match(string text) => string.IsNullOrWhiteSpace(_search) || text.Contains(_search, StringComparison.OrdinalIgnoreCase);
    private void Buildings()
    {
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
    }
    private void Dialogue()
    {
        Note("当前：" + Value(_status, "paragraph"));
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
        bool hover = r.Contains(new Point((int)(Main.mouseX / Main.UIScale), (int)(Main.mouseY / Main.UIScale)));
        Fill(r, enabled ? hover ? new Color(59, 100, 124) : new Color(33, 54, 73) : new Color(35, 38, 45));
        Label(Trim(text, r.Width - 14), r.X + 7, r.Y + 7, .78f, enabled ? Color.White : Color.Gray);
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
