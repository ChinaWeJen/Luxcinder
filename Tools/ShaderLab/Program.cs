using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

// ShaderLab: 本地 shader 预览台 —— FNA 真实渲染 + 浏览器(CSS)界面
// 用法: ShaderLab.exe "<mod源目录>" "<tML安装目录>"
internal static class Program
{
    private const int W = 720;
    private const int H = 480;
    private const int Port = 5178;

    [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern bool SetDllDirectory(string path);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern IntPtr LoadLibraryW(string path);
    [DllImport("SDL2")] private static extern int SDL_Init(uint flags);
    [DllImport("SDL2")] private static extern IntPtr SDL_CreateWindow(string title, int x, int y, int w, int h, uint flags);
    [DllImport("SDL2")] private static extern void SDL_DestroyWindow(IntPtr window);
    [DllImport("SDL2")] private static extern void SDL_Quit();
    [DllImport("FNA3D")] private static extern uint FNA3D_PrepareWindowAttributes();

    private static string _modRoot;
    private static string _uiRoot;
    private static readonly Dictionary<string, Effect> _effects = new();
    private static readonly Dictionary<string, Texture2D> _textures = new();
    private static string _fxoDir;
    private static volatile string _reloadRequest;
    private static readonly ConcurrentQueue<Query> _queries = new();

    private sealed class Query
    {
        public string Shader;
        public TaskCompletionSource<string> Done = new();
    }
    private static readonly ConcurrentQueue<Job> _jobs = new();

    private sealed class Job
    {
        public string Shader;
        public string Blend;
        public string Shape;
        public string TextureName;
        public Dictionary<string, JsonElement> Params = new();
        public TaskCompletionSource<string> Done = new();
    }

    private static void Main(string[] args)
    {
        _modRoot = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
        string tml = args.Length > 1
            ? args[1]
            : @"C:\Users\Owner\Desktop\Steam01\steamapps\common\tModLoader";

        _uiRoot = Path.Combine(AppContext.BaseDirectory, "ui");
        if (!Directory.Exists(_uiRoot))
            _uiRoot = Path.Combine(_modRoot, "Tools", "ShaderLab", "ui");

        string nativeDir = Path.Combine(tml, "Libraries", "Native", "Windows");
        SetDllDirectory(nativeDir);
        if (Directory.Exists(nativeDir))
            foreach (string dll in Directory.GetFiles(nativeDir, "*.dll"))
                LoadLibraryW(dll);

        SDL_Init(0x20);
        uint flags = FNA3D_PrepareWindowAttributes();
        IntPtr window = SDL_CreateWindow("ShaderLab", 0, 0, W, H, 8 | flags);

        StartHttp();

        try { Run(tml, window); }
        finally { SDL_DestroyWindow(window); SDL_Quit(); }
    }

    private static void Run(string tml, IntPtr window)
    {
        using var gd = new GraphicsDevice(GraphicsAdapter.DefaultAdapter, GraphicsProfile.Reach,
            new PresentationParameters
            {
                DeviceWindowHandle = window,
                BackBufferWidth = W,
                BackBufferHeight = H,
                DepthStencilFormat = DepthFormat.None,
                PresentationInterval = PresentInterval.Immediate
            });

        var services = new GameServiceContainer();
        services.AddService(typeof(IGraphicsDeviceService), new DeviceService(gd));
        using var content = new ContentManager(services, Path.Combine(_modRoot, "Assets/Shaders"));
        using var vanilla = new ContentManager(services,
            Path.Combine(Directory.GetParent(tml)!.FullName, "Terraria/Content"));
        using var batch = new SpriteBatch(gd);
        using var rt = new RenderTarget2D(gd, W, H, false, SurfaceFormat.Color, DepthFormat.None, 0,
            RenderTargetUsage.PreserveContents);

        Texture2D noise = null;
        try { noise = vanilla.Load<Texture2D>("Images/Misc/Perlin"); } catch { }
        if (noise is null) noise = vanilla.Load<Texture2D>("Images/MagicPixel");

        Console.WriteLine($"ShaderLab ready: http://localhost:{Port}/");

        while (true)
        {
            if (_reloadRequest is not null)
            {
                ReloadShader(gd, _reloadRequest);
                _reloadRequest = null;
            }

            while (_queries.TryDequeue(out Query q))
            {
                string json;
                try { json = DescribeParams(gd, content, q.Shader); }
                catch (Exception ex) { json = "{\"error\":\"param query failed\"}"; }
                q.Done.TrySetResult(json);
            }

            while (_jobs.TryDequeue(out Job job))
            {
                string png = null;
                try { png = Render(gd, batch, rt, content, noise, job); }
                catch (Exception ex) { Console.WriteLine("[render] " + ex.Message); }
                job.Done.TrySetResult(png);
            }

            Thread.Sleep(4);
        }
    }

    private static string Render(GraphicsDevice gd, SpriteBatch batch, RenderTarget2D rt, ContentManager content,
        Texture2D noise, Job job)
    {
        Effect fx = GetEffect(gd, content, job.Shader);

        gd.SetRenderTarget(rt);
        gd.Clear(new Color(12, 10, 18));
        gd.Viewport = new Viewport(0, 0, W, H);
        gd.ScissorRectangle = new Rectangle(0, 0, W, H);
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        foreach (var kv in job.Params)
        {
            var p = fx.Parameters[kv.Key];
            if (p is null) continue;
            JsonElement v = kv.Value;
            if (v.ValueKind == JsonValueKind.Number)
                p.SetValue((float)v.GetDouble());
            else if (v.ValueKind == JsonValueKind.Array)
            {
                var vals = v.EnumerateArray().Select(e => (float)e.GetDouble()).ToArray();
                if (vals.Length == 2) p.SetValue(new Vector2(vals[0], vals[1]));
                else if (vals.Length == 3) p.SetValue(new Vector3(vals[0], vals[1], vals[2]));
                else if (vals.Length == 4) p.SetValue(new Vector4(vals[0], vals[1], vals[2], vals[3]));
            }
        }

        // 这类 shader 的 VS 是 mul(pos, MatrixTransform)，期望的是屏幕坐标 -> NDC 的投影；
        // 传 Identity 会让 0..W / 0..H 被当成 NDC，只剩右上四分之一
        fx.Parameters["MatrixTransform"]?.SetValue(
            Matrix.CreateOrthographicOffCenter(0, W, H, 0, 0, 1));
        fx.Parameters["uTime"]?.SetValue((float)(DateTime.UtcNow.TimeOfDay.TotalSeconds % 1000.0));
        fx.Parameters["uOpacity"]?.SetValue(1f);

        Texture2D tex = LoadTexture(gd, job.TextureName) ?? noise;

        BlendState blend = (job.Blend ?? "").ToLowerInvariant() switch
        {
            "alpha" => BlendState.AlphaBlend,
            "nonpremultiplied" => BlendState.NonPremultiplied,
            "additive" => BlendState.Additive,
            _ => fx.Parameters["uDeep"] is null ? BlendState.Additive : BlendState.AlphaBlend,
        };

        Rectangle dest = (job.Shape ?? "full").ToLowerInvariant() switch
        {
            "strip" => new Rectangle(0, (int)(H * 0.375f), W, (int)(H * 0.25f)),
            "circle" => new Rectangle(W / 6, H / 6, W * 2 / 3, H * 2 / 3),
            "quad" => new Rectangle(W / 8, H / 8, W * 3 / 4, H * 3 / 4),
            _ => new Rectangle(0, 0, W, H),
        };

        using (var sb = new SpriteBatch(gd))
        {
            bool begun = false;
            try
            {
                sb.Begin(SpriteSortMode.Immediate, blend, SamplerState.LinearWrap,
                    DepthStencilState.None, RasterizerState.CullNone, fx, Matrix.Identity);
                begun = true;
                sb.Draw(tex, dest, new Rectangle(0, 0, Math.Max(1, dest.Width), Math.Max(1, dest.Height)), Color.White);
            }
            finally
            {
                if (begun)
                {
                    try { sb.End(); } catch { }
                }
            }
        }

        gd.SetRenderTarget(null);
        using var ms = new MemoryStream();
        using (var img = new Texture2D(gd, W, H))
        {
            var data = new Color[W * H];
            rt.GetData(data);
            img.SetData(data);
            img.SaveAsPng(ms, W, H);
        }

        return "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
    }

    // ---------------- 极简 HTTP（TcpListener，避开 http.sys 的权限问题） ----------------

    private static void StartHttp()
    {
        var thread = new Thread(() =>
        {
            try
            {
                var listener = new TcpListener(IPAddress.Loopback, Port);
                listener.Start();
                Console.WriteLine("[http] listening " + Port);
                while (true)
                {
                    TcpClient client = listener.AcceptTcpClient();
                    _ = Task.Run(() => HandleClient(client));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[http] " + ex);
            }
        }) { IsBackground = true };
        thread.Start();
    }

    private static async Task HandleClient(TcpClient client)
    {
        using var _ = client;
        try
        {
            var stream = client.GetStream();
            var buffer = new byte[1 << 16];
            int read = await stream.ReadAsync(buffer);
            if (read <= 0) return;

            string head = Encoding.UTF8.GetString(buffer, 0, read);
            int sep = head.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (sep < 0) return;

            string headerPart = head[..sep];
            string body = head[(sep + 4)..];
            string[] lines = headerPart.Split("\r\n");
            string[] request = lines[0].Split(' ');
            string method = request[0];
            string path = request[1];

            int contentLength = 0;
            foreach (string line in lines.Skip(1))
                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    contentLength = int.Parse(line[15..].Trim());

            while (body.Length < contentLength)
            {
                int more = await stream.ReadAsync(buffer);
                if (more <= 0) break;
                body += Encoding.UTF8.GetString(buffer, 0, more);
            }

            if (method == "GET" && (path == "/" || path == "/index.html"))
                await SendFile(stream, Path.Combine(_uiRoot, "index.html"), "text/html; charset=utf-8");
            else if (method == "GET" && path == "/style.css")
                await SendFile(stream, Path.Combine(_uiRoot, "style.css"), "text/css; charset=utf-8");
            else if (method == "GET" && path == "/app.js")
                await SendFile(stream, Path.Combine(_uiRoot, "app.js"), "application/javascript; charset=utf-8");
            else if (method == "GET" && path == "/shaders")
                await SendText(stream, "application/json; charset=utf-8",
                    JsonSerializer.Serialize(new { shaders = ShaderNames() }));
            else if (method == "POST" && path.StartsWith("/render"))
            {
                var job = new Job();
                if (contentLength > 0)
                {
                    using var doc = JsonDocument.Parse(body);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("shader", out var s)) job.Shader = s.GetString();
                    if (root.TryGetProperty("blend", out var bl)) job.Blend = bl.GetString();
                    if (root.TryGetProperty("shape", out var shp)) job.Shape = shp.GetString();
                    if (root.TryGetProperty("texture", out var texName)) job.TextureName = texName.GetString();
                    if (root.TryGetProperty("params", out var ps) && ps.ValueKind == JsonValueKind.Object)
                        foreach (var p in ps.EnumerateObject())
                            job.Params[p.Name] = p.Value.Clone();
                }

                if (string.IsNullOrEmpty(job.Shader))
                {
                    await SendText(stream, "text/plain", "no shader");
                    return;
                }

                _jobs.Enqueue(job);
                string png = await job.Done.Task;
                await SendText(stream, "application/json; charset=utf-8",
                    JsonSerializer.Serialize(new { png = png ?? "" }));
            }
            else if (method == "GET" && path.StartsWith("/fxmtime"))
            {
                string name = "";
                int q = path.IndexOf("shader=", StringComparison.Ordinal);
                if (q >= 0) name = Uri.UnescapeDataString(path[(q + 7)..]);
                long mtime = 0;
                string fx = Path.Combine(_modRoot, "Assets/Shaders", name + ".fx");
                if (File.Exists(fx))
                    mtime = new DateTimeOffset(File.GetLastWriteTimeUtc(fx)).ToUnixTimeMilliseconds();
                await SendText(stream, "application/json; charset=utf-8",
                    JsonSerializer.Serialize(new { mtime }));
            }
            else if (method == "GET" && path == "/textures")
                await SendText(stream, "application/json; charset=utf-8",
                    JsonSerializer.Serialize(new { textures = TextureNames() }));
            else if (method == "GET" && path.StartsWith("/params"))
            {
                string pname = "";
                int qi = path.IndexOf("shader=", StringComparison.Ordinal);
                if (qi >= 0) pname = Uri.UnescapeDataString(path[(qi + 7)..]);
                var query = new Query { Shader = pname };
                _queries.Enqueue(query);
                await SendText(stream, "application/json; charset=utf-8", await query.Done.Task);
            }
            else if (method == "POST" && path.StartsWith("/reload"))
            {
                string name = "";
                int q = path.IndexOf("shader=", StringComparison.Ordinal);
                if (q >= 0) name = Uri.UnescapeDataString(path[(q + 7)..]);
                _reloadRequest = name;
                await SendText(stream, "application/json", "{\"ok\":true}");
            }
            else
                await SendText(stream, "text/plain", "not found");
        }
        catch (Exception ex)
        {
            Console.WriteLine("[http] " + ex.Message);
        }
    }

    private static string[] ShaderNames()
    {
        string dir = Path.Combine(_modRoot, "Assets/Shaders");
        if (!Directory.Exists(dir)) return Array.Empty<string>();
        return Directory.GetFiles(dir, "*.xnb")
            .Select(f => Path.GetFileNameWithoutExtension(f))
            .Where(n => File.Exists(Path.Combine(dir, n + ".fx")))
            .OrderBy(n => n)
            .ToArray();
    }

    private static async Task SendFile(NetworkStream stream, string file, string type)
    {
        if (!File.Exists(file))
        {
            await SendText(stream, "text/plain", "missing " + Path.GetFileName(file));
            return;
        }
        byte[] data = await File.ReadAllBytesAsync(file);
        await SendRaw(stream, type, data);
    }

    private static Task SendText(NetworkStream stream, string type, string text)
        => SendRaw(stream, type, Encoding.UTF8.GetBytes(text));

    private static async Task SendRaw(NetworkStream stream, string type, byte[] data)
    {
        string header = $"HTTP/1.1 200 OK\r\nContent-Type: {type}\r\nContent-Length: {data.Length}\r\nConnection: close\r\n\r\n";
        byte[] headBytes = Encoding.ASCII.GetBytes(header);
        await stream.WriteAsync(headBytes);
        await stream.WriteAsync(data);
        await stream.FlushAsync();
    }
    /// <summary>取 Effect：有 .fx 就用 fxc 现编（改完点"重编"立刻生效），否则读 .xnb。</summary>
    private static Effect GetEffect(GraphicsDevice gd, ContentManager content, string name)
    {
        if (_effects.TryGetValue(name, out Effect cached) && cached is { IsDisposed: false })
            return cached;

        Effect made = null;
        string fx = Path.Combine(_modRoot, "Assets/Shaders", name + ".fx");
        string fxc = Path.Combine(Path.GetTempPath(), "opencode", "fxc", "fxc.exe");
        if (File.Exists(fx) && File.Exists(fxc))
        {
            _fxoDir ??= Path.Combine(AppContext.BaseDirectory, "fxo");
            Directory.CreateDirectory(_fxoDir);
            string fxo = Path.Combine(_fxoDir, name + ".fxo");
            bool stale = !File.Exists(fxo) || File.GetLastWriteTimeUtc(fx) > File.GetLastWriteTimeUtc(fxo);
            if (stale)
            {
                var psi = new System.Diagnostics.ProcessStartInfo(fxc,
                    $"/T fx_2_0 /nologo /Fo \"{fxo}\" \"{fx}\"")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using var proc = System.Diagnostics.Process.Start(psi);
                proc.WaitForExit(20000);
                Console.WriteLine($"[fxc] {name} exit={proc.ExitCode} stale={stale}");
            }

            if (File.Exists(fxo))
            {
                try { made = new Effect(gd, File.ReadAllBytes(fxo)); }
                catch (Exception ex) { Console.WriteLine($"[fxc] {name} load failed: {ex.Message}"); }
            }
        }

        if (made is null)
            made = content.Load<Effect>(name);

        _effects[name] = made;
        return made;
    }

    /// <summary>丢掉缓存，下次渲染重新编 .fx。</summary>
    /// <summary>把 Effect 的参数表导出成 JSON，供前端自动生成滑条。</summary>
    /// <summary>从 Assets/Textures 里按名字读 PNG（带缓存），给噪声库下拉用。</summary>
    private static Texture2D LoadTexture(GraphicsDevice gd, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        if (_textures.TryGetValue(name, out Texture2D cached) && cached is { IsDisposed: false })
            return cached;

        if (name.StartsWith("@", StringComparison.Ordinal))
        {
            var mask = MakeMask(gd, name);
            if (mask != null)
                _textures[name] = mask;
            return mask;
        }

        string dir = Path.Combine(_modRoot, "Assets/Textures");
        if (!Directory.Exists(dir))
            return null;

        string file = Directory.GetFiles(dir, name + ".png", SearchOption.AllDirectories).FirstOrDefault();
        if (file is null)
            return null;

        try
        {
            using var fs = File.OpenRead(file);
            var tex = Texture2D.FromStream(gd, fs);
            _textures[name] = tex;
            return tex;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[tex] {name}: {ex.Message}");
            return null;
        }
    }

    /// <summary>程序化遮罩：给"文字/名字类" shader 一个真实的输入轮廓，而不是噪声。</summary>
    private static Texture2D MakeMask(GraphicsDevice gd, string kind)
    {
        using var rt = new RenderTarget2D(gd, W, H, false, SurfaceFormat.Color, DepthFormat.None, 0,
            RenderTargetUsage.PreserveContents);

        var px = new Texture2D(gd, 1, 1);
        px.SetData(new[] { Color.White });

        gd.SetRenderTarget(rt);
        gd.Clear(Color.Transparent);
        gd.Viewport = new Viewport(0, 0, W, H);
        gd.ScissorRectangle = new Rectangle(0, 0, W, H);
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        using (var sb = new SpriteBatch(gd))
        {
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone);

            if (kind == "@glyph")
            {
                // 两三个粗笔画，够让描边/结霜类 shader 显出结构
                int cx = W / 2, cy = H / 2, s = Math.Min(W, H) / 3;
                void Bar(int x, int y, int w, int h) => sb.Draw(px, new Rectangle(x, y, w, h), Color.White);
                Bar(cx - s, cy - s, s * 2, s / 3);           // 上横
                Bar(cx - s, cy, s * 2, s / 3);               // 中横
                Bar(cx - s, cy + s, s * 2, s / 3);           // 下横
                Bar(cx - s / 2, cy - s, s / 3, s * 3);       // 左竖
                Bar(cx + s / 6, cy - s, s / 3, s * 3);       // 右竖
            }
            else if (kind == "@bar")
            {
                sb.Draw(px, new Rectangle(0, (int)(H * 0.40f), W, (int)(H * 0.20f)), Color.White);
            }
            else // @circle
            {
                sb.Draw(px, new Rectangle(W / 2 - H / 5, H / 2 - H / 5, H * 2 / 5, H * 2 / 5), Color.White);
            }

            sb.End();
        }

        gd.SetRenderTarget(null);
        px.Dispose();

        var copy = new RenderTarget2D(gd, W, H, false, SurfaceFormat.Color, DepthFormat.None, 0,
            RenderTargetUsage.PreserveContents);
        gd.SetRenderTarget(copy);
        gd.Clear(Color.Transparent);
        using (var sb2 = new SpriteBatch(gd))
        {
            sb2.Begin(SpriteSortMode.Immediate, BlendState.Opaque);
            sb2.Draw(rt, Vector2.Zero, Color.White);
            sb2.End();
        }
        gd.SetRenderTarget(null);
        return copy;
    }

    private static string[] TextureNames()
    {
        string dir = Path.Combine(_modRoot, "Assets/Textures");
        if (!Directory.Exists(dir)) return Array.Empty<string>();
        return Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories)
            .Select(Path.GetFileNameWithoutExtension)
            .Distinct()
            .OrderBy(n => n)
            .ToArray();
    }

    /// <summary>按 shader 名字猜一个能看出效果的预览配方（贴图 / 形状 / 合成）。</summary>
    private static (string texture, string shape, string blend) Recipe(string name)
    {
        string n = name ?? "";
        bool Has(params string[] keys)
        {
            foreach (string k in keys)
                if (n.Contains(k, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        // 名字 / 稀有度 / 文字：要字形遮罩
        if (Has("Name", "Rarity", "Text", "Glyph"))
            return ("@glyph", "quad", "alpha");

        // 拖尾 / 光束 / 挥砍：长条
        if (Has("Trail", "Beam", "Slash", "Streak", "Whip", "Swing", "Arrow", "Bolt"))
            return ("@bar", "strip", "additive");

        // 液体（溶液）/ 屏幕雾：半透明，走圆/全屏 + AlphaBlend
        if (Has("Solution"))
            return ("@circle", "circle", "alpha");
        if (Has("Haze"))
            return ("", "full", "alpha");

        // 光环 / 爆发 / 雾 / 门
        if (Has("Portal", "Orbit", "Ring", "Burst", "Pulse", "Fog", "Gas", "Wave", "Dream", "Vine", "Laser", "Scorch", "Spark", "Muzzle", "Nebula"))
            return ("@circle", "circle", "additive");

        // 全屏滤镜
        if (Has("Screen", "Filter", "Shatter", "Refraction", "Walls", "Environment", "Composite", "Procedural"))
            return ("", "full", "alpha");

        return ("", "full", "additive");
    }

    private static string DescribeParams(GraphicsDevice gd, ContentManager content, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "{\"params\":[]}";

        Effect fx = GetEffect(gd, content, name);
        var list = new List<object>();

        foreach (EffectParameter prm in fx.Parameters)
        {
            if (prm.Name == "MatrixTransform")
                continue;

            string type = null;
            object value = null;
            try
            {
                // FNA 里 ParameterClass/ParameterType 不可靠，直接看行列数：
                // 标量 = 1x1；float2/3/4 = 1x2 / 1x3 / 1x4；矩阵 RowCount > 1（跳过）
                if (prm.RowCount <= 1 && prm.ColumnCount == 1)
                {
                    type = "float";
                    value = prm.GetValueSingle();
                }
                else if (prm.RowCount <= 1 && prm.ColumnCount == 2)
                {
                    var v = prm.GetValueVector2();
                    type = "vec2";
                    value = new[] { v.X, v.Y };
                }
                else if (prm.RowCount <= 1 && prm.ColumnCount == 3)
                {
                    var v = prm.GetValueVector3();
                    type = "vec3";
                    value = new[] { v.X, v.Y, v.Z };
                }
                else if (prm.RowCount <= 1 && prm.ColumnCount == 4)
                {
                    var v = prm.GetValueVector4();
                    type = "vec4";
                    value = new[] { v.X, v.Y, v.Z, v.W };
                }
            }
            catch { continue; }

            if (type is null)
                continue;

            list.Add(new { name = prm.Name, type, value });
        }

        var (tex, shape, blend) = Recipe(name);
        return JsonSerializer.Serialize(new { @params = list, recipe = new { texture = tex, shape, blend } });
    }

    private static void ReloadShader(GraphicsDevice gd, string name)
    {
        if (_effects.Remove(name, out Effect old))
        {
            try { old.Dispose(); } catch { }
        }

        if (!string.IsNullOrEmpty(name) && _fxoDir is not null)
        {
            string fxo = Path.Combine(_fxoDir, name + ".fxo");
            try { if (File.Exists(fxo)) File.Delete(fxo); } catch { }
        }
    }

    }

internal sealed class DeviceService : IGraphicsDeviceService
{
    public GraphicsDevice GraphicsDevice { get; }
#pragma warning disable CS0067
    public event EventHandler<EventArgs> DeviceCreated;
    public event EventHandler<EventArgs> DeviceDisposing;
    public event EventHandler<EventArgs> DeviceReset;
    public event EventHandler<EventArgs> DeviceResetting;
#pragma warning restore CS0067

    public DeviceService(GraphicsDevice device) => GraphicsDevice = device;
}
