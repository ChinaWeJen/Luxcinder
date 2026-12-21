namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusRainAtlas
{
    private const int Width = 256;
    private const int Height = 320;
    internal static readonly Rectangle Mist = new(2, 2, 112, 76);
    internal static readonly Rectangle Streak = new(126, 2, 8, 48);
    private static readonly Rectangle[] RippleCrests =
    [
        new(2, 82, 54, 28), new(62, 82, 54, 28), new(152, 82, 54, 28),
    ];
    internal static readonly Rectangle RainSheet = new(2, 224, 153, 88);
    internal static readonly Rectangle Glow = new(161, 128, 88, 84);
    internal static readonly Rectangle Whitecap = new(142, 4, 108, 58);

    internal static Texture2D Create(GraphicsDevice device)
    {
        Color[] data = new Color[Width * Height];
        Paint(data, Mist, (u, v) =>
        {
            float wave = MathF.Sin(u * 11f) * .09f + MathF.Sin(u * 24f + .8f) * .04f;
            float envelope = MathF.Pow(MathF.Sin(MathHelper.Pi * u), 1.4f) *
                MathF.Exp(-MathF.Pow((v - .5f + wave) * 4.9f, 2f));
            float grain = .57f * Noise(u * 3f, v * 4f) + .29f * Noise(u * 9f + 11f, v * 9f) +
                .14f * Noise(u * 18f, v * 21f + 23f);
            return envelope * MathHelper.SmoothStep(0f, 1f, (grain - .11f) * 1.36f);
        });
        Paint(data, RainSheet, (u, v) =>
        {
            float slant = u - v * .24f;
            float bands = .57f * Noise(slant * 15f, v * 2.5f + 18f) +
                .32f * Noise(slant * 40f + 6f, v * 3f) +
                .11f * Noise(slant * 73f, v * 5f + 23f);
            return MathHelper.SmoothStep(0f, .82f, bands) *
                MathF.Pow(MathF.Sin(MathHelper.Pi * u), 1.6f) *
                MathF.Pow(MathF.Sin(MathHelper.Pi * v), 1.45f);
        });
        Paint(data, Streak, (u, v) =>
        {
            float taper = .17f + v * .74f;
            float x = (u - .5f) * 2f / taper;
            return MathF.Exp(-x * x * 2.8f) * v * MathHelper.SmoothStep(0f, 1f, (1f - v) * 12f);
        });
        for (int i = 0; i < RippleCrests.Length; i++)
        {
            int variant = i;
            Paint(data, RippleCrests[i], (u, v) => Ripple(u, v, variant));
        }
        Paint(data, Glow, (u, v) =>
        {
            float x = (u - .5f) * 2f;
            float y = (v - .57f) * 2.25f;
            float falloff = MathF.Exp(-x * x * 4.8f - y * y * 5.6f);
            float cloud = .55f * Noise(u * 8f + 5f, v * 5f) + .45f * Noise(u * 4f, v * 3f + 14f);
            return falloff * MathHelper.Lerp(.62f, 1.16f, cloud) *
                MathF.Sin(MathHelper.Pi * u) * MathF.Sin(MathHelper.Pi * v);
        });

        Paint(data, Whitecap, (u, v) =>
        {
            float bend = .075f * MathF.Sin(u * 9f) + .035f * MathF.Sin(u * 29f);
            float grain = .5f * Noise(u * 15f + 8f, v * 7f) + .5f * Noise(u * 28f + 3f, v * 22f);
            float front = MathF.Exp(-MathF.Pow((v - .29f + bend) * 8.3f, 2f));
            float lace = MathF.Exp(-MathF.Pow((v - .61f + bend) * 4.3f, 2f));
            float edge = MathF.Sin(MathHelper.Pi * u);
            return edge * (front * MathHelper.SmoothStep(.03f, .96f, grain * 1.24f) +
                .58f * lace * MathHelper.SmoothStep(0f, 1f, (grain - .33f) * 2.6f));
        });

        Texture2D atlas = new(device, Width, Height);
        atlas.SetData(data);
        return atlas;
    }

    internal static Rectangle RippleCrest(float variation) => RippleCrests[(int)(variation * RippleCrests.Length)];

    private static float Ripple(float u, float v, int variant)
    {
        float x = (u - .5f) * 2f;
        float y = (v - .5f) * 2f;
        float radius = MathF.Sqrt(x * x + y * y);
        float edge = .70f + .080f * MathF.Sin(x * 5.8f + y * 4f + variant * 2.2f);
        float crest = MathF.Exp(-MathF.Pow((radius - edge) * 9f, 2f));
        float facing = MathHelper.SmoothStep(0f, 1f, (.83f * y + .23f * x + .11f) * 2.8f);
        float broken = MathHelper.SmoothStep(0f, 1f,
            (Noise(x * 3.3f + 7f * variant, y * 2f + 3f) - .28f) * 2.65f);
        return crest * facing * broken;
    }

    private static void Paint(Color[] data, Rectangle area, Func<float, float, float> alpha)
    {
        for (int y = 0; y < area.Height; y++)
            for (int x = 0; x < area.Width; x++)
                data[(area.Top + y) * Width + area.Left + x] = Color.White *
                    alpha((x + .5f) / area.Width, (y + .5f) / area.Height);
    }

    private static float Noise(float x, float y)
    {
        int ix = (int)MathF.Floor(x);
        int iy = (int)MathF.Floor(y);
        float u = MathHelper.SmoothStep(0f, 1f, x - ix);
        float v = MathHelper.SmoothStep(0f, 1f, y - iy);
        return MathHelper.Lerp(MathHelper.Lerp(NoiseCorner(ix, iy), NoiseCorner(ix + 1, iy), u),
            MathHelper.Lerp(NoiseCorner(ix, iy + 1), NoiseCorner(ix + 1, iy + 1), u), v);
    }

    private static float NoiseCorner(int x, int y)
    {
        uint value = (uint)x * 0x45d9f3bu ^ (uint)y * 0x69ac185bu;
        value = (value ^ (value >> 16)) * 0x45d9f3bu;
        return ((value ^ (value >> 16)) & 255u) / 255f;
    }
}
