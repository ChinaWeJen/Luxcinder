using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

/// <summary>
/// Optional GPU check for the AE baked slash trails (run with <c>--trails</c>).
/// Loads the generated Bed/Strokes/Flow/Glow maps from the mod source, draws a crescent ribbon
/// with AlphaBlend + premultiplied alpha exactly like AeSlashTrailRenderer, and checks the
/// result is non-empty and keeps the intended color character (no white clipping).
/// </summary>
internal static class SlashTrailAeCheck
{
    private const int W = 640, H = 400;

    private struct TrailVertex(Vector2 position, Color color, Vector2 uv, float halfWidth) : IVertexType
    {
        public readonly Vector2 Position = position;
        public readonly Color Color = color;
        public readonly Vector3 TextureCoordinates = new(uv, halfWidth);

        public static readonly VertexDeclaration Declaration = new(
        [
            new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.Position, 0),
            new VertexElement(8, VertexElementFormat.Color, VertexElementUsage.Color, 0),
            new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 0)
        ]);

        public VertexDeclaration VertexDeclaration => Declaration;
    }

    public static void Run(GraphicsDevice gd, ContentManager content, string sourceRoot, string outputDir)
    {
        string trailDir = Path.Combine(sourceRoot, "Assets", "Textures", "Trails");
        using Texture2D noise = LoadFractalNoise(gd, sourceRoot);

        using var scene = new RenderTarget2D(gd, W, H, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        Matrix projection = Matrix.CreateOrthographicOffCenter(0, W, H, 0, 0, 1);

        int total = 0;
        foreach (bool nightmare in new[] { true, false })
        {
            string effectName = nightmare ? "NightmareContractSlashTrail" : "BloodthirstySlashTrail";
            string mapPrefix = nightmare ? "NightmareContractTrail" : "BloodthirstyTrail";
            using Effect effect = content.Load<Effect>(effectName);
            using Texture2D bed = LoadPng(gd, Path.Combine(trailDir, mapPrefix + "Bed.png"));
            using Texture2D strokes = LoadPng(gd, Path.Combine(trailDir, mapPrefix + "Strokes.png"));
            using Texture2D mask = LoadPng(gd, Path.Combine(trailDir, mapPrefix + "Mask.png"));
            using Texture2D flow = LoadPng(gd, Path.Combine(trailDir, mapPrefix + "Flow.png"));
            using Texture2D glow = LoadPng(gd, Path.Combine(trailDir, mapPrefix + "Glow.png"));

            effect.CurrentTechnique = effect.Techniques["Technique1"];
            effect.Parameters["uWorldViewProjection"].SetValue(projection);
            effect.Parameters["uTime"].SetValue(0.37f);
            effect.Parameters["uHaloPass"].SetValue(0f);
            effect.Parameters["uBed"].SetValue(bed);
            effect.Parameters["uStrokes"].SetValue(strokes);
            effect.Parameters["uMask"].SetValue(mask);
            effect.Parameters["uFlow"].SetValue(flow);
            effect.Parameters["uGlow"].SetValue(glow);

            const int pointCount = 40;
            var points = new Vector2[pointCount];
            for (int i = 0; i < pointCount; i++)
            {
                float ratio = i / (float)(pointCount - 1);
                float angle = MathHelper.Lerp(-2.42f, -0.72f, ratio);
                points[i] = new Vector2(320f + MathF.Cos(angle) * 190f, 330f + MathF.Sin(angle) * 190f);
            }
            TrailVertex[] BuildRibbon(bool halo)
            {
                var ribbon = new TrailVertex[(pointCount - 1) * 2];
                for (int i = 0; i < pointCount - 1; i++)
                {
                    float ratio = i / (float)(pointCount - 1);
                    float headEase = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((ratio - 0.94f) / 0.06f, 0f, 1f));
                    float halfWidth = MathHelper.Lerp(halo ? 16f : 11f, halo ? 46f : 34f, ratio)
                        * (1f - headEase * 0.6f);
                    Color color;
                    if (nightmare)
                        color = halo
                            ? Color.Lerp(new Color(28, 4, 66), new Color(96, 26, 168), ratio)
                            : Color.Lerp(new Color(34, 4, 78), new Color(168, 56, 242), ratio);
                    else
                        color = halo
                            ? Color.Lerp(new Color(60, 1, 6), new Color(130, 10, 12), ratio)
                            : Color.Lerp(new Color(86, 2, 8), new Color(242, 36, 28), ratio);
                    color.A = (byte)(255 * MathF.Pow(ratio, halo ? 1.35f : (nightmare ? 1.12f : 1.15f))
                        * (halo ? 0.40f : 1f) * (1f - headEase * 0.30f));
                    Vector2 current = points[i], ahead = points[i + 1];
                    Vector2 delta = ahead - current;
                    float length = delta.Length();
                    Vector2 direction = length > 0.0001f ? delta / length : Vector2.UnitX;
                    Vector2 side = new(-direction.Y, direction.X);
                    ribbon[i * 2] = new TrailVertex(current - side * halfWidth, color, new Vector2(ratio, 0.5f - halfWidth * 0.5f), halfWidth);
                    ribbon[i * 2 + 1] = new TrailVertex(current + side * halfWidth, color, new Vector2(ratio, 0.5f + halfWidth * 0.5f), halfWidth);
                }
                return ribbon;
            }
            TrailVertex[] vertices = BuildRibbon(false);
            TrailVertex[] haloVertices = BuildRibbon(true);
            int quadCount = pointCount - 2;
            var indices = new short[quadCount * 6];
            for (int i = 0; i < quadCount; i++)
            {
                short v0 = (short)(i * 2), v1 = (short)(v0 + 1), v2 = (short)(v0 + 2), v3 = (short)(v0 + 3);
                indices[i * 6] = v0; indices[i * 6 + 1] = v1; indices[i * 6 + 2] = v2;
                indices[i * 6 + 3] = v2; indices[i * 6 + 4] = v1; indices[i * 6 + 5] = v3;
            }

            gd.SetRenderTarget(scene);
            gd.Clear(new Color(8, 12, 20));
            gd.RasterizerState = RasterizerState.CullNone;
            gd.BlendState = BlendState.AlphaBlend;
            gd.DepthStencilState = DepthStencilState.None;
            gd.Textures[1] = noise;
            gd.SamplerStates[1] = SamplerState.LinearWrap;
            effect.Parameters["uHaloPass"].SetValue(1f);
            effect.CurrentTechnique.Passes[0].Apply();
            gd.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, haloVertices, 0, haloVertices.Length, indices, 0, quadCount * 2);
            effect.Parameters["uHaloPass"].SetValue(0f);
            effect.CurrentTechnique.Passes[0].Apply();
            gd.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, vertices, 0, vertices.Length, indices, 0, quadCount * 2);
            gd.SetRenderTarget(null);

            var image = new Color[W * H];
            scene.GetData(image);
            long energy = 0, red = 0, green = 0, blue = 0;
            int white = 0, visible = 0;
            for (int i = 0; i < image.Length; i++)
            {
                Color c = image[i];
                int r = Math.Max(0, c.R - 8), g = Math.Max(0, c.G - 12), b = Math.Max(0, c.B - 20);
                red += r; green += g; blue += b;
                energy += r + g + b;
                if (r + g + b > 18) visible++;
                if (c.R > 248 && c.G > 248 && c.B > 248) white++;
            }
            if (energy <= 0 || visible < 300)
                throw new Exception(effectName + " rendered nothing (visible=" + visible + ", energy=" + energy + ")");
            if (white > 0)
                throw new Exception(effectName + " clipped to white pixels: " + white);
            if (nightmare && blue <= red)
                throw new Exception(effectName + " lost its violet/blue character: R=" + red + " B=" + blue);
            if (!nightmare && red <= blue)
                throw new Exception(effectName + " lost its red character: R=" + red + " B=" + blue);

            using (var saved = new Texture2D(gd, W, H))
            {
                saved.SetData(image);
                using var file = File.Create(Path.Combine(outputDir, effectName + "_AE_gpu.png"));
                saved.SaveAsPng(file, W, H);
            }
            total++;
            Console.WriteLine($"PASS AE slash trail renders with baked maps: {effectName} (visible={visible}, R={red}, G={green}, B={blue})");
        }
        Console.WriteLine(total + " AE slash trail GPU checks passed.");
    }

    private static Texture2D LoadPng(GraphicsDevice gd, string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Texture2D.FromStream(gd, stream);
    }

    private static Texture2D LoadFractalNoise(GraphicsDevice gd, string sourceRoot)
    {
        string path = Path.Combine(sourceRoot, "Assets", "Textures", "Procedural", "Baked", "FractalNoise.rawimg");
        if (File.Exists(path))
        {
            byte[] raw = File.ReadAllBytes(path);
            if (raw.Length >= 12)
            {
                int w = BitConverter.ToInt32(raw, 4), h = BitConverter.ToInt32(raw, 8);
                if (w > 0 && h > 0 && raw.Length >= 12 + w * h * 4)
                {
                    var data = new Color[w * h];
                    for (int i = 0; i < data.Length; i++)
                    {
                        int o = 12 + i * 4;
                        data[i] = new Color(raw[o], raw[o + 1], raw[o + 2], raw[o + 3]);
                    }
                    var noise = new Texture2D(gd, w, h);
                    noise.SetData(data);
                    return noise;
                }
            }
        }
        var fallback = new Texture2D(gd, 64, 64);
        var fallbackData = new Color[64 * 64];
        for (int i = 0; i < fallbackData.Length; i++)
        {
            byte v = (byte)(128 + 120 * Math.Sin(i % 64 * 0.21) * Math.Cos(i / 64 * 0.17));
            fallbackData[i] = new Color(v, v, v, 255);
        }
        fallback.SetData(fallbackData);
        return fallback;
    }
}
