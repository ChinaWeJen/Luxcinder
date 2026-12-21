using Terraria.GameContent;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed partial class OlympusSeaImpactSystem
{
    private const int CellSize = 40;
    private static readonly Rectangle PixelSource = new(0, 0, 1, 1);
    private static readonly Rectangle SprayBody = new(0, 0, CellSize, CellSize);
    private static readonly Rectangle SprayGlint = new(CellSize, 0, CellSize, CellSize);
    private static readonly Rectangle BubbleGlass = new(CellSize * 2, 0, CellSize, CellSize);
    private static readonly Rectangle BubbleRim = new(CellSize * 3, 0, CellSize, CellSize);
    private static readonly Rectangle BubbleGlint = new(CellSize * 4, 0, CellSize, CellSize);
    private static readonly Color Foam = new(201, 226, 229);
    private static readonly Color DeepFoam = new(153, 184, 207);
    private Texture2D _atlas;

    private void DrawSeaParticles(On_Main.orig_DrawDust orig, Main main)
    {
        orig(main);
        if (Main.gameMenu || Main.mapFullscreen || _impacts.Count + _spray.Count + _bubbles.Count == 0) return;

        SpriteBatch batch = Main.spriteBatch;
        if (_atlas is not { IsDisposed: false })
        {
            _atlas = new Texture2D(batch.GraphicsDevice, CellSize * 5, CellSize);
            _atlas.SetData(BuildParticleAtlas());
        }
        Vector2 camera = Main.screenPosition;
        float night = OlympusDarkSea.NightAmount();
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            foreach (Bubble bubble in _bubbles)
                DrawBubble(batch, camera, bubble);
            foreach (Impact impact in _impacts)
                DrawRipple(batch, camera, impact, night);
            foreach (Spray spray in _spray)
                DrawSpray(batch, camera, spray, night);
        }
        finally { batch.End(); }
    }

    private void DrawRipple(SpriteBatch batch, Vector2 camera, Impact wave, float night)
    {
        float age = wave.Age;
        if (age >= WaveLifetime || !InView(new Vector2(wave.X, wave.Waterline))) return;

        float opacity = wave.Envelope(age) * Math.Min(age / 3f, 1f) * Math.Min(wave.Strength, 1f);
        float center = wave.Center(age);
        float radius = wave.Span * .40f + wave.Travel(age);
        float yScale = Math.Clamp(radius * .093f, .75f, 13f);
        Color color = Color.Lerp(Foam, DeepFoam, night * .66f);
        DrawRing(radius, yScale, opacity * .76f, 0f);
        if (radius > 10f)
            DrawRing(radius * .69f, yScale * .68f, opacity * .47f, 1.7f);

        void DrawRing(float r, float height, float alpha, float shift)
        {
            Vector2 previous = default;
            bool previousClear = false;
            for (int i = 0; i <= 28; i++)
            {
                float angle = MathHelper.TwoPi * i / 28f;
                float side = MathF.Sin(angle);
                float x = center + MathF.Cos(angle) * r;
                Vector2 at = new(x, SurfaceY(x, wave.Waterline) + 1.5f + height * (1f + side) + shift);
                bool clear = TrySurface(x, wave.Waterline, out _, out _) && !Collision.SolidCollision(at, 1, 1);
                if (previousClear && clear)
                {
                    float grain = .68f + .32f * MathF.Sin(i * 4.12f + wave.X * .16f + shift);
                    float glint = .48f + .52f * MathF.Max(0f, side);
                    Color lit = color;
                    float segmentOpacity = alpha * grain * glint;
                    if (OlympusSeaSurfaceLighting.HasLights)
                        lit = OlympusSeaSurfaceLighting.LightSpray(color, at, Math.Max(0f, at.Y - wave.Waterline), ref segmentOpacity);

                    Line(batch, previous - camera + Vector2.UnitY, at - camera + Vector2.UnitY,
                        2.2f, new Color(23, 58, 72) * (segmentOpacity * .61f));
                    Line(batch, previous - camera, at - camera, .65f + wave.Strength * .54f,
                        lit * Math.Clamp(segmentOpacity, 0f, 1f));
                }
                previous = at;
                previousClear = clear;
            }
        }
    }

    private void DrawSpray(SpriteBatch batch, Vector2 camera, Spray particle, float night)
    {
        if (!InView(particle.Position)) return;

        float age = particle.Age;
        float breakup = MathHelper.SmoothStep(0f, 1f, (age - 5f) / 13f);
        float opacity = Math.Clamp(particle.Strength * 1.3f, .20f, .97f) * (1f - age / 63f);
        float speed = particle.Velocity.Length();
        float width = particle.Size * (particle.Sheet ? 2.1f - breakup * 1.02f : 1f);
        float length = width + speed * (particle.Sheet ? 2.6f - breakup * 1.9f : .24f);
        length = Math.Min(length, Math.Max(width, (SurfaceY(particle.Position.X, particle.Waterline) - particle.Position.Y) * 1.8f));
        Vector2 size = new(length, width);
        Vector2 at = particle.Position - camera;
        float rotation = MathF.Atan2(particle.Velocity.Y, particle.Velocity.X);
        Color light = Color.Lerp(Foam, DeepFoam, night * .72f);
        if (OlympusSeaSurfaceLighting.HasLights)
            light = OlympusSeaSurfaceLighting.LightSpray(light, particle.Position, 0f, ref opacity);
        opacity = Math.Clamp(opacity, 0f, 1f);
        DrawCell(batch, SprayBody, at, size, rotation, Color.Lerp(new Color(42, 108, 129), light, .53f) * (opacity * .76f));
        DrawCell(batch, SprayGlint, at, size, rotation, light * (opacity * (.70f + breakup * .23f)));
    }

    private void DrawBubble(SpriteBatch batch, Vector2 camera, Bubble bubble)
    {
        float expansion = 1f + Math.Min(.36f, (bubble.OriginY - bubble.Position.Y) / 540f);
        float radius = bubble.Radius * expansion;
        float opacity = MathHelper.SmoothStep(.40f, 1f, bubble.Age / 5f) *
            MathHelper.SmoothStep(0f, 1f, (bubble.Lifetime - bubble.Age) / 35f);
        Vector3 light = Lighting.GetSubLight(bubble.Position);
        float illumination = Math.Clamp(Vector3.Dot(light, new Vector3(.20f, .56f, .24f)), .10f, 1f);
        Color pale = Color.Lerp(new Color(108, 151, 178), new Color(224, 245, 243), illumination);
        Vector2 at = bubble.Position - camera;
        if (bubble.Burst > 0)
        {
            float progress = (bubble.Burst - 1f) / 8f;
            DrawCell(batch, BubbleRim, at, new Vector2(radius * (2.0f + 3.5f * progress), 1.1f + radius * .28f),
                0f, pale * (opacity * (1f - progress) * .57f));
            return;
        }

        float oscillation = MathF.Sin(bubble.Phase + bubble.Age * .18f);
        float oval = Math.Min(bubble.Radius * .055f, .21f) * (.72f + oscillation * .59f);
        Vector2 size = new Vector2(1f + oval, 1f - oval) * radius * 2.45f;
        float rotation = MathF.Sin(bubble.Phase + bubble.Age * .104f) * .32f;
        DrawCell(batch, BubbleGlass, at, size, rotation, new Color(23, 57, 76) * (opacity * .61f));
        DrawCell(batch, BubbleRim, at, size, rotation, pale * (opacity * (.50f + illumination * .28f)));
        DrawCell(batch, BubbleGlint, at, size, rotation, pale * (opacity * (.61f + illumination * .32f)));
    }

    private void DrawCell(SpriteBatch batch, Rectangle source, Vector2 position, Vector2 size, float rotation, Color color) =>
        batch.Draw(_atlas, position, source, color, rotation, new Vector2(CellSize * .5f), size / CellSize,
            SpriteEffects.None, 0f);

    private static void Line(SpriteBatch batch, Vector2 from, Vector2 to, float width, Color color)
    {
        Vector2 delta = to - from;
        batch.Draw(TextureAssets.MagicPixel.Value, from, PixelSource, color, MathF.Atan2(delta.Y, delta.X),
            new Vector2(0f, .5f), new Vector2(delta.Length(), width), SpriteEffects.None, 0f);
    }

    private static Color[] BuildParticleAtlas()
    {
        int width = CellSize * 5;
        Color[] pixels = new Color[width * CellSize];
        for (int y = 0; y < CellSize; y++)
        for (int x = 0; x < CellSize; x++)
        {
            float u = (x + .5f) / CellSize * 2f - 1f;
            float v = (y + .5f) / CellSize * 2f - 1f;
            float dropWidth = MathF.Sqrt(Math.Max(0f, 1f - u * u)) * (.66f + u * .27f);
            float edge = Smooth(0f, .16f, dropWidth - Math.Abs(v));
            float spray = edge * Smooth(-.93f, .07f, u) * (1f - Smooth(.73f, .96f, u));
            float specular = spray * (.68f * Bell(u - .41f, .31f) * Bell(v + .26f, .29f) +
                .32f * Bell(v + .36f, .20f));
            float r = MathF.Sqrt(u * u + v * v);
            float glass = (1f - Smooth(.73f, .92f, r)) * (.20f + .52f * Smooth(.24f, .80f, r));
            float rim = Bell(r - .78f, .105f) * (.29f + .62f * MathF.Abs(v)) * (1f - Smooth(.91f, .98f, r));
            float glint = .97f * Bell(u + .28f, .23f) * Bell(v + .55f, .11f) +
                .48f * Bell(u - .37f, .21f) * Bell(v - .52f, .13f);
            int index = y * width + x;
            pixels[index] = Color.White * spray;
            pixels[index + CellSize] = Color.White * specular;
            pixels[index + CellSize * 2] = Color.White * glass;
            pixels[index + CellSize * 3] = Color.White * rim;
            pixels[index + CellSize * 4] = Color.White * glint;
        }
        return pixels;

        static float Bell(float distance, float spread) => MathF.Exp(-distance * distance / (spread * spread));
        static float Smooth(float start, float end, float value) => MathHelper.SmoothStep(0f, 1f, (value - start) / (end - start));
    }
}
