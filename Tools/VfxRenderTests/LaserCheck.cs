using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

/// <summary>
/// 离线渲染激光，直接出 PNG，供"人/agent 自己看像素"用，不依赖游戏。
/// 用法：dotnet run --project Tools/VfxRenderTests -- &lt;mod源目录&gt; &lt;tML安装目录&gt; &lt;输出目录&gt; --laser
/// </summary>
internal static class LaserCheck
{
    private const int W = 960;
    private const int H = 540;

    private readonly struct Vertex2D : IVertexType
    {
        public readonly Vector2 Position;
        public readonly Color Color;
        public readonly Vector3 TexCoord;

        public Vertex2D(Vector2 position, Color color, Vector3 texCoord)
        {
            Position = position;
            Color = color;
            TexCoord = texCoord;
        }

        public static readonly VertexDeclaration Declaration = new(
            new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.Position, 0),
            new VertexElement(8, VertexElementFormat.Color, VertexElementUsage.Color, 0),
            new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 0));

        public VertexDeclaration VertexDeclaration => Declaration;
    }

    public static void Run(GraphicsDevice gd, ContentManager content, ContentManager original, string outputDir)
    {
        Texture2D noise;
        try { noise = original.Load<Texture2D>("Images/Misc/Perlin"); }
        catch { noise = original.Load<Texture2D>("Images/MagicPixel"); }

        using var target = new RenderTarget2D(gd, W, H, false, SurfaceFormat.Color, DepthFormat.None, 0,
            RenderTargetUsage.PreserveContents);

        Effect beam = content.Load<Effect>("LaserBeam");
        Effect scorch = content.Load<Effect>("LaserScorch");

        // 1) 单条光柱（三层真实配色，和游戏里 TryDrawShaderBeam 的参数一致）
        Save(gd, target, outputDir, "LaserBeam-layers", () =>
        {
            DrawSegment(gd, beam, noise, new Vector2(40, 160), 0f, 560f, 38f, new Color(110, 45, 200) * 0.50f);
            DrawSegment(gd, beam, noise, new Vector2(40, 160), 0f, 560f, 21f, new Color(205, 80, 255) * 0.60f);
            DrawSegment(gd, beam, noise, new Vector2(40, 160), 0f, 560f, 5f, new Color(255, 150, 255) * 0.20f);
        });


        // 2) 焦痕带（44 宽）
        Save(gd, target, outputDir, "LaserScorch-band",
            () => DrawSegment(gd, scorch, noise, new Vector2(40, 160), 0f, 560f, 22f, Color.White));

        // 3) 扫射全流程：光柱撞墙 + 沿末端丢的岩浆团（当前游戏里的做法）
        SimulateSweep(gd, target, outputDir, beam, noise, blobs: true);

        // 4) 对照：如果改成"44 宽焦痕带"扫过，缝会不会更大
        SimulateSweep(gd, target, outputDir, scorch, noise, blobs: false);

        Console.WriteLine("LaserCheck done -> " + outputDir);
    }

    /// <summary>模拟 1-1：θ = start + 120°·t³（t=0..1，110 tick），末端撞在右侧墙上。</summary>
    private static void SimulateSweep(GraphicsDevice gd, RenderTarget2D target, string dir, Effect effect,
        Texture2D noise, bool blobs)
    {
        const int Ticks = 110;
        const float StartDeg = -55f;
        const float TotalDeg = 110f;
        Vector2 origin = new Vector2(150f, 300f);
        float wallX = 780f;
        float reach = wallX - origin.X;
        const float MaxLen = 520f;

        using var blob = blobs ? MakeBlob(gd) : null;
        Texture2D pixel = null;

        gd.SetRenderTarget(target);
        gd.Clear(Color.Black);
        gd.Viewport = new Viewport(0, 0, W, H);
        gd.ScissorRectangle = new Rectangle(0, 0, W, H);
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        // 墙：一条竖条，用来看光柱"撞到物块"的样子
        using (var batch = new SpriteBatch(gd))
        {
            if (pixel is null)
            {
                var data = new Color[1];
                data[0] = Color.White;
                pixel = new Texture2D(gd, 1, 1);
                pixel.SetData(data);
            }

            batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque);
            batch.Draw(pixel, new Rectangle((int)wallX, 0, W - (int)wallX, H), new Color(70, 52, 96));
            batch.End();
        }

        // 扫射轨迹
        if (blobs)
        {
            using var batch = new SpriteBatch(gd);
            batch.Begin(SpriteSortMode.Deferred, BlendState.Additive);
            for (int tick = 0; tick <= Ticks; tick++)
            {
                float t = tick / (float)Ticks;
                float deg = StartDeg + TotalDeg * t * t * t;
                float rad0 = MathHelper.ToRadians(deg);
                Vector2 unit = new((float)Math.Cos(rad0), (float)Math.Sin(rad0));
                float length = ClampToArena(unit, origin, wallX, MaxLen);
                Vector2 tip = origin + unit * length;
                Vector2 pos = tip + unit * 40f;
                float scale = 200f / blob.Width;
                batch.Draw(blob, pos, null, new Color(150, 70, 240) * 0.55f, 0f,
                    new Vector2(blob.Width, blob.Height) * 0.5f, scale, SpriteEffects.None, 0f);
            }
            batch.End();
        }
        else
        {
            for (int tick = 0; tick <= Ticks; tick += 2)
            {
                float t = tick / (float)Ticks;
                float deg = StartDeg + TotalDeg * t * t * t;
                float angle = MathHelper.ToRadians(deg);
                Vector2 unit = new((float)Math.Cos(angle), (float)Math.Sin(angle));
                float length = ClampToArena(unit, origin, wallX, MaxLen);
                DrawSegment(gd, effect, noise, origin, angle, length, 22f, Color.White);
            }
        }

        // 最后一帧的光柱本体（三层），撞墙收尾
        float finalDeg = StartDeg + TotalDeg;
        float finalAngle = MathHelper.ToRadians(finalDeg);
        Vector2 finalUnit = new((float)Math.Cos(finalAngle), (float)Math.Sin(finalAngle));
        float finalLen = ClampToArena(finalUnit, origin, wallX, MaxLen);
        gd.BlendState = BlendState.Additive;
        DrawSegment(gd, effect, noise, origin, finalAngle, finalLen, 38f, new Color(110, 45, 200) * 0.50f);
        DrawSegment(gd, effect, noise, origin, finalAngle, finalLen, 21f, new Color(205, 80, 255) * 0.60f);
        DrawSegment(gd, effect, noise, origin, finalAngle, finalLen, 5f, new Color(255, 150, 255) * 0.20f);

        string name = blobs ? "Sweep-with-blobs" : "Sweep-with-bands";
        Finish(gd, target, dir, name);

        // 空隙测量：沿几条弧线扫亮度，看有没有黑洞
        var data2 = new Color[W * H];
        target.GetData(data2);
        foreach (float radius in new[] { 150f, 250f, 350f, 450f })
        {
            int gaps = 0, worst = 0, run = 0;
            for (int deg = -55; deg <= 55; deg++)
            {
                float rad = MathHelper.ToRadians(deg);
                float x = origin.X + MathF.Cos(rad) * radius;
                float y = origin.Y + MathF.Sin(rad) * radius;
                if (x < 0 || y < 0 || x >= W || y >= H || x >= wallX - 2) { run = 0; continue; }
                Color c = data2[(int)y * W + (int)x];
                int lum = (c.R + c.G + c.B) / 3;
                if (lum < 8) { run++; gaps++; worst = Math.Max(worst, run); }
                else run = 0;
            }
            Console.WriteLine($"   {name} r={radius:0}: darkDeg={gaps} worstRun={worst}");
        }

        pixel?.Dispose();
    }


    /// <summary>光束长度：先按竞技场最大半径截断，再按"是不是撞到右侧墙"截断。</summary>
    private static float ClampToArena(Vector2 unit, Vector2 origin, float wallX, float maxLen)
    {
        float length = maxLen;
        if (unit.X > 0.0001f)
        {
            float toWall = (wallX - origin.X) / unit.X;
            if (toWall > 0f)
                length = MathF.Min(length, toWall);
        }
        return length;
    }

    private static Texture2D MakeBlob(GraphicsDevice gd)
    {
        const int size = 256;
        var tex = new Texture2D(gd, size, size);
        var data = new Color[size * size];
        float c = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = MathF.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
            float a = MathF.Max(0f, 1f - d);
            a = MathF.Pow(a, 1.8f);
            byte v = (byte)(a * 255f);
            data[y * size + x] = new Color(v, v, v, v);
        }
        tex.SetData(data);
        return tex;
    }

    private static void Save(GraphicsDevice gd, RenderTarget2D target, string dir, string name, Action draw)
    {
        gd.SetRenderTarget(target);
        gd.Clear(Color.Black);
        gd.Viewport = new Viewport(0, 0, W, H);
        gd.ScissorRectangle = new Rectangle(0, 0, W, H);
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;
        gd.BlendState = BlendState.Additive;
        draw();
        Finish(gd, target, dir, name);
    }

    private static void Finish(GraphicsDevice gd, RenderTarget2D target, string dir, string name)
    {
        gd.SetRenderTarget(null);
        var data = new Color[W * H];
        target.GetData(data);
        using var image = new Texture2D(gd, W, H);
        image.SetData(data);
        using var file = File.Create(Path.Combine(dir, name + ".png"));
        image.SaveAsPng(file, W, H);
        Console.WriteLine("saved " + name);
    }

    /// <summary>画一段带子：起点、角度、长度、半宽（像素），纹理坐标和游戏里的 vertex 格式一致。</summary>
    private static void DrawSegment(GraphicsDevice gd, Effect effect, Texture2D noise, Vector2 origin, float angle,
        float length, float half, Color color)
    {
        Vector2 unit = new((float)Math.Cos(angle), (float)Math.Sin(angle));
        Vector2 side = new Vector2(-unit.Y, unit.X);
        Vector2 start = origin;
        Vector2 end = origin + unit * length;

        var verts = new[]
        {
            new Vertex2D(start - side * half, color, new Vector3(0f, 0.5f - half * 0.5f, half)),
            new Vertex2D(start + side * half, color, new Vector3(0f, 0.5f + half * 0.5f, half)),
            new Vertex2D(end - side * half, color, new Vector3(1f, 0.5f - half * 0.5f, half)),
            new Vertex2D(end + side * half, color, new Vector3(1f, 0.5f + half * 0.5f, half)),
        };
        short[] indices = { 0, 1, 2, 2, 1, 3 };

        Matrix wvp = Matrix.CreateOrthographicOffCenter(0, W, H, 0, 0, 1);
        if (!VfxMaterials.TryConfigurePrimitive(effect, wvp, 1.5f))
        {
            Console.WriteLine("[LaserCheck] configure FAILED for " + effect.Name);
            return;
        }

        gd.Textures[1] = noise;
        gd.SamplerStates[0] = SamplerState.LinearClamp;
        gd.SamplerStates[1] = SamplerState.LinearWrap;
        effect.CurrentTechnique.Passes[0].Apply();
        gd.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, verts, 0, verts.Length, indices, 0, 2);
        gd.Textures[1] = null;
    }
}
