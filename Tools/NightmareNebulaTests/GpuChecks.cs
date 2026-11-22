using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Luxcinder.Common.Graphics.NightmareNebula;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

internal static class GpuChecks
{
    private const int Width = 1200, Height = 624;
    [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern bool SetDllDirectory(string path);
    [DllImport("SDL2")] private static extern int SDL_Init(uint flags);
    [DllImport("SDL2")] private static extern IntPtr SDL_CreateWindow(string title, int x, int y, int w, int h, uint flags);
    [DllImport("SDL2")] private static extern void SDL_DestroyWindow(IntPtr window);
    [DllImport("SDL2")] private static extern void SDL_Quit();
    [DllImport("FNA3D")] private static extern uint FNA3D_PrepareWindowAttributes();
    internal static void Run(string[] args)
    {
        SetDllDirectory(Path.Combine(args[1], "Libraries/Native/Windows"));
        if (SDL_Init(0x20) != 0) throw new Exception("SDL video initialization failed.");
        IntPtr window = SDL_CreateWindow("Nebula GPU checks", 0, 0, Width, Height, 8 | FNA3D_PrepareWindowAttributes());
        if (window == IntPtr.Zero) throw new Exception("Could not create a hidden graphics window.");
        try { Render(args, window); }
        finally { SDL_DestroyWindow(window); SDL_Quit(); }
    }

    private static void Render(string[] args, IntPtr window)
    {
        Directory.CreateDirectory(args[2]); Directory.CreateDirectory(Path.Combine(args[2], "frames"));
        using var device = new GraphicsDevice(GraphicsAdapter.DefaultAdapter, GraphicsProfile.Reach,
            new PresentationParameters { DeviceWindowHandle = window, BackBufferWidth = Width, BackBufferHeight = Height,
                DepthStencilFormat = DepthFormat.None, PresentationInterval = PresentInterval.Immediate });
        var services = new GameServiceContainer(); services.AddService(typeof(IGraphicsDeviceService), new DeviceService(device));
        using var content = new ContentManager(services, Path.Combine(args[0], "Assets/Shaders"));
        Effect shader = content.Load<Effect>("NightmareNebula");
        using var batch = new SpriteBatch(device);
        using var pixel = new Texture2D(device, 1, 1); pixel.SetData(new[] { Color.White });
        using var art = new BackdropAssets(device, args[0]);
        NightmareBackdropSprite[] wallSprites = art.Sprites;
        Program.Check(wallSprites.Length == 9 && wallSprites.All(s => s.Texture.Width * 104 == s.Texture.Height * 200),
            "composition loads nine independently replaceable default layers aligned with the arena");
        using var scene = new RenderTarget2D(device, Width, Height, false, SurfaceFormat.Color,
            DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        using var renderer = new NebulaRenderer();
        string[] rows = null;
        if (args.Length > 3)
        {
            using var json = JsonDocument.Parse(File.ReadAllText(args[3])); var root = json.RootElement;
            int ox = root.GetProperty("origin")[0].GetInt32(), oy = root.GetProperty("origin")[1].GetInt32();
            int ax = root.GetProperty("arena")[0].GetInt32() - ox, ay = root.GetProperty("arena")[1].GetInt32() - oy;
            rows = root.GetProperty("rows").EnumerateArray().Skip(ay).Take(104).Select(r => r.GetString()!.Substring(ax, 200)).ToArray();
        }
        bool Open(float x, float y) => rows == null || rows[Math.Clamp((int)y, 0, 103)][Math.Clamp((int)x, 0, 199)] != '1';
        var field = new NebulaFlowField(128, 72, 9127, Open);
        Vector2 eye = new(101, 40);
        void Save(string name, RenderTarget2D texture)
        { using var file = File.Create(Path.Combine(args[2], name + ".png")); texture.SaveAsPng(file, texture.Width, texture.Height); }
        void Prepare(VfxQuality quality = VfxQuality.High, float attack = 1)
        {
            device.SetRenderTarget(scene);
            device.BlendState = BlendState.NonPremultiplied; device.SamplerStates[0] = SamplerState.PointWrap;
            device.Textures[0] = pixel; device.Textures[1] = pixel; device.SamplerStates[1] = SamplerState.PointClamp;
            var viewport = new Viewport(7, 9, 1000, 500); device.Viewport = viewport;
            renderer.Prepare(device, batch, shader, field, quality, eye, attack);
            Program.Check(device.GetRenderTargets().Single().RenderTarget == scene && device.Viewport.Equals(viewport) &&
                device.BlendState == BlendState.NonPremultiplied && device.SamplerStates[0] == SamplerState.PointWrap &&
                device.Textures[0] == pixel && device.Textures[1] == pixel && device.SamplerStates[1] == SamplerState.PointClamp,
                "nebula preparation restores caller target, viewport, textures and draw states");
            device.Viewport = new Viewport(0, 0, Width, Height);
        }
        void Capture(string name, Vector2? player = null, float attack = 1)
        {
            Prepare(attack: attack); device.SetRenderTarget(scene); device.Clear(new Color(22, 16, 31));
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
                RasterizerState.CullNone, null, Matrix.CreateScale(.375f));
            NightmareLivingWall.Draw(batch, wallSprites, Vector2.Zero, Vector2.Zero, 1, field.Time, false, 1, false);
            renderer.Draw(batch, Vector2.Zero, Vector2.Zero, 1f);
            // Production blend/texture/shader; terrain and player markers are explanatory geometry.
            if (rows != null)
                for (int y = 0; y < rows.Length; y++)
                    for (int x = 0; x < rows[y].Length; x++)
                    {
                        if (rows[y][x] == '1') batch.Draw(pixel, new Rectangle(x * 16, y * 16, 16, 16), new Color(55, 42, 71));
                        if (rows[y][x] == '3') batch.Draw(pixel, new Rectangle(x * 16, y * 16, 16, 3), new Color(128, 113, 145));
                    }
            batch.Draw(pixel, new Rectangle(1608, 550, 8, 92), new Color(184, 123, 221));
            if (player.HasValue) batch.Draw(pixel, new Rectangle((int)(player.Value.X * 16) - 10, (int)(player.Value.Y * 16) - 21, 20, 42), new Color(224, 215, 232));
            batch.End(); device.SetRenderTarget(null); Save(name, scene);
        }
        Color[] WallPixels(bool mirror, float intensity, float time = 0, bool reduced = false, NightmareBackdropSprite[] replacements = null)
        {
            device.SetRenderTarget(scene); device.Clear(Color.Transparent);
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None,
                RasterizerState.CullNone, null, Matrix.CreateScale(.375f));
            NightmareLivingWall.Draw(batch, replacements ?? wallSprites, Vector2.Zero, Vector2.Zero, 1, time, mirror, intensity, reduced);
            // The renderer must leave this borrowed batch open.
            batch.Draw(pixel, new Rectangle(-10, -10, 1, 1), Color.White); batch.End();
            device.SetRenderTarget(null); var result = new Color[Width * Height]; scene.GetData(result); return result;
        }
        Color[] normalWall = WallPixels(false, 0), mirroredWall = WallPixels(true, 0);
        int mirrorErrors = 0, mirrorSamples = 0;
        for (int y = 4; y < Height - 4; y += 5)
            for (int x = 4; x < Width - 4; x += 5)
            {
                Color a = normalWall[y * Width + x], b = mirroredWall[y * Width + Width - 1 - x];
                if (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 8) mirrorErrors++;
                mirrorSamples++;
            }
        Program.Check(mirrorErrors < mirrorSamples * .03, "mirrored wall relief follows the reflected chamber without moving the camera");
        Program.Check(normalWall.Count(c => c.A > 100) > normalWall.Length * .8, "wall relief remains visible when VFX intensity is disabled");
        Color[] pulsed = WallPixels(false, 1, 3), reducedPulse = WallPixels(false, 1, 3, true);
        long Delta(Color[] a) => a.Select((c, i) => (long)Math.Abs(c.R - normalWall[i].R) + Math.Abs(c.G - normalWall[i].G) + Math.Abs(c.B - normalWall[i].B)).Sum();
        Program.Check(Delta(pulsed) > 0 && Delta(reducedPulse) < Delta(pulsed), "regional vascular pulses are subtle and respect reduced flashes");
        // Readability guard: wall highlights stay well below the neutral platform/player marks.
        Program.Check(normalWall.Max(c => Math.Max(c.R, Math.Max(c.G, c.B))) < 110,
            "living wall highlights remain dimmer than platforms and attack cues");
        NightmareBackdropLayer flesh = wallSprites.Single(s => s.Placement.Id == "FleshMasses").Placement;
        flesh.Enabled = false;
        Color[] hiddenFlesh = WallPixels(false, 0);
        flesh.Enabled = true;
        Program.Check(Delta(hiddenFlesh) > 1000, "an artist can disable the flesh layer without repainting the other textures");
        using var replacement = new Texture2D(device, 9, 7);
        replacement.SetData(Enumerable.Repeat(new Color(80, 30, 100), 9 * 7).ToArray());
        var placement = new NightmareBackdropLayer { Id = "Replacement", Asset = "Assets/Textures/NightmareArena/Backdrop/Custom",
            X = 15, Y = 20, Width = 10, Height = 8, Opacity = 1 };
        var custom = new[] { new NightmareBackdropSprite(placement, replacement) };
        Color[] customPixels = WallPixels(false, 0, replacements: custom);
        Color[] customMirror = WallPixels(true, 0, replacements: custom);
        int colored = customPixels.Count(c => c.A > 0);
        Program.Check(customPixels[125 * Width + 95].A == 255 && colored == 60 * 48,
            "a new PNG resolution uses the configured tile position and display size without code changes");
        Program.Check(customMirror[125 * Width + 1055].A == 255 && customMirror[125 * Width + 95].A == 0,
            "a custom single decoration uses its full displayed width when mirrored");
        placement.Enabled = false;
        Program.Check(WallPixels(false, 0, replacements: custom).All(c => c.A == 0), "disabled replacement draws no residual artwork");
        foreach (VfxQuality quality in Enum.GetValues<VfxQuality>())
        {
            Prepare(quality); device.SetRenderTarget(null);
            Color[] data = new Color[renderer.Surface.Width * renderer.Surface.Height]; renderer.Surface.GetData(data);
            int visible = data.Count(c => c.A > 10);
            Program.Check(visible > data.Length * .35 && data.All(c => c.R <= c.A + 1 && c.G <= c.A + 1 && c.B <= c.A + 1),
                $"compiled shader renders nonempty premultiplied fog at {quality}");
        }
        Capture("01-connected-field");
        using (var file = File.Create(Path.Combine(args[2], "00-fog-only.png")))
            renderer.Surface.SaveAsPng(file, renderer.Surface.Width, renderer.Surface.Height);
        FogReadabilityChecks.Run(device, batch, shader, renderer, eye, args[2]);
        int allocations = renderer.SurfaceAllocations;
        Capture("02-same-field");
        Program.Check(renderer.SurfaceAllocations == allocations, "steady quality reuses one arena render target");
        Vector2 p = new(55, 56);
        for (int tick = 0; tick < 120; tick++) field.Step(1f / 30, new[] { new NebulaInteractor(p, p) }, ReadOnlySpan<NebulaRay>.Empty);
        Capture("03-player-clearing", p);
        for (int tick = 0; tick < 180; tick++)
        {
            Vector2 next = new(55 + tick * .42f, 56 + MathF.Sin(tick * .035f) * 4);
            field.Step(1f / 30, new[] { new NebulaInteractor(p, next) }, ReadOnlySpan<NebulaRay>.Empty); p = next;
            if (tick % 3 == 0) Capture($"frames/{tick / 3:D3}", p);
        }
        Capture("04-rolling-wake", p);
        for (int tick = 0; tick < 270; tick++) field.Step(1f / 30, ReadOnlySpan<NebulaInteractor>.Empty, ReadOnlySpan<NebulaRay>.Empty);
        Capture("05-refilled-field");
        var rays = new[] { new NebulaRay(new(101, 48), Vector2.Normalize(new Vector2(1, .3f)), 200, 5, 1, .86f) };
        for (int tick = 0; tick < 25; tick++) field.Step(1f / 30, ReadOnlySpan<NebulaInteractor>.Empty, rays);
        Capture("06-laser-corridor", attack: .86f);
        // Include the raised floor layer in the lighting regression, not just upper nebula wisps.
        renderer.Prepare(device, batch, shader, field, VfxQuality.High, eye, 1, floorOpacity: 1);
        LightingChecks.Run(device, batch, content, wallSprites, renderer.Surface, field, pixel, args[2]);

        // The arena surface is independent of camera/zoom; a borrowed batch remains open after composition.
        Prepare(); device.SetRenderTarget(scene); device.Clear(Color.Transparent);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.CreateScale(.375f)); renderer.Draw(batch, Vector2.Zero, new Vector2(16, 8), 1);
        batch.Draw(pixel, Vector2.Zero, Color.White); batch.End(); device.SetRenderTarget(null);
        Program.Check(renderer.Ready, "world composition leaves the caller sprite batch usable");
        using (var discard = new RenderTarget2D(device, 24, 24, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.DiscardContents))
        {
            device.SetRenderTarget(discard); device.Clear(new Color(17, 25, 39));
            renderer.Prepare(device, batch, shader, field, VfxQuality.High, eye, 1);
            Program.Check(!renderer.Ready && device.GetRenderTargets().Single().RenderTarget == discard,
                "foreign discard target is skipped without rebinding");
            device.SetRenderTarget(null); var untouched = new Color[24 * 24]; discard.GetData(untouched);
            Program.Check(untouched.All(c => c.R == 17 && c.G == 25 && c.B == 39), "skipped preparation preserves foreign target pixels");
        }
        Prepare();
        // Validate the world-to-screen result with an exactly representable translation.
        Color[] Composite(Vector2 camera, float zoom)
        {
            device.SetRenderTarget(scene); device.Clear(Color.Transparent);
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
                RasterizerState.CullNone, null, Matrix.CreateScale(zoom));
            renderer.Draw(batch, Vector2.Zero, camera, 1f); batch.End(); device.SetRenderTarget(null);
            var result = new Color[Width * Height]; scene.GetData(result); return result;
        }
        Color[] original = Composite(Vector2.Zero, .375f), translated = Composite(new Vector2(32, 16), .375f);
        int samples = 0, errors = 0;
        for (int y = 0; y < Height - 6; y += 7)
            for (int x = 0; x < Width - 12; x += 7)
            {
                Color a = original[(y + 6) * Width + x + 12], b = translated[y * Width + x];
                if (Math.Abs(a.A - b.A) > 2) errors++; samples++;
            }
        Program.Check(errors < samples * .01f, "camera translation moves the same world fog without resampling a new layout");
        Color[] zoomed = Composite(Vector2.Zero, .75f);
        Program.Check(zoomed.Count(c => c.A > 10) > zoomed.Length / 5, "zoomed composition retains a visible continuous field");
        var times = new double[100];
        device.SetRenderTarget(null);
        for (int i = 0; i < times.Length; i++)
        {
            long t = Stopwatch.GetTimestamp(); renderer.Prepare(device, batch, shader, field, VfxQuality.High, eye, 1);
            // Present forces the graphics queue to submit; this is an isolated harness, not in-game frame time.
            device.Present(); times[i] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
        }
        Array.Sort(times);
        File.WriteAllText(Path.Combine(args[2], "gpu-checks.json"), JsonSerializer.Serialize(new {
            checks = Program.Checks, surface = renderer.SurfaceSize.ToString(),
            cpuSubmitMedianMs = times[50], cpuSubmitP95Ms = times[95], gamePlaytest = false
        }, new JsonSerializerOptions { WriteIndented = true }));
        renderer.Dispose(); renderer.Dispose();
        Program.Check(renderer.SurfaceSize == Point.Zero, "repeatable disposal releases the GPU surface");
    }
    private sealed class BackdropAssets : IDisposable
    {
        internal NightmareBackdropSprite[] Sprites { get; }
        internal BackdropAssets(GraphicsDevice device, string root)
        {
            NightmareBackdropDefinition composition = NightmareBackdropDefinition.Parse(File.ReadAllBytes(Path.Combine(root, NightmareBackdropDefinition.FilePath)));
            var sprites = new List<NightmareBackdropSprite>();
            foreach (NightmareBackdropLayer layer in composition.Layers)
            {
                if (!layer.Enabled || layer.Opacity <= 0) continue;
                using var file = File.OpenRead(Path.Combine(root, layer.Asset + ".png"));
                Texture2D texture = Texture2D.FromStream(device, file);
                var data = new Color[texture.Width * texture.Height]; texture.GetData(data);
                for (int i = 0; i < data.Length; i++) data[i] = Color.FromNonPremultiplied(data[i].R, data[i].G, data[i].B, data[i].A);
                texture.SetData(data); sprites.Add(new NightmareBackdropSprite(layer, texture));
            }
            Sprites = sprites.ToArray();
        }
        public void Dispose() { foreach (NightmareBackdropSprite sprite in Sprites) sprite.Texture.Dispose(); }
    }
    private sealed class DeviceService(GraphicsDevice device) : IGraphicsDeviceService
    {
        public GraphicsDevice GraphicsDevice => device;
        public event EventHandler<EventArgs> DeviceCreated { add { } remove { } }
        public event EventHandler<EventArgs> DeviceDisposing { add { } remove { } }
        public event EventHandler<EventArgs> DeviceReset { add { } remove { } }
        public event EventHandler<EventArgs> DeviceResetting { add { } remove { } }
    }
}
