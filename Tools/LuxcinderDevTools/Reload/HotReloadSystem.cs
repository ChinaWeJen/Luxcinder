using System.Collections.Concurrent;
using System.IO;
using System.Threading.Tasks;
using LuxcinderDevTools.Adapters;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using ReLogic.Content.Sources;
using Terraria.ModLoader;

namespace LuxcinderDevTools.Reload;

public sealed class HotReloadSystem : ModSystem
{
    private sealed record Ready(string Path, string AssetPath, byte[] Bytes, string Error, long Generation);
    private readonly ConcurrentDictionary<string, DateTime> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentQueue<Ready> _ready = new();
    private readonly Dictionary<string, ReloadContentSource> _overrides = new(StringComparer.OrdinalIgnoreCase);
    private IContentSource[] _baseSources;
    private Mod _target;
    private FileSystemWatcher _watcher, _profileWatcher;
    private const string TuningKey = "@tuning";
    public string TuningPath { get; private set; }
    private Task _worker;
    private long _generation;
    private ModKeybind _refresh;
    private const string RefreshBinding = "RefreshDevelopmentAssets";
    private string _last = "Not started";
    private int _successes, _failures;
    public sealed record ReloadEvent(string File, string Outcome, string Detail);
    private readonly List<ReloadEvent> _events = new();
    public IReadOnlyList<ReloadEvent> Events => _events;
    public string Summary => $"{(Enabled ? "监听中" : "已停止")} · 成功 {_successes} / 拒绝 {_failures}";
    private void Record(string file, string outcome, string detail)
    {
        _events.Insert(0, new(file, outcome, detail));
        if (_events.Count > 12) _events.RemoveAt(12);
        _last = file + " · " + outcome + " · " + detail;
        UI.DevPanelSystem.Instance?.Notify(_last);
    }
    private bool _connectPending;
    public static HotReloadSystem Instance { get; private set; }
    public string SourceRoot { get; private set; }
    public bool Enabled => _watcher != null;
    public string Status => $"{(Enabled ? "ON" : "OFF")} | {_successes} applied, {_failures} rejected | {(BridgeClient.Connected ? _last : BridgeClient.Status)}";

    public override void Load()
    {
        Instance = this;
        if (!Main.dedServ) _refresh = KeybindLoader.RegisterKeybind(Mod, RefreshBinding, "F8");
    }

    public override void PostSetupContent()
    {
        // tModLoader loads content on a worker. Asset replacement must wait for the game thread.
        _connectPending = !Main.dedServ;
    }

    public void Enable()
    {
        if (Enabled || Main.dedServ) return;
        if (!BridgeClient.Connected && !BridgeClient.Connect()) throw new InvalidOperationException(BridgeClient.Status);
        SourceRoot = BridgeClient.SourceRoot;
        _target = BridgeClient.Target;
        TuningPath = Path.Combine(Main.SavePath, "LuxcinderDevTools", "Profiles", "AquariusMirus.json");
        Directory.CreateDirectory(Path.GetDirectoryName(TuningPath));
        if (!File.Exists(TuningPath)) File.WriteAllBytes(TuningPath, Mod.GetFileBytes("Profiles/AquariusMirus.json"));
        if (!File.Exists(Path.Combine(SourceRoot, "Luxcinder.csproj"))) throw new IOException("Local Luxcinder source project not found.");
        // ReLogic exposes replacement but no public source-list getter. Read once, never mutate its internals.
        _baseSources ??= (typeof(AssetRepository).GetProperty("_sources", System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.GetValue(_target.Assets) as IContentSource[])?.ToArray()
            ?? throw new NotSupportedException("This ReLogic version does not expose the expected source list; hot reload is disabled.");
        var watcher = new FileSystemWatcher(SourceRoot) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite
            | NotifyFilters.FileName | NotifyFilters.Size, InternalBufferSize = 32768 };
        watcher.Changed += OnChanged; watcher.Created += OnChanged; watcher.Deleted += OnChanged;
        watcher.Renamed += (_, e) => { Queue(e.OldFullPath); Queue(e.FullPath); };
        watcher.Error += (_, _) => _pending["!rescan"] = DateTime.UtcNow;
        try { watcher.EnableRaisingEvents = true; }
        catch { watcher.Dispose(); throw; }
        _watcher = watcher;
        try { BridgeClient.Require("source.enable"); }
        catch { watcher.Dispose(); _watcher = null; throw; }
        _pending[TuningKey] = DateTime.UtcNow;
        try
        {
            _profileWatcher = new FileSystemWatcher(Path.GetDirectoryName(TuningPath)) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
            _profileWatcher.Changed += (_, e) => { if (e.FullPath.Equals(TuningPath, StringComparison.OrdinalIgnoreCase)) _pending[TuningKey] = DateTime.UtcNow; };
            _profileWatcher.Created += (_, e) => { if (e.FullPath.Equals(TuningPath, StringComparison.OrdinalIgnoreCase)) _pending[TuningKey] = DateTime.UtcNow; };
            _profileWatcher.Deleted += (_, e) => { if (e.FullPath.Equals(TuningPath, StringComparison.OrdinalIgnoreCase)) _pending[TuningKey] = DateTime.UtcNow; };
            _profileWatcher.Renamed += (_, e) => { if (e.FullPath.Equals(TuningPath, StringComparison.OrdinalIgnoreCase) || e.OldFullPath.Equals(TuningPath, StringComparison.OrdinalIgnoreCase)) _pending[TuningKey] = DateTime.UtcNow; };
            _profileWatcher.Error += (_, _) => _pending[TuningKey] = DateTime.UtcNow;
            _profileWatcher.EnableRaisingEvents = true;
        }
        catch
        {
            _profileWatcher?.Dispose(); _profileWatcher = null;
            _watcher.Dispose(); _watcher = null; _pending.Clear();
            BridgeClient.Send("detach");
            throw;
        }
        Report("Development hot reload enabled. Save assets to apply; F8 refreshes loaded assets.", false);
    }

    private void OnChanged(object sender, FileSystemEventArgs e) => Queue(e.FullPath);

    private void Queue(string fullPath)
    {
        string relative = Path.GetRelativePath(SourceRoot, fullPath).Replace('\\', '/');
        if (relative.StartsWith("../", StringComparison.Ordinal) || relative.StartsWith(".git/", StringComparison.OrdinalIgnoreCase)
            || relative.Split('/').Any(x => x is "bin" or "obj")) return;
        string ext = Path.GetExtension(relative).ToLowerInvariant();
        if (relative.StartsWith("Assets/Shaders/", StringComparison.OrdinalIgnoreCase)
            && (ext is ".fxh" or ".hlsl" || relative.EndsWith(".fxbuild.json", StringComparison.OrdinalIgnoreCase)))
            _pending["!shaders"] = DateTime.UtcNow;
        else if (((relative.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) || relative.StartsWith("Content/", StringComparison.OrdinalIgnoreCase))
            && new[] { ".png", ".rawimg", ".ogg", ".wav", ".xnb", ".fx", ".json", ".luxscript", ".luxscript2", ".shstruct" }.Contains(ext)))
            _pending[relative] = DateTime.UtcNow;
        else if (ext == ".cs" || ext == ".hjson") _pending["!code:" + relative] = DateTime.UtcNow;
    }

    public void Refresh()
    {
        if (!Enabled) Enable();
        string contentRoot = Path.Combine(SourceRoot, "Content");
        if (Directory.Exists(contentRoot))
            foreach (string script in Directory.EnumerateFiles(contentRoot, "*.luxscript2", SearchOption.AllDirectories)) Queue(script);
        foreach (var asset in _target.Assets.GetLoadedAssets())
        {
            string name = asset.Name;
            string[] extensions = name.StartsWith("Assets/Shaders/") ? new[] { ".fx", ".xnb" }
                : new[] { ".png", ".rawimg", ".ogg", ".wav", ".xnb" };
            foreach (string ext in extensions)
                if (File.Exists(Path.Combine(SourceRoot, name + ext))) { Queue(Path.Combine(SourceRoot, name + ext)); break; }
        }
        foreach (string key in _overrides.Keys.ToArray())
            if (!File.Exists(Path.Combine(SourceRoot, key))) Queue(Path.Combine(SourceRoot, key));
        _pending[TuningKey] = DateTime.UtcNow;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.dedServ) return;
        if (_connectPending)
        {
            _connectPending = false;
            if (BridgeClient.Connect())
            {
                try { Enable(); }
                catch (Exception ex) { Report("Hot reload unavailable: " + ex.GetBaseException().Message, true); }
            }
            else Report(BridgeClient.Status, false);
        }
        if (_refresh != null && Terraria.GameInput.PlayerInput.Triggers.JustPressed.KeyStatus.GetValueOrDefault($"{Mod.Name}/{RefreshBinding}"))
            try { Refresh(); }
            catch (Exception ex) { Report(ex.GetBaseException().Message, true); }
        if (!Enabled) return;
        // Resource replacement and GPU/audio work must occur on the game thread, also in menus/auto-pause.
        for (int i = 0; i < 3 && _ready.TryDequeue(out Ready item); i++)
        {
            if (item.Generation != _generation) continue;
            if (item.Error != null) { _failures++; Record(item.Path, "已拒绝", item.Error); Report(item.Error, true); continue; }
            try
            {
                Apply(item);
                string ext = Path.GetExtension(item.Path).ToLowerInvariant();
                bool detectedOnly = ext is ".json" or ".luxscript" or ".shstruct" && item.Path != TuningKey;
                if (!detectedOnly) _successes++;
                string detail = item.Path == TuningKey ? "视觉立即生效；攻击时序下次出招生效"
                    : ext == ".luxscript2" ? "下次播放生效；可重播当前段落"
                    : ext is ".json" or ".luxscript" ? "下次读取生效，不重建现有对象"
                    : ext == ".shstruct" ? "下次放置生效；可重放测试区"
                    : ext is ".ogg" or ".wav" ? "下次播放生效" : "资源已替换，预览已重启";
                Record(item.Path, detectedOnly ? "已检测，待读取" : "已应用", detail);
            }
            catch (Exception ex) { _failures++; Record(item.Path, "已拒绝", ex.GetBaseException().Message); Report($"{item.Path}: {ex.GetBaseException().Message}", true); }
        }
        if (_worker is { IsCompleted: false }) return;
        var batch = _pending.Where(p => DateTime.UtcNow - p.Value > TimeSpan.FromMilliseconds(600))
            .Where(p => ((ICollection<KeyValuePair<string, DateTime>>)_pending).Remove(p)).Select(p => p.Key).ToArray();
        if (batch.Length == 0) return;
        if (batch.Contains("!rescan")) Refresh();
        if (batch.Contains("!shaders"))
            foreach (var asset in _target.Assets.GetLoadedAssets().OfType<Asset<Effect>>())
            {
                string source = Path.Combine(SourceRoot, asset.Name + ".fx");
                if (File.Exists(source)) Queue(source);
            }
        foreach (string code in batch.Where(p => p.StartsWith("!code:", StringComparison.Ordinal)))
            Record(code[6..], "需要构建加载", "代码和注册内容不支持本工具直接替换");
        long generation = _generation;
        string root = SourceRoot;
        // Capture templates on the game thread; workers only read files and run fxc.
        var templates = new Dictionary<string, byte[]>();
        foreach (string path in batch.Where(p => p.EndsWith(".fx", StringComparison.OrdinalIgnoreCase)))
        {
            string xnb = Path.ChangeExtension(path, ".xnb");
            try { templates[path] = File.Exists(Path.Combine(root, xnb)) ? File.ReadAllBytes(Path.Combine(root, xnb)) : _target.GetFileBytes(xnb); }
            catch (Exception ex) { _ready.Enqueue(new(path, path, null, ex.Message, generation)); }
        }
        string cache = Path.Combine(Main.SavePath, "LuxcinderDevTools", "Cache", "Shaders");
        string tuningPath = TuningPath;
        string compiler = Path.Combine(Mod.SourceFolder ?? "", "Tools", "fxc", "fxc.exe");
        if (!File.Exists(compiler)) compiler = Path.Combine(root, "Tools", "LuxcinderDevTools", "Tools", "fxc", "fxc.exe");
        if (!File.Exists(compiler)) compiler = Path.Combine(root, "Tools", "fxc", "fxc.exe");
        _worker = Task.Run(() =>
        {
            foreach (string path in batch.Where(p => !p.StartsWith('!')))
            {
                try
                {
                    string fullPath = path == TuningKey ? tuningPath : Path.Combine(root, path);
                    bool exists = File.Exists(fullPath);
                    byte[] bytes = exists ? File.ReadAllBytes(fullPath) : null;
                    string assetPath = path;
                    if (exists && path.EndsWith(".fx", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!templates.TryGetValue(path, out byte[] template)) continue;
                        bytes = ShaderCompiler.Compile(root, path, cache, template, compiler);
                        assetPath = Path.ChangeExtension(path, ".xnb").Replace('\\', '/');
                    }
                    _ready.Enqueue(new(path, assetPath, bytes, null, generation));
                }
                catch (Exception ex) { _ready.Enqueue(new(path, path, null, $"{path}: {ex.Message}", generation)); }
            }
        });
    }

    public override void OnWorldLoad()
    {
        if (Enabled) _pending[TuningKey] = DateTime.UtcNow;
    }

    private void Apply(Ready item)
    {
        if (item.Path == TuningKey)
        {
            BridgeClient.Require("tuning.apply", item.Bytes == null ? "{}" : System.Text.Encoding.UTF8.GetString(item.Bytes).TrimStart('\uFEFF'));
            BridgeReply snapshot = BridgeClient.Send("snapshot");
            if (snapshot.Ok && snapshot.Data.ValueKind == System.Text.Json.JsonValueKind.Object
                && snapshot.Data.TryGetProperty("tuning", out var tuning))
                Mod.Logger.Info("[HotReload] Active tuning: " + tuning.GetRawText());
            return;
        }
        string ext = Path.GetExtension(item.AssetPath).ToLowerInvariant();
        if (ext == ".luxscript2")
        {
            BridgeClient.Require("dialogue.reload", item.Path);
            UI.DevPanelSystem.Instance?.Notify("脚本已更新，下次播放生效：" + Path.GetFileName(item.Path));
            return;
        }
        if (ext is ".json" or ".luxscript" or ".shstruct") return; // Consumers read source on the next request.
        string name = item.AssetPath[..^ext.Length];
        if (item.Bytes != null)
        {
            using var stream = new MemoryStream(item.Bytes, false);
            // Decode before changing the repository. Failed saves never replace the last good source.
            if (ext is ".png" or ".rawimg") { using var check = _target.Assets.CreateUntracked<Texture2D>(stream, item.AssetPath, AssetRequestMode.ImmediateLoad); }
            else if (ext is ".ogg" or ".wav") { using var check = _target.Assets.CreateUntracked<SoundEffect>(stream, item.AssetPath, AssetRequestMode.ImmediateLoad); }
            else if (ext == ".xnb")
            {
                using var check = _target.Assets.CreateUntracked<Effect>(stream, item.AssetPath, AssetRequestMode.ImmediateLoad);
                if (_target.Assets.GetLoadedAssets().FirstOrDefault(x => x.Name == name) is Asset<Effect> existing)
                {
                    foreach (EffectParameter parameter in existing.Value.Parameters)
                        if (check.Value.Parameters[parameter.Name] is not EffectParameter replacement
                            || replacement.ParameterType != parameter.ParameterType || replacement.RowCount != parameter.RowCount
                            || replacement.ColumnCount != parameter.ColumnCount)
                            throw new InvalidDataException($"Shader interface changed: {parameter.Name}. Preserve the existing interface or rebuild its consumers.");
                    foreach (EffectTechnique technique in existing.Value.Techniques)
                    {
                        EffectTechnique candidate = check.Value.Techniques[technique.Name];
                        if (candidate == null) throw new InvalidDataException("Missing shader technique: " + technique.Name);
                        foreach (EffectPass pass in technique.Passes)
                            if (candidate.Passes[pass.Name] == null) throw new InvalidDataException("Missing shader pass: " + pass.Name);
                    }
                }
            }
            else return;
        }
        var previous = new Dictionary<string, ReloadContentSource>(_overrides, StringComparer.OrdinalIgnoreCase);
        if (item.Bytes == null) _overrides.Remove(item.Path);
        else
        {
            foreach (string key in _overrides.Keys.Where(k => Path.ChangeExtension(k, null) == name).ToArray()) _overrides.Remove(key);
            _overrides[item.Path] = new ReloadContentSource(item.AssetPath, item.Bytes);
        }
        try { CommitSources(); }
        catch
        {
            _overrides.Clear(); foreach (var entry in previous) _overrides.Add(entry.Key, entry.Value);
            CommitSources(); throw;
        }
    }

    private void CommitSources()
    {
        BridgeClient.Require("resources.before");
        _target.Assets.SetSources(_overrides.Values.Cast<IContentSource>().Concat(_baseSources), AssetRequestMode.ImmediateLoad);
        BridgeClient.Require("resources.after");
    }

    public void Disable()
    {
        _generation++;
        _connectPending = false;
        _watcher?.Dispose(); _watcher = null;
        _profileWatcher?.Dispose(); _profileWatcher = null;
        _pending.Clear(); while (_ready.TryDequeue(out _)) { }
        try
        {
            if (_baseSources != null) { _overrides.Clear(); CommitSources(); }
        }
        finally
        {
            if (BridgeClient.Connected) BridgeClient.Require("detach");
        }
    }

    public void SaveCurrentTuning()
    {
        if (!Enabled) throw new InvalidOperationException("Enable hot reload before saving a profile.");
        BridgeReply snapshot = BridgeClient.Send("snapshot");
        if (!snapshot.Ok) throw new InvalidOperationException(snapshot.Message);
        string json = System.Text.Json.JsonSerializer.Serialize(snapshot.Data.GetProperty("tuning"), new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        string temporary = TuningPath + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, TuningPath, true);
        Report("Profile saved: " + TuningPath, false);
    }

    private void Report(string message, bool error)
    {
        _last = message;
        UI.DevPanelSystem.Instance?.Notify(message);
        if (error) Mod.Logger.Warn("[HotReload] " + message); else Mod.Logger.Info("[HotReload] " + message);
        if (!Main.gameMenu) Main.NewText("[LuxReload] " + (message.Length > 400 ? message[..400] + " (see client.log)" : message), error ? Color.OrangeRed : Color.LightSkyBlue);
    }

    public override void Unload()
    {
        _generation++;
        _connectPending = false;
        _watcher?.Dispose(); _watcher = null;
        _profileWatcher?.Dispose(); _profileWatcher = null;
        _pending.Clear(); while (_ready.TryDequeue(out _)) { }
        // Mod owns and disposes the repository; do not reload assets during unload.
        _overrides.Clear(); _baseSources = null;
        // All mod repositories are being torn down; do not create GPU resources here.
        if (BridgeClient.Connected && Terraria.Program.IsMainThread) BridgeClient.Send("detach");
        Instance = null; _refresh = null; _target = null;
    }
}
