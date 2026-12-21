using System.Runtime.InteropServices;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

internal static class Program
{
    private const int Width = 640, Height = 400;
    [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern bool SetDllDirectory(string path);
    [DllImport("SDL2")] private static extern int SDL_Init(uint flags);
    [DllImport("SDL2")] private static extern IntPtr SDL_CreateWindow(string title, int x, int y, int w, int h, uint flags);
    [DllImport("SDL2")] private static extern void SDL_DestroyWindow(IntPtr window);
    [DllImport("SDL2")] private static extern void SDL_Quit();
    [DllImport("FNA3D")] private static extern uint FNA3D_PrepareWindowAttributes();
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length < 3) throw new ArgumentException("Pass the mod source, tModLoader install, and output folder; optionally --capture.");
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("This GPU harness currently uses the Windows native runtime.");
        SetDllDirectory(Path.Combine(args[1], "Libraries/Native/Windows"));
        if (SDL_Init(0x20) != 0) throw new Exception("SDL video initialization failed.");
        uint flags = FNA3D_PrepareWindowAttributes();
        IntPtr window = SDL_CreateWindow("LuxVfx render checks", 0, 0, Width, Height, 8 | flags);
        if (window == IntPtr.Zero) throw new Exception("Hidden render window creation failed.");
        try { Run(args, window); }
        finally { SDL_DestroyWindow(window); SDL_Quit(); }
    }
    private static void Run(string[] args, IntPtr window)
    {
        Directory.CreateDirectory(args[2]);
        using var gd = new GraphicsDevice(GraphicsAdapter.DefaultAdapter,
            args.Contains("--trails") ? GraphicsProfile.HiDef : GraphicsProfile.Reach,
            new PresentationParameters { DeviceWindowHandle = window, BackBufferWidth = Width, BackBufferHeight = Height,
                DepthStencilFormat = DepthFormat.None, PresentationInterval = PresentInterval.Immediate });
        var services = new GameServiceContainer(); services.AddService(typeof(IGraphicsDeviceService), new DeviceService(gd));
        using var content = new ContentManager(services, Path.Combine(args[0], "Assets/Shaders"));
        using var original = new ContentManager(services, Path.Combine(Directory.GetParent(args[1])!.FullName, "Terraria/Content"));
        Texture2D pixel = original.Load<Texture2D>("Images/MagicPixel");
        Effect shader = content.Load<Effect>("LuxVfxProcedural");
        Effect beam = content.Load<Effect>("AquariusPrismBeam"), wave = content.Load<Effect>("AquariusAbyssShockwave");
        using var batch = new SpriteBatch(gd);
        if (args.Contains("--trails"))
        {
            SlashTrailAeCheck.Run(gd, content, args[0], args[2]);
            return;
        }
        if (args.Contains("--laser"))
        {
            LaserCheck.Run(gd, content, original, args[2]);
            return;
        }
        if (args.Contains("--benchmark2") || args.Contains("--benchmark3") || args.Contains("--benchmark4"))
        {
            VfxBenchmark.RunExpanded(gd,batch,pixel,shader,content.Load<Effect>("LuxVfxComposite"),original.Load<Texture2D>("Images/Item_1"),args[2],args.Contains("--benchmark3"),args.Contains("--benchmark4"));
            return;
        }
        if (args.Contains("--benchmark"))
        {
            VfxBenchmark.Run(gd, batch, pixel, shader, args[2]);
            return;
        }
        using var scene = new RenderTarget2D(gd, Width, Height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        using var renderer = new VfxRenderer();
        using var marker = new Texture2D(gd, 1, 1); marker.SetData(new[] { Color.White });
        using var vertices = new VertexBuffer(gd, typeof(VertexPositionColor), 3, BufferUsage.WriteOnly);
        using var indices = new IndexBuffer(gd, IndexElementSize.SixteenBits, 3, BufferUsage.WriteOnly);
        int checks = 0;
        void Check(bool value, string name)
        { if (!value) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }
        var frame = new VfxFrame(Vector2.Zero, Matrix.Identity, new Vector2(Width, Height), 1f, 2.5f);
        var settings = VfxSettings.Default;
        var full = new Rectangle(0, 0, Width, Height);
        var pool = new VfxPool();
        Color[] Read()
        {
            gd.SetRenderTarget(null);
            var data = new Color[Width * Height]; scene.GetData(data); return data;
        }
        bool Dark(Color[] data) => data.All(c => c.R == 0 && c.G == 0 && c.B == 0);
        void Save(Color[] data, string filename)
        {
            using var image = new Texture2D(gd, Width, Height); image.SetData(data);
            using var file = File.Create(Path.Combine(args[2], filename + ".png")); image.SaveAsPng(file, Width, Height);
        }
        void ResetState()
        {
            gd.SetRenderTarget(scene); gd.Clear(Color.Black);
            gd.Viewport = new Viewport(0, 0, Width, Height); gd.ScissorRectangle = full;
            gd.BlendState = BlendState.NonPremultiplied; gd.SamplerStates[0] = SamplerState.PointWrap;
            gd.RasterizerState = RasterizerState.CullClockwise; gd.DepthStencilState = DepthStencilState.None;
            gd.Textures[0] = marker;
            gd.Textures[1] = marker; gd.SamplerStates[1] = SamplerState.PointWrap;
            gd.SetVertexBuffer(vertices); gd.Indices = indices;
        }
        bool StateRestored() => ReferenceEquals(gd.GetRenderTargets().Single().RenderTarget, scene)
            && ReferenceEquals(gd.BlendState, BlendState.NonPremultiplied)
            && ReferenceEquals(gd.SamplerStates[0], SamplerState.PointWrap)
            && ReferenceEquals(gd.RasterizerState, RasterizerState.CullClockwise)
            && ReferenceEquals(gd.Textures[0], marker)
            && gd.Viewport.Width == Width && gd.Viewport.Height == Height;
        Color[] Render(VfxSettings options, VfxFrame? prepared = null, VfxFrame? drawn = null, Vector2? offset = null)
        {
            ResetState();
            renderer.Prepare(gd, batch, pixel, shader, prepared ?? frame, pool, options);
            Check(StateRestored(), "preparation restores target, viewport, texture and draw states");
            renderer.Draw(gd, batch, drawn ?? prepared ?? frame, offset ?? Vector2.Zero);
            Check(StateRestored(), "composition restores target and draw states");
            Check(gd.GetVertexBuffers().Single().VertexBuffer == vertices && gd.Indices == indices
                && gd.Textures[1] == marker && gd.SamplerStates[1] == SamplerState.PointWrap,
                "composition preserves primitive buffers and additional texture slots");
            // A fresh batch must still be legal after both library stages.
            batch.Begin(); batch.End();
            return Read();
        }
        Check(pixel.Width == 1 && pixel.Height == 1000, "tests use the original game MagicPixel dimensions");
        foreach (var preset in new[] { VfxPresets.AbyssImpact, VfxPresets.AetherCharge, VfxPresets.SpatialRift })
        foreach (VfxQuality quality in Enum.GetValues<VfxQuality>())
        {
            pool.Clear(); pool.Emit(preset, new Vector2(Width / 2, Height / 2), new VfxOptions { Seed = 42 }, 128);
            for (int tick = 0; tick < preset.DurationTicks / 3; tick++) pool.Update(128);
            var options = settings with { Quality = quality };
            Color[] result = Render(options);
            Check(!Dark(result), "packaged preset renders at quality " + quality + ": " + preset.Kind);
            Check(renderer.SurfaceSize == new Point((int)MathF.Ceiling(Width * options.Profile.ResolutionScale),
                (int)MathF.Ceiling(Height * options.Profile.ResolutionScale)), "quality changes actual surface resolution");
            Save(result, preset.Kind + "-" + quality);
        }
        int allocations = renderer.SurfaceAllocations;
        Render(settings with { Quality = VfxQuality.Cinematic });
        Check(renderer.SurfaceAllocations == allocations, "unchanged size and quality reuse the shared render target");
        foreach (float zoom in new[] { 0.5f, 1f, 2f, 3f })
        foreach (Vector2 center in new[] { new Vector2(Width / 2, Height / 2), Vector2.Zero, new Vector2(Width, Height) })
        {
            pool.Clear(); pool.Emit(VfxPresets.SpatialRift, center / zoom, new VfxOptions { Seed = 7 }, 24);
            for (int tick = 0; tick < 40; tick++) pool.Update(24);
            var zoomed = frame with { Zoom = zoom, View = Matrix.CreateScale(zoom, zoom, 1) };
            Check(!Dark(Render(settings, zoomed)), $"zoom and edge clipping retain visible geometry: {zoom}, {center}");
        }
        pool.Clear(); pool.Emit(VfxPresets.AetherCharge, new Vector2(300, 200), new VfxOptions { Seed = 42 }, 24);
        for (int tick = 0; tick < 60; tick++) pool.Update(24);
        Color[] normal = Render(settings);
        Color[] shifted = Render(settings, frame, frame with { Camera = new Vector2(16, 8) });
        (double X, double Y) Center(Color[] data)
        {
            double weight = 0, x = 0, y = 0;
            for (int i = 0; i < data.Length; i++)
            { double w = data[i].R + data[i].G + data[i].B; weight += w; x += w * (i % Width); y += w * (i / Width); }
            return (x / weight, y / weight);
        }
        var a = Center(normal); var b = Center(shifted);
        Check(Math.Abs(a.X - b.X - 16) < 1 && Math.Abs(a.Y - b.Y - 8) < 1,
            "composition reconciles camera movement after preparation");
        var padded = Center(Render(settings, offset: new Vector2(12, 10)));
        Check(Math.Abs(padded.X - a.X - 12) < 1 && Math.Abs(padded.Y - a.Y - 10) < 1,
            "padded world targets receive the explicit tile offset");
        Check(Dark(Render(settings with { Intensity = 0f })), "global intensity zero composites no residual effect");
        pool.Move(pool.Items[0].Id, new Vector2(100000, 100000));
        Check(Dark(Render(settings)) && renderer.VisibleCount == 0, "offscreen effects are culled before drawing");
        using (var offscreenRenderer = new VfxRenderer())
        {
            offscreenRenderer.Prepare(gd, batch, pixel, shader, frame, pool, settings);
            Check(offscreenRenderer.SurfaceAllocations == 0, "fully culled pools allocate no surface");
        }
        pool.Move(pool.Items[0].Id, new Vector2(320, 200));
        using (var discard = new RenderTarget2D(gd, Width, Height, false, SurfaceFormat.Color,
            DepthFormat.None, 0, RenderTargetUsage.DiscardContents))
        {
            gd.SetRenderTarget(discard); gd.Clear(new Color(13, 27, 39));
            renderer.Prepare(gd, batch, pixel, shader, frame, pool, settings);
            Check(gd.GetRenderTargets().Single().RenderTarget == discard && renderer.SkipReason == "active discard target",
                "preparation skips an active discard target without rebinding or erasing its content");
            renderer.Draw(gd, batch, frame, Vector2.Zero);
            gd.SetRenderTarget(null);
            Color[] sentinel = new Color[Width * Height]; discard.GetData(sentinel);
            Check(sentinel.All(c => c.R == 13 && c.G == 27 && c.B == 39), "foreign discard target pixels survive the skipped frame");
        }
        ResetState();
        gd.Viewport = new Viewport(11, 17, 500, 300); gd.ScissorRectangle = new Rectangle(30, 40, 150, 120);
        renderer.Prepare(gd, batch, pixel, shader, frame, pool, settings);
        renderer.Draw(gd, batch, frame, Vector2.Zero);
        Check(gd.Viewport.X == 11 && gd.Viewport.Y == 17 && gd.Viewport.Width == 500
            && gd.ScissorRectangle == new Rectangle(30,40,150,120), "foreign custom viewport and scissor survive both rendering stages");
        Check(Dark(Render(settings, frame with { View = new Matrix() })), "singular camera matrices skip rendering without corrupting graphics state");
        pool.Clear();
        for (int i = 0; i < 96; i++) pool.Emit(VfxPresets.SpatialRift with { Radius = 2048 },
            new Vector2(320,200), new VfxOptions { Scale = 2, Seed = i }, 96, true);
        for (int i = 0; i < 4; i++) pool.Update(96);
        Render(settings);
        Check(renderer.ResolutionScale < 1f && renderer.VisibleCount == 96,
            "coverage budget reduces surface resolution while retaining all active instances");
        int pressureAllocations = renderer.SurfaceAllocations;
        for (int i = 0; i < 20; i++)
        {
            renderer.Prepare(gd, batch, pixel, shader, frame, pool, settings);
            renderer.Draw(gd, batch, frame, Vector2.Zero);
        }
        Check(renderer.SurfaceAllocations == pressureAllocations, "steady high coverage reuses its reduced surface");
        pool.Clear(); pool.Emit(VfxPresets.AetherCharge, new Vector2(320,200), new VfxOptions(), 96, true);
        for (int i = 0; i < 4; i++) pool.Update(96);
        for (int i = 0; i < 120; i++) renderer.Prepare(gd, batch, pixel, shader, frame, pool, settings);
        Check(renderer.ResolutionScale == 1f, "quality recovers after sustained low coverage without rapid reallocations");
        renderer.Prepare(gd, batch, pixel, shader, frame with { Size = new Vector2(40000, 1000) }, pool, settings);
        Check(renderer.SurfaceSize.X <= 4096 && renderer.SurfaceSize.Y <= 4096,
            "surface dimension cap remains valid beyond the minimum adaptive resolution tier");

        var material = new ProceduralVfxMaterial(shader);
        Matrix projection = Matrix.CreateOrthographicOffCenter(0, Width, Height, 0, 0, 1);
        Color[] Direct(VfxInstance item, VfxSettings options, bool bounded, float time = 2.5f)
        {
            gd.SetRenderTarget(scene); gd.Clear(Color.Black);
            material.Configure(item, item.Position, 1f, projection, time, options);
            batch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, shader);
            int radius = (int)MathF.Ceiling(item.Preset.Radius * item.Options.Scale * 1.35f + 2);
            batch.Draw(pixel, bounded ? new Rectangle((int)item.Position.X - radius, (int)item.Position.Y - radius,
                radius * 2, radius * 2) : full, Color.White);
            batch.End(); return Read();
        }
        foreach (VfxPreset preset in new[] { VfxPresets.AbyssImpact, VfxPresets.AetherCharge, VfxPresets.SpatialRift })
        foreach (float phase in new[] { 0.05f, 0.2f, 0.5f, 0.8f, 0.98f })
        {
            var item = new VfxInstance { Id = 42, Preset = preset, Position = new Vector2(320,200),
                Options = new VfxOptions { Rotation = 0.4f, Seed = 42 }, Age = (int)(preset.DurationTicks * phase) };
            var bounded = Direct(item, settings, true); var unlimited = Direct(item, settings, false);
            int maxDiff = bounded.Zip(unlimited).Max(pair => Math.Max(Math.Abs(pair.First.R - pair.Second.R),
                Math.Max(Math.Abs(pair.First.G - pair.Second.G), Math.Abs(pair.First.B - pair.Second.B))));
            Check(maxDiff <= 2, "bounded quads retain the complete material: " + preset.Kind + " @ " + phase);
            Check(bounded.Count(c => c.R >= 250 && c.G >= 250 && c.B >= 250) == 0, "default preset does not clip to pure white");
        }
        var example = new VfxInstance { Id = 1, Preset = VfxPresets.AetherCharge, Position = new Vector2(320,200),
            Options = new VfxOptions { Seed = 17 }, Age = 40 };
        var glowing = Direct(example, settings, false); var unlit = Direct(example, settings with { Glow = 0 }, false);
        Check(!glowing.SequenceEqual(unlit), "glow adjustment changes actual output while preserving the primary material");
        Check(!Dark(unlit), "disabling glow retains the charge contour");
        Check(!Direct(example, settings, false).SequenceEqual(Direct(example, settings with { Distortion = 0 }, false)),
            "distortion adjustment changes the local field");
        Check(!Direct(example, settings, false, 2.5f).SequenceEqual(Direct(example, settings, false, 3.5f)),
            "time changes the procedural animation on the actual backend");
        Check(!Direct(example, settings with { Quality = VfxQuality.Low }, false)
            .SequenceEqual(Direct(example, settings with { Quality = VfxQuality.Cinematic }, false)),
            "quality changes actual shader detail independently of surface resolution");
        example.Preset = VfxPresets.AbyssImpact; example.Age = 3;
        Check(!Direct(example, settings, false).SequenceEqual(Direct(example, settings with { ReducedFlashes = true }, false)),
            "reduced flashes changes the early impact burst");

        Check(VfxMaterials.TryConfigureBeam(beam, new BeamMaterial(new Vector2(30,200), new Vector2(600,200)),
            projection, 1f, 1f), "typed beam binding accepts the existing shader contract");
        Check(VfxMaterials.TryConfigureShockwave(wave, new ShockwaveMaterial(new Vector2(320,200), 180, 0.5f),
            projection, new Vector2(Width,Height), 1f, 1f), "typed wave binding accepts the existing shader contract");
        Check(!VfxMaterials.TryConfigureBeam(shader, new BeamMaterial(Vector2.Zero, Vector2.One), projection, 1, 1),
            "incompatible material contracts fail without partial drawing");
        Check(!VfxMaterials.TryConfigureBeam(beam, new BeamMaterial(new Vector2(float.NaN,0), Vector2.One), projection, 1, 1),
            "nonfinite beam parameters are rejected");
        using (var replacement = beam.Clone())
            Check(VfxMaterials.TryConfigureBeam(replacement, new BeamMaterial(Vector2.Zero, Vector2.One), projection, 1, 1),
                "replacement effects receive fresh parameter bindings");
        checks += Batch2Checks.Run(gd,batch,pixel,shader,content,original,args[2],args.Contains("--capture"));
        checks += Batch3GpuChecks.Run(gd,batch,pixel,shader,args[2],args.Contains("--capture"));
        checks += AdvancedSurfaceChecks.Run(gd,batch,pixel,shader,args[2],args.Contains("--capture"),original);
        if (args.Contains("--capture"))
        {
            string frames = Path.Combine(args[2], "frames"); Directory.CreateDirectory(frames);
            pool.Clear();
            var impact = VfxPresets.AbyssImpact with { Radius = 90, DurationTicks = 60 };
            pool.Emit(VfxPresets.AetherCharge with { Radius = 84 }, new Vector2(320,200), new VfxOptions { Seed = 42 }, 24, sustained: true);
            pool.Emit(VfxPresets.SpatialRift with { Radius = 110 }, new Vector2(530,200), new VfxOptions { Seed = 24 }, 24, sustained: true);
            for (int i = 0; i < 90; i++)
            {
                if (i % 30 == 0) pool.Emit(impact, new Vector2(110,200), new VfxOptions { Seed = 12 }, 24);
                var animationFrame = frame with { Time = i / 30f };
                ResetState(); gd.Clear(new Color(7,11,20));
                renderer.Prepare(gd, batch, pixel, shader, animationFrame, pool, settings with { Quality = VfxQuality.Cinematic });
                renderer.Draw(gd, batch, animationFrame, Vector2.Zero);
                Save(Read(), "frames/" + i.ToString("D3"));
                pool.Update(24); pool.Update(24);
            }
        }
        renderer.Dispose(); renderer.Dispose();
        Check(renderer.SurfaceSize == Point.Zero, "world unload disposal is repeatable and releases the surface");
        Console.WriteLine($"{checks} VFX GPU checks passed.");
    }
    private sealed class DeviceService(GraphicsDevice device) : IGraphicsDeviceService
    {
        public GraphicsDevice GraphicsDevice => device;
        public event EventHandler<EventArgs> DeviceCreated { add {} remove {} }
        public event EventHandler<EventArgs> DeviceDisposing { add {} remove {} }
        public event EventHandler<EventArgs> DeviceReset { add {} remove {} }
        public event EventHandler<EventArgs> DeviceResetting { add {} remove {} }
    }
}
