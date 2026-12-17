using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.Menu;

internal sealed class MenuSnowfall : IDisposable
{
    private const float ReferenceHeight = 1080f;
    private const float ReferenceWidth = 1920f;
    private const float Overscan = 64f;
    private const int TileSize = 32;
    private const int ShapeCount = 4;
    private static readonly Vector2 TileCenter = new(TileSize * 0.5f);

    private static readonly Layer[] Layers =
    {
        new(190, 1.5f, 3.1f, 35f, 75f, 0.34f, 0.23f, 0.48f, new Color(192, 213, 233)),
        new(116, 3.8f, 7.8f, 63f, 120f, 0.60f, 0.35f, 0.69f, new Color(216, 232, 246)),
        new(36, 7.3f, 15.5f, 104f, 179f, 0.93f, 0.46f, 0.78f, new Color(233, 242, 250)),
        new(9, 20f, 39f, 155f, 228f, 1.20f, 0.24f, 0.42f, new Color(199, 222, 240))
    };

    private readonly Random _random;
    private Flake[] _flakes = Array.Empty<Flake>();
    private Texture2D _atlas;
    private float _fieldWidth;
    private float _gustPhase;
    private float _draftPhase;

    public MenuSnowfall(Random random) => _random = random;

    public void Update(GraphicsDevice device, MenuGlass glass, float step)
    {
        Viewport viewport = device.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0)
            return;

        float pixelScale = viewport.Height / ReferenceHeight;
        float width = viewport.Width / pixelScale;
        if (MathF.Abs(width - _fieldWidth) > 1f)
            FillField(width);

        if (_atlas == null || _atlas.IsDisposed || _atlas.GraphicsDevice != device)
        {
            _atlas?.Dispose();
            _atlas = CreateAtlas(device);
        }

        _gustPhase = AdvancePhase(_gustPhase, step * 0.36f);
        _draftPhase = AdvancePhase(_draftPhase, step * 0.79f);
        float breeze = 35f + 22f * MathF.Sin(_gustPhase) + 12f * MathF.Sin(_draftPhase + 0.9f);

        for (int i = 0; i < _flakes.Length; i++)
        {
            ref Flake flake = ref _flakes[i];
            Layer layer = Layers[flake.Layer];
            flake.Phase = AdvancePhase(flake.Phase, step * flake.FlutterRate);
            flake.Rotation = AdvancePhase(flake.Rotation, step * flake.Spin);
            float flutter = MathF.Sin(flake.Phase);
            float tumble = MathF.Cos(flake.Phase * 2f + flake.Tilt);
            float localWind = 14f * MathF.Sin(flake.Position.Y / ReferenceHeight * 5f - _draftPhase);
            flake.Position.X += ((breeze + localWind) * layer.Wind + flake.Drift + flutter * flake.Sway) * step;
            flake.Position.Y += flake.FallSpeed * (1f + tumble * 0.16f) * step;

            if (flake.ContactY > 0f && flake.Position.Y >= flake.ContactY)
            {
                flake.ContactY = 0f;
                if (glass.TryLand(flake.Position / new Vector2(width, ReferenceHeight), flake.Size,
                    flake.Shape, flake.Rotation + flutter * 0.29f))
                {
                    flake = CreateFlake(flake.Layer, -Overscan);
                    continue;
                }
            }

            if (flake.Position.Y > ReferenceHeight + Overscan)
            {
                flake = CreateFlake(flake.Layer, -Overscan);
            }
            else if (flake.Position.X < -Overscan)
            {
                flake.Position.X += _fieldWidth + 2f * Overscan;
            }
            else if (flake.Position.X > _fieldWidth + Overscan)
            {
                flake.Position.X -= _fieldWidth + 2f * Overscan;
            }
        }
    }

    public void Draw(SpriteBatch batch, bool foreground, float snowLine, float sceneOpacity)
    {
        if (_atlas == null)
            return;

        float pixelScale = batch.GraphicsDevice.Viewport.Height / ReferenceHeight;
        foreach (ref readonly Flake flake in _flakes.AsSpan())
        {
            bool near = flake.Layer >= Layers.Length - 2;
            if (near != foreground)
                continue;

            Layer layer = Layers[flake.Layer];
            float flutter = MathF.Sin(flake.Phase);
            float tumble = MathF.Cos(flake.Phase * 2f + flake.Tilt);
            // Preserve the title and menu contrast without cutting a hole in the snow.
            float x = MathF.Abs(flake.Position.X / _fieldWidth - 0.5f);
            float y = MathF.Abs(flake.Position.Y / ReferenceHeight - 0.40f);
            float menuMask = MathHelper.SmoothStep(1f, 0f, (x - 0.065f) / 0.15f)
                * MathHelper.SmoothStep(1f, 0f, (y - 0.25f) / 0.19f);
            float edge = (snowLine - (flake.Position.Y + flake.Size) / ReferenceHeight) / .10f;
            float opacity = flake.Opacity * (0.94f + 0.06f * tumble) * (1f - 0.37f * menuMask) *
                sceneOpacity * MathHelper.SmoothStep(0f, 1f, edge);
            float scale = flake.Size * pixelScale / (TileSize * 0.67f);
            Vector2 projectedScale = new(scale * (0.83f + 0.17f * tumble), scale);
            Rectangle source = new(flake.Shape * TileSize, flake.Layer * TileSize, TileSize, TileSize);
            batch.Draw(_atlas, flake.Position * pixelScale, source, layer.Tint * opacity,
                flake.Rotation + flutter * 0.29f, TileCenter, projectedScale, SpriteEffects.None, 0f);
        }
    }

    public void DrawAdhered(SpriteBatch batch, Vector2 position, float size, int shape, float rotation, float opacity)
    {
        Rectangle source = new(shape * TileSize, (Layers.Length - 2) * TileSize, TileSize, TileSize);
        batch.Draw(_atlas, position, source, new Color(225, 240, 250) * opacity, rotation, TileCenter,
            size / (TileSize * 0.67f), SpriteEffects.None, 0f);
    }

    private void FillField(float width)
    {
        _fieldWidth = width;
        float densityScale = MathHelper.Clamp(width / ReferenceWidth, 0.25f, 2.5f);
        int[] counts = new int[Layers.Length];
        int total = 0;
        for (int layer = 0; layer < Layers.Length; layer++)
        {
            counts[layer] = Math.Max(1, (int)MathF.Round(Layers[layer].Count * densityScale));
            total += counts[layer];
        }

        _flakes = new Flake[total];
        int index = 0;
        for (int layer = 0; layer < Layers.Length; layer++)
        {
            for (int i = 0; i < counts[layer]; i++)
                _flakes[index++] = CreateFlake(layer, Range(-Overscan, ReferenceHeight + Overscan));
        }
    }

    private Flake CreateFlake(int layerIndex, float y)
    {
        Layer layer = Layers[layerIndex];
        float size = _random.NextSingle();
        return new Flake
        {
            Layer = layerIndex,
            Shape = _random.Next(ShapeCount),
            Position = new Vector2(Range(-Overscan, _fieldWidth + Overscan), y),
            Size = MathHelper.Lerp(layer.MinSize, layer.MaxSize, size * size),
            FallSpeed = MathHelper.Lerp(layer.MinFall, layer.MaxFall, 0.36f * size + 0.64f * _random.NextSingle()),
            Opacity = Range(layer.MinOpacity, layer.MaxOpacity),
            Drift = Range(-18f, 17f) * layer.Wind,
            Sway = Range(9f, 36f) * layer.Wind,
            FlutterRate = Range(1.5f, 4.1f),
            Phase = Range(0f, MathHelper.TwoPi),
            Tilt = Range(0f, MathHelper.TwoPi),
            Rotation = Range(0f, MathHelper.TwoPi),
            Spin = Range(-1.15f, 1.15f),
            ContactY = layerIndex == Layers.Length - 1 && _random.NextSingle() < 0.68f && y < ReferenceHeight * 0.88f
                ? Range(Math.Max(y + 24f, ReferenceHeight * 0.15f), ReferenceHeight * 0.94f)
                : 0f
        };
    }

    private float Range(float min, float max) => MathHelper.Lerp(min, max, _random.NextSingle());

    private static float AdvancePhase(float phase, float step)
    {
        phase += step;
        if (phase > MathHelper.TwoPi)
            return phase - MathHelper.TwoPi;
        if (phase < 0f)
            return phase + MathHelper.TwoPi;
        return phase;
    }

    private static Texture2D CreateAtlas(GraphicsDevice device)
    {
        int width = ShapeCount * TileSize;
        int height = Layers.Length * TileSize;
        var pixels = new Color[width * height];
        var shapeRandom = new Random(9137);
        for (int layer = 0; layer < Layers.Length; layer++)
        {
            for (int shape = 0; shape < ShapeCount; shape++)
            {
                // Irregular overlapping grains give the in-focus flakes the shape of snow aggregates.
                var grains = new Vector3[6];
                grains[0] = new Vector3(0.02f, -0.06f, 0.43f);
                for (int i = 1; i < grains.Length; i++)
                {
                    float angle = (i + shapeRandom.NextSingle() * 0.75f) * MathHelper.TwoPi / (grains.Length - 1);
                    float offset = 0.22f + 0.25f * shapeRandom.NextSingle();
                    grains[i] = new Vector3(MathF.Cos(angle) * offset, MathF.Sin(angle) * offset,
                        0.18f + 0.24f * shapeRandom.NextSingle());
                }

                for (int y = 0; y < TileSize; y++)
                {
                    for (int x = 0; x < TileSize; x++)
                    {
                        float u = (x + 0.5f - TileCenter.X) / (TileSize * 0.39f);
                        float v = (y + 0.5f - TileCenter.Y) / (TileSize * 0.39f);
                        float alpha = 0f;
                        if (layer == 0 || layer == Layers.Length - 1)
                        {
                            // Feather the distant specks and the nearest out-of-focus flakes.
                            float oval = u + v * (shape - 1.5f) * 0.19f;
                            float radius = oval * oval * (1.12f + shape * 0.17f) + v * v;
                            float exponent = layer == 0 ? 1.64f : 2.12f + shape * 0.27f;
                            alpha = MathF.Max(0f, (MathF.Exp(-radius * exponent) - 0.078f) / 0.922f);
                        }
                        else
                        {
                            foreach (Vector3 grain in grains)
                            {
                                float dx = u - grain.X;
                                float dy = v - grain.Y;
                                float distance = (dx * dx + dy * dy) / (grain.Z * grain.Z);
                                float softness = layer == 1 ? 0.95f : 0.63f;
                                float coverage = MathHelper.SmoothStep(1f, 0f, (distance - 0.30f) / softness);
                                alpha += (1f - alpha) * coverage * 0.88f;
                            }
                        }

                        if (x == 0 || y == 0 || x == TileSize - 1 || y == TileSize - 1)
                            alpha = 0f;
                        pixels[(layer * TileSize + y) * width + shape * TileSize + x] = Color.White * alpha;
                    }
                }
            }
        }

        var texture = new Texture2D(device, width, height);
        texture.SetData(pixels);
        return texture;
    }

    public void Dispose()
    {
        _atlas?.Dispose();
        _atlas = null;
    }

    private readonly record struct Layer(int Count, float MinSize, float MaxSize, float MinFall, float MaxFall,
        float Wind, float MinOpacity, float MaxOpacity, Color Tint);

    private struct Flake
    {
        public int Layer;
        public int Shape;
        public Vector2 Position;
        public float Size;
        public float FallSpeed;
        public float Drift;
        public float Sway;
        public float FlutterRate;
        public float Phase;
        public float Tilt;
        public float Rotation;
        public float Spin;
        public float Opacity;
        public float ContactY;
    }
}
