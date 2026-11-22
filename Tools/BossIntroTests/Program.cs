using System.Runtime.InteropServices;
using System.Text.Json;
using Luxcinder.Functions.Features.BossIntroductions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

internal static class Program
{
    private static int Width = 960, Height = 540;
    private static float UiScale = 1;
    private static int _checks;
    [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern bool SetDllDirectory(string path);
    [DllImport("SDL2")] private static extern int SDL_Init(uint flags);
    [DllImport("SDL2")] private static extern IntPtr SDL_CreateWindow(string title, int x, int y, int width, int height, uint flags);
    [DllImport("SDL2")] private static extern void SDL_DestroyWindow(IntPtr window);
    [DllImport("SDL2")] private static extern void SDL_Quit();
    [DllImport("FNA3D")] private static extern uint FNA3D_PrepareWindowAttributes();

    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); _checks++; Console.WriteLine("PASS " + message); }

    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length < 3) throw new ArgumentException("Pass the mod source, tModLoader install and capture directory.");
        int sizeArg=Array.IndexOf(args,"--size");
        if(sizeArg>=0)
        {
            string[] parts=args[sizeArg+1].Split('x');
            if(parts.Length!=2 || !int.TryParse(parts[0],out Width) || !int.TryParse(parts[1],out Height)
                || Width<640 || Height<360 || Width>7680 || Height>4320) throw new ArgumentException("Invalid render size.");
        }
        int uiArg=Array.IndexOf(args,"--ui-scale");
        if(uiArg>=0)UiScale=float.Parse(args[uiArg+1],System.Globalization.CultureInfo.InvariantCulture);
        Console.WriteLine($"Native render: {Width}x{Height}, UI scale {UiScale:0.00}");
        LogicChecks();
        SetDllDirectory(Path.Combine(args[1], "Libraries/Native/Windows"));
        if (SDL_Init(0x20) != 0) throw new Exception("SDL initialization failed.");
        IntPtr window = SDL_CreateWindow("Boss entrance GPU checks", 0, 0, Width, Height, 8 | FNA3D_PrepareWindowAttributes());
        if (window == IntPtr.Zero) throw new Exception("Hidden GPU test window could not be created.");
        try { RenderChecks(args, window); }
        finally { SDL_DestroyWindow(window); SDL_Quit(); }
        Console.WriteLine($"{_checks} boss entrance checks passed.");
    }

    private static void LogicChecks()
    {
        var clock = new BossIntroClock();
        Check(clock.Apply(1, 90), "first network snapshot starts an encounter at its current age");
        clock.Advance(348); clock.Apply(1, 15);
        Check(clock.ElapsedTicks == 91, "repeated or delayed NPC sync cannot restart or rewind the entrance");
        clock.Apply(1, 240);
        Check(clock.ElapsedTicks == 240, "late synchronization advances to the server presentation phase");
        Check(clock.Apply(2, 0) && clock.ElapsedTicks == 0, "a reused NPC slot with a new encounter can play again");
        BossIntroClock copy = clock; copy.Advance(348);
        Check(clock.ElapsedTicks == 0, "cloned NPC defaults cannot share a mutable clock");
        Check(!clock.Apply(0, 10) && !clock.Apply(2, -1) && !clock.Apply(2, 100000), "invalid presentation snapshots are rejected");
        clock.Apply(2, 348); clock.Advance(348);
        Check(clock.ElapsedTicks == 348, "finished encounters remain finished for joining clients");
        Check(BossIntroTimeline.TextState(1.30f, false).Formation == 0, "the name does not precede the spreading mist");
        Check(BossIntroTimeline.TextState(1.66f, false).Formation is > .55f and < .70f,
            "glyph formation progresses through the dense mist");
        Check(BossIntroTimeline.TextState(2.14f, false).Formation == 1
            && BossIntroTimeline.TextState(2.14f, false).Mist > 0, "the complete name appears before the foreground mist dissipates");
        Check(BossIntroTimeline.TextState(3.25f, false).Formation == 1
            && BossIntroTimeline.ClearProgress(3.25f) > 1.06f, "name remains visible after all coverage has dissolved");
        Check(BossIntroTimeline.TextState(3.74f, false).Erase is > .49f and < .51f
            && BossIntroTimeline.TextState(4.10f, false).Erase == 1, "the late spatial wipe completes before final cleanup");
        Check(BossIntroTimeline.TextState(4.2f, false).Formation == 0, "the final title exits cleanly");
        const float impactTime = BossIntroTimeline.FormationEnd;
        var impact = BossIntroTimeline.TextState(impactTime, false);
        var reducedImpact = BossIntroTimeline.TextState(impactTime, true);
        Check(impact.Formation == 1 && impact.Highlight > BossIntroTimeline.TextState(impactTime - .02f, false).Highlight
            && impact.Highlight > BossIntroTimeline.TextState(impactTime + .04f, false).Highlight,
            "the title finishes forming on the peak of the local highlight");
        Check(reducedImpact.Formation == impact.Formation && reducedImpact.Highlight < impact.Highlight * .35f
            && BossIntroTimeline.Presence(2.04f, true).Y == BossIntroTimeline.Presence(2.04f, false).Y
            && BossIntroTimeline.TextState(3.74f, true).Erase == BossIntroTimeline.TextState(3.74f, false).Erase,
            "reduced flashes soften the highlight while retaining formation, release and erase timing");
        var compressed = BossIntroTimeline.Presence(1.84f, false);
        var released = BossIntroTimeline.Presence(2.16f, false);
        Check(compressed.X > .99f && BossIntroTimeline.Presence(impactTime, false).Y == 0
            && released.X < .001f && released.Y > .99f,
            "the name beat compresses the canopy then releases it");
        Check(BossIntroTimeline.Presence(1.84f, false).W-BossIntroTimeline.Presence(1.74f, false).W
            < (BossIntroTimeline.Presence(2.10f, false).W-BossIntroTimeline.Presence(2.00f, false).W) * .25f,
            "only the material slows before confirmation and accelerates on release");
        float previousFlow = 0;
        for (int tick=0; tick<=420; tick++)
        {
            float flow=BossIntroTimeline.Presence(tick/100f,false).W;
            if (!float.IsFinite(flow)||flow<previousFlow) throw new Exception("Material time must not rewind.");
            previousFlow=flow;
        }
        Check(true,"the retimed material clock remains finite and monotone");
        foreach (bool left in new[] { false, true })
        {
            float previous = 0;
            for (int tick = 0; tick <= 1160; tick++)
            {
                float head = BossIntroTimeline.PathHead(tick / 200f, left);
                if (!float.IsFinite(head) || head < previous || head > 1) throw new Exception("Path progress must be monotone.");
                previous = head;
                var heads = BossIntroTimeline.Heads(tick / 200f, left);
                if (heads.X < heads.Y || heads.Y < heads.Z) throw new Exception("Branches must trail the primary.");
            }
            Check(true, "monotone front and delayed branches share the same path clock: " + (left ? "left" : "right"));
        }

        foreach (Vector2 size in new[] { new Vector2(1280, 720), new Vector2(1920, 1080), new Vector2(2560, 1080) })
        {
            var geometry = new BossIntroGeometry(); geometry.Configure(size, .39f, .06f);
            int revision = geometry.Revision, count = geometry.Count;
            for (int repeat = 0; repeat < 3; repeat++)
            {
                geometry.Configure(size, .39f, .06f);
                if (geometry.Count % 3 != 0 || geometry.Count >= geometry.Vertices.Length) throw new Exception("Invalid primitive count");
                for (int i = 0; i < geometry.Count; i++)
                {
                    BossIntroVertex v = geometry.Vertices[i];
                    if (!float.IsFinite(v.Position.X) || !float.IsFinite(v.Position.Y) || !float.IsFinite(v.Flex.X)
                        || v.Meta.Y < 0 || v.Meta.Y > 1)
                        throw new Exception("Invalid geometry");
                    if (i % 3 == 2)
                    {
                        float min = Math.Min(v.Position.X, Math.Min(geometry.Vertices[i - 1].Position.X, geometry.Vertices[i - 2].Position.X));
                        float max = Math.Max(v.Position.X, Math.Max(geometry.Vertices[i - 1].Position.X, geometry.Vertices[i - 2].Position.X));
                        if (min < .5f && max > .7f) throw new Exception("Disconnected strokes must not share a triangle");
                    }
                }
            }
            Check(geometry.Revision == revision && geometry.Count == count,
                $"immutable GPU domains stay finite, independent and cached at {size.X}x{size.Y}");
        }
    }

    private static void RenderChecks(string[] args, IntPtr window)
    {
        Directory.CreateDirectory(args[2]);
        using var gd = new GraphicsDevice(GraphicsAdapter.DefaultAdapter, GraphicsProfile.Reach,
            new PresentationParameters { DeviceWindowHandle = window, BackBufferWidth = Width, BackBufferHeight = Height,
                DepthStencilFormat = DepthFormat.None, PresentationInterval = PresentInterval.Immediate });
        var services = new GameServiceContainer(); services.AddService(typeof(IGraphicsDeviceService), new DeviceService(gd));
        using var content = new ContentManager(services, Path.Combine(args[0], "Assets/Shaders"));
        Effect effect = content.Load<Effect>("BossIntroVeil");
        Check(effect.Techniques["VeilMap"] != null && effect.Techniques["Composite"] != null, "packaged FNA effect loads both rendering techniques");
        using var batch = new SpriteBatch(gd);
        using var pixel = new Texture2D(gd, 1, 1); pixel.SetData(new[] { Color.White });
        using var sentinel = new Texture2D(gd, 1, 1); sentinel.SetData(new[] { Color.Red });
        using var noiseInput = File.OpenRead(Path.Combine(args[0], "Assets/Textures/Procedural/PortalVolumeNoise.png"));
        using var flowNoise = Texture2D.FromStream(gd, noiseInput);
        Check(flowNoise.Width == 256 && flowNoise.Height == 256, "the shared volume-noise lattice has the expected resolution");
        using var nameMask = new RenderTarget2D(gd, Width, Height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        using var scene = new RenderTarget2D(gd, Width, Height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        using var renderer = new BossIntroRenderer();
        using var buffer = new VertexBuffer(gd, typeof(VertexPositionColor), 3, BufferUsage.WriteOnly);
        using var indices = new IndexBuffer(gd, IndexElementSize.SixteenBits, 3, BufferUsage.WriteOnly);
        int titleArg = Array.IndexOf(args, "--title");
        string selectedTitle = titleArg >= 0 ? args[titleArg + 1] : "梦魇之核";
        Vector4 titleBox = NameMask(args[0], gd, batch, nameMask, selectedTitle);
        float plateWidth = Math.Clamp(titleBox.Z + .13f, .34f, .67f), titleShift = titleBox.Y - .035f;
        Color[] glyphs = new Color[Width * Height]; gd.SetRenderTarget(null); nameMask.GetData(glyphs);
        int[] ink = Enumerable.Range(0, glyphs.Length).Where(i => glyphs[i].A > 220).ToArray();
        Check(ink.Length > 200, "the title cache contains actual font glyphs");
        Color background = new(90, 105, 120);
        Texture2D backdrop = null;
        Color backdropTint = Color.White;
        bool StateRestored() => gd.GetRenderTargets().Length == 1 && gd.GetRenderTargets()[0].RenderTarget == scene
            && gd.Viewport.X == 3 && gd.Viewport.Y == 5 && gd.ScissorRectangle == new Rectangle(11, 13, 600, 300)
            && gd.Textures[0] == sentinel && gd.Textures[1] == sentinel && gd.Textures[2] == sentinel
            && gd.SamplerStates[0] == SamplerState.PointWrap && gd.SamplerStates[1] == SamplerState.PointWrap && gd.SamplerStates[2] == SamplerState.PointWrap
            && gd.BlendState == BlendState.NonPremultiplied && gd.GetVertexBuffers()[0].VertexBuffer == buffer && gd.Indices == indices;

        Color[] Render(float time, bool low = false, Vector4 safe = default, bool reduced = false, float seed = 4.2f)
        {
            gd.SetRenderTarget(scene); gd.Clear(background);
            if (backdrop != null)
            {
                batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone);
                batch.Draw(backdrop, new Rectangle(0, 0, Width, Height), backdropTint);
                batch.End();
            }
            gd.Viewport = new Viewport(3, 5, Width - 6, Height - 10); gd.ScissorRectangle = new Rectangle(11, 13, 600, 300);
            gd.Textures[0] = sentinel; gd.Textures[1] = sentinel; gd.Textures[2] = sentinel;
            gd.SamplerStates[0] = SamplerState.PointWrap; gd.SamplerStates[1] = SamplerState.PointWrap; gd.SamplerStates[2] = SamplerState.PointWrap;
            gd.BlendState = BlendState.NonPremultiplied; gd.SetVertexBuffer(buffer); gd.Indices = indices;
            renderer.Prepare(gd, effect, new BossIntroFrame(new Vector2(Width, Height), titleBox, plateWidth, titleShift, time, seed, reduced, low, safe), flowNoise);
            Check(StateRestored(), "coverage preparation preserves render targets, viewport and primitive state @ " + time);
            gd.Viewport = new Viewport(0, 0, Width, Height);
            renderer.Draw(gd, batch, nameMask);
            Check(gd.Viewport.Width == Width && gd.Textures[0] == sentinel && gd.Textures[1] == sentinel && gd.Textures[2] == sentinel
                && gd.SamplerStates[2] == SamplerState.PointWrap
                && gd.GetVertexBuffers()[0].VertexBuffer == buffer && gd.Indices == indices
                && gd.ScissorRectangle == new Rectangle(11, 13, 600, 300), "composition preserves other UI rendering state @ " + time);
            batch.Begin(); batch.End();
            gd.SetRenderTarget(null); var data = new Color[Width * Height]; scene.GetData(data); return data;
        }
        void Save(Color[] data, string name)
        {
            using var image = new Texture2D(gd, Width, Height); image.SetData(data);
            string path = Path.Combine(args[2], name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var file = File.Create(path); image.SaveAsPng(file, Width, Height);
        }
        int Dark(Color[] data, float x1, float y1, float x2, float y2)
        {
            int count = 0;
            for (int y = (int)(Height * y1); y < Height * y2; y++)
                for (int x = (int)(Width * x1); x < Width * x2; x++)
                    if (data[y * Width + x].R < 25 && data[y * Width + x].G < 25) count++;
            return count;
        }
        int Obscured(Color[] data, float x1, float y1, float x2, float y2)
        {
            int count = 0;
            for (int y = (int)(Height * y1); y < Height * y2; y++)
                for (int x = (int)(Width * x1); x < Width * x2; x++)
                    if (background.R - data[y * Width + x].R > 12
                        && background.G - data[y * Width + x].G > 12) count++;
            return count;
        }
        double TextLight(Color[] data) => ink.Average(i => (double)data[i].R + data[i].G + data[i].B);
        Color[] early = Render(1.1f), covered = Render(1.30f), forming = Render(1.66f), cloud = Render(1.82f), final = Render(2.14f);
        Color[] strike = Render(2.00f), clearing = Render(2.40f), last = Render(3.25f), erasing = Render(3.74f), erased = Render(4.08f);
        Color[] ended = Render(4.2f), lowQuality = Render(2.14f, true);
        Save(early, "01-path-coverage"); Save(covered, "02-title-covered"); Save(forming, "03-mist-formation");
        Save(cloud, "04-chaotic-emergence"); Save(final, "05-final-name"); Save(clearing, "06-ordered-clear"); Save(last, "07-name-remains");
        Save(erasing, "08-erasing"); Save(erased, "09-erased-tail");
        Color[] returning = Render(.65f);
        int rightWake = Obscured(returning, .80f, .90f, .99f, .99f);
        Check(rightWake > 600 && Obscured(early, .80f, .90f, .99f, .99f) < rightWake * .50f
            && Obscured(cloud, .80f, .90f, .99f, .99f) < 50,
            "the lower-right wake recedes as the left blade and title take over");
        Check(TextLight(final) > 500 && TextLight(final) > TextLight(covered) + 250,
            "settled glyphs have high contrast while natural mist remains behind them");
        int VisibleInk(Color[] frame) => ink.Count(i => frame[i].R + frame[i].G + frame[i].B > 420);
        Check(VisibleInk(forming) > ink.Length * .03 && VisibleInk(forming) < ink.Length * .92,
            "formation reveals spatially different glyph fragments rather than a uniform fade");
        Check(VisibleInk(strike) > ink.Length * .95 && Dark(strike, .30f, .33f, .70f, .70f) == 0,
            "the release accent leaves the settled title and central combat region readable");
        Check(VisibleInk(last) > VisibleInk(erasing) && VisibleInk(erasing) > VisibleInk(erased),
            "the late wipe progressively removes the glyphs");
        foreach (float seed in new[] { 0f, .137f, 9.59f })
        {
            Color[] stable = Render(3.25f, seed: seed), complete = Render(4.08f, seed: seed);
            Check(VisibleInk(stable) > ink.Length * .95 && VisibleInk(complete) == 0,
                "preview and encounter noise seeds preserve the complete hold and wipe endpoints: " + seed);
        }
        Render(2.14f);
        var surface = (RenderTarget2D)renderer.Surface;
        var canopy = new Color[surface.Width * surface.Height]; surface.GetData(canopy);
        int dense = 0, total = 0;
        for (int y = (int)((titleBox.Y + titleBox.W * .2f) * surface.Height); y < (titleBox.Y + titleBox.W * .8f) * surface.Height; y++)
            for (int x = (int)((titleBox.X + titleBox.Z * .1f) * surface.Width); x < (titleBox.X + titleBox.Z * .9f) * surface.Width; x++)
            { total++; if (canopy[y * surface.Width + x].A > 50) dense++; }
        Check(dense > total * .7, "the title region retains natural fog coverage instead of a cut-out lane");
        Check(Obscured(clearing, .80f, .90f, .99f, .99f) < 5 && Obscured(clearing, .02f, titleBox.Y-.03f, .30f, titleBox.Y+.03f) > 300,
            "path clearing removes the starting region before the upper-left end");
        var titleArea = new Rectangle((int)(titleBox.X * Width) - 20, (int)(titleBox.Y * Height) - 20,
            (int)(titleBox.Z * Width) + 40, (int)(titleBox.W * Height) + 40);
        Check(Enumerable.Range(0, last.Length).All(i => titleArea.Contains(i % Width, i / Width) || last[i] == background)
            && TextLight(last) > 400, "final name survives after the persistent veil disappears");
        Check(ended.All(c => c == background), "the final frame restores an unmodified scene without residual masks");
        Check(Render(0).All(c => c == background), "the first frame starts with no mask or title flash");
        Check(Obscured(Render(.19f), .75f, .72f, 1, 1) > 100,
            "the first pointed intrusion reaches the visible corner promptly");
        Check(Dark(final, .30f, .33f, .70f, .70f) == 0, "the central combat region stays open");
        Check(TextLight(lowQuality) > 400, "low quality retains readable full-resolution title text");
        Color[] leftBlade = Render(1.02f);
        Color[] safe = Render(1.02f, safe: new Vector4(.025f, .60f, .125f, .19f));
        Check(Dark(leftBlade, .04f, .64f, .12f, .75f) > 100
            && Dark(safe, .04f, .64f, .12f, .75f) == 0, "local actor protection restores visibility inside the left blade");
        Color[] reduced = Render(2.14f, false, reduced: true);
        Check(TextLight(reduced) > 400,
            "reduced flashes retain a readable completed title");
        int allocations = renderer.Allocations, uploads = renderer.MeshUploads; Render(1.96f);
        Check(renderer.Allocations == allocations && renderer.MeshUploads == uploads,
            "steady frames reuse both the coverage target and immutable GPU vertex buffer");
        foreach (float time in new[] { .19f, .33f, .46f, .61f, .85f, 1.02f, 1.19f, 1.30f })
            Save(Render(time), "front-" + time.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        if (args.Skip(3).Contains("--sequence"))
            for (int tick = 0; tick <= 252; tick += 3) Save(Render(tick / 60f), "sequence/" + tick.ToString("000"));
        using (var discard = new RenderTarget2D(gd, Width, Height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.DiscardContents))
        {
            gd.SetRenderTarget(discard); gd.Clear(background);
            renderer.Prepare(gd, effect, new BossIntroFrame(new Vector2(Width, Height), titleBox, .4f, .035f, 3.24f, 1), flowNoise);
            Check(renderer.Surface == null && gd.GetRenderTargets()[0].RenderTarget == discard, "foreign discard targets are never rebound or erased");
            gd.SetRenderTarget(null); var data = new Color[Width * Height]; discard.GetData(data);
            Check(data.All(c => c == background), "skipped preparation preserves a foreign target's pixels");
        }
        int backdropArg = Array.IndexOf(args, "--backdrop");
        if (backdropArg >= 0)
        {
            using var input = File.OpenRead(args[backdropArg + 1]);
            using Texture2D texture = Texture2D.FromStream(gd, input);
            backdrop = texture;
            foreach (bool dark in new[] { false, true })
            {
                backdropTint = dark ? new Color(65, 76, 94) : Color.White;
                string folder = dark ? "dark-scene" : "bright-scene";
                foreach (float time in new[] { .19f, .33f, .46f, 1.02f, 1.12f, 1.30f, 1.50f, 1.66f, 1.82f,
                    BossIntroTimeline.FormationEnd, 1.99f, 2.04f, 2.14f, 2.40f, 3.25f, 3.74f, 4.08f })
                    Save(Render(time), folder + "/" + time.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                if (!dark && args.Skip(3).Contains("--sequence"))
                    for (int tick = 0; tick <= 252; tick += 3)
                        Save(Render(tick / 60f), "scene-sequence/" + tick.ToString("000"));
            }
        }
    }

    private static Vector4 NameMask(string root, GraphicsDevice gd, SpriteBatch batch, RenderTarget2D target, string title)
    {
        using var metadata = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Assets/Textures/Font/DialogueOrangeAtlas.json")));
        var glyphs = metadata.RootElement.GetProperty("Glyphs").EnumerateArray()
            .Select(item => item.EnumerateArray().Select(v => v.GetSingle()).ToArray()).ToDictionary(g => (char)g[0]);
        foreach (string name in new[] { "梦魇之核", "幽海神像", "石蝎神像", "太阳战车", "血肉献祭之牙", "女神微光", "霜噬巨虫", "光蚀之眼" })
            Check(name.All(glyphs.ContainsKey), "font atlas covers " + name);
        using var stream = File.OpenRead(Path.Combine(root, "Assets/Textures/Font/DialogueOrangeAtlas.png"));
        using var atlas = Texture2D.FromStream(gd, stream);
        Check(title.All(glyphs.ContainsKey), "font atlas covers the selected preview title");
        var rects = new Dictionary<char,Rectangle>();
        float nativeLeft=float.MaxValue,nativeTop=float.MaxValue,nativeRight=float.MinValue,nativeBottom=float.MinValue,pen=0;
        foreach(char c in title)
        {
            float[] g=glyphs[c];
            if(!rects.TryGetValue(c,out Rectangle crop))
            {
                int gw=(int)g[3],gh=(int)g[4];
                var glyphPixels=new Color[gw*gh];
                atlas.GetData(0,new Rectangle((int)g[1],(int)g[2],gw,gh),glyphPixels,0,glyphPixels.Length);
                int l=gw,t=gh,r=0,b=0;
                for(int y=0;y<gh;y++)for(int x=0;x<gw;x++)if(glyphPixels[y*gw+x].A>0)
                {l=Math.Min(l,x);t=Math.Min(t,y);r=Math.Max(r,x+1);b=Math.Max(b,y+1);}
                crop=r>l?new Rectangle(l,t,r-l,b-t):Rectangle.Empty;rects[c]=crop;
            }
            if(crop.Width>0)
            {
                nativeLeft=Math.Min(nativeLeft,pen+g[5]+crop.Left);nativeRight=Math.Max(nativeRight,pen+g[5]+crop.Right);
                nativeTop=Math.Min(nativeTop,g[6]+crop.Top);nativeBottom=Math.Max(nativeBottom,g[6]+crop.Bottom);
            }
            pen+=g[7];
        }
        float desired=Math.Min(Math.Clamp(Height*.074f,36,84)*Math.Clamp(UiScale,.85f,1.25f),Height*.10f);
        float scale=Math.Min(desired/(nativeBottom-nativeTop),Width*.48f/(nativeRight-nativeLeft));
        float originX=Width*.042f,originY=Math.Clamp(80*UiScale,Height*.065f,Height*.36f),advance=0;
        gd.SetRenderTarget(target); gd.Clear(Color.Transparent); batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        foreach (char c in title)
        {
            float[] g = glyphs[c];
            batch.Draw(atlas, new Vector2(originX+(advance+g[5]-nativeLeft)*scale,originY+(g[6]-nativeTop)*scale), new Rectangle((int)g[1], (int)g[2], (int)g[3], (int)g[4]),
                Color.White, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
            advance += g[7];
        }
        batch.End(); gd.SetRenderTarget(null);
        var pixels = new Color[Width * Height]; target.GetData(pixels);
        int left = Width, top = Height, right = 0, bottom = 0;
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (pixels[y * Width + x].A > 2)
                { left = Math.Min(left, x); top = Math.Min(top, y); right = Math.Max(right, x + 1); bottom = Math.Max(bottom, y + 1); }
        return new Vector4((float)left / Width, (float)top / Height, (float)(right - left) / Width, (float)(bottom - top) / Height);
    }

    private sealed class DeviceService(GraphicsDevice device) : IGraphicsDeviceService
    {
        public GraphicsDevice GraphicsDevice { get; } = device;
        public event EventHandler<EventArgs> DeviceCreated { add { } remove { } }
        public event EventHandler<EventArgs> DeviceDisposing { add { } remove { } }
        public event EventHandler<EventArgs> DeviceReset { add { } remove { } }
        public event EventHandler<EventArgs> DeviceResetting { add { } remove { } }
    }
}
