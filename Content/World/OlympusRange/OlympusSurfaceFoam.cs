namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusSurfaceFoam
{
    private const int Cell = 16;
    private const uint StepTicks = 4;
    private const float StepSeconds = StepTicks / 60f;
    private const float MinimumDensity = .012f;
    private static readonly float Survival = MathF.Exp(-StepSeconds / 1.3f);
    private static readonly float Deposition = 1f - MathF.Exp(-StepSeconds * 4.8f);

    private float[] _density = [];
    private float[] _next = [];
    private uint _lastStep;

    internal void Clear()
    {
        Array.Clear(_density);
        _lastStep = 0;
    }

    internal void Update()
    {
        uint tick = Main.GameUpdateCount;
        if (unchecked(tick - _lastStep) < StepTicks) return;
        _lastStep = tick;

        int width = OlympusCrossing.CurrentSeaWidth;
        if (_density.Length != width)
        {
            _density = new float[width];
            _next = new float[width];
        }

        Vector3 phases = OlympusStormSea.Phases;
        OlympusStormSea.BoatImpact? crest = Fresh(OlympusStormSea.RecentBoatImpact);
        OlympusStormSea.BoatImpact? landing = Fresh(OlympusStormSea.RecentBoatLanding);
        for (int i = 0; i < width; i++)
        {
            float x = (i + .5f) * Cell;
            float storm = OlympusCrossingWeather.StormAt(x);
            float previous = 0f;
            // Trace the foam back through the return flow, which travels less than one cell per step.
            if (_density[i] > 0f || Read(i + 1) > 0f)
                previous = Sample(x - OlympusStormSea.SurfaceFlowAt(x, phases) * StepSeconds) * Survival;

            float fresh = storm > .45f ? OlympusStormSea.BreakingAt(x, phases, storm) : 0f;
            float deposit = Math.Min(1f, fresh * Deposition + SplashAt(x, crest) + SplashAt(x, landing));
            float density = previous + (1f - previous) * deposit;
            _next[i] = density >= MinimumDensity && OlympusCrossingWaterDepth.OpenWater(x, OlympusCrossingWaterDepth.SurfaceWorldY)
                ? density : 0f;
        }

        (_density, _next) = (_next, _density);
    }

    private static OlympusStormSea.BoatImpact? Fresh(OlympusStormSea.BoatImpact? impact) =>
        impact is { Age: < StepTicks } ? impact : null;

    private static float SplashAt(float x, OlympusStormSea.BoatImpact? impact)
    {
        if (impact is not { } hit) return 0f;
        float forward = (x - hit.Position.X) * hit.Heading - hit.Ejection.X * hit.Age * .55f;
        float offset = Math.Abs(forward) / (forward < 0f ? 35f : 52f + hit.Ejection.X * 5f);
        return hit.Strength * .67f * MathHelper.SmoothStep(1f, 0f, offset);
    }

    private float Sample(float worldX)
    {
        float cell = worldX / Cell - .5f;
        int left = (int)MathF.Floor(cell);
        return MathHelper.Lerp(Read(left), Read(left + 1), cell - left);
    }

    private float Read(int index) => (uint)index < (uint)_density.Length ? _density[index] : 0f;

    internal void Draw(SpriteBatch batch, Texture2D atlas, Vector2 camera, Vector2 topLeft, Vector2 bottomRight,
        float night, float flash)
    {
        if (_density.Length == 0 || topLeft.Y > OlympusCrossingWaterDepth.SurfaceWorldY + 24f ||
            bottomRight.Y < OlympusCrossingWaterDepth.SurfaceWorldY - OlympusStormSea.MaxLift)
            return;

        const float spacing = 22f;
        double travel = Main.GameUpdateCount * (OlympusStormSea.SurfaceReturnFlow / 60d);
        int first = (int)Math.Floor((topLeft.X - travel - spacing) / spacing);
        int last = (int)Math.Ceiling((bottomRight.X - travel + spacing) / spacing);
        Vector3 phases = OlympusStormSea.Phases;
        Color tint = Color.Lerp(Color.Lerp(new Color(175, 212, 217), new Color(126, 162, 180), night),
            new Color(204, 224, 244), flash * .58f);
        Rectangle source = OlympusRainAtlas.Whitecap;
        Vector2 origin = new(source.Width * .5f, source.Height * .5f);
        for (int i = first; i <= last; i++)
        {
            float x = (float)(i * (double)spacing + travel);
            float density = Sample(x);
            if (density < .037f || !OlympusCrossingWaterDepth.OpenWater(x, OlympusCrossingWaterDepth.SurfaceWorldY))
                continue;

            float lift = OlympusStormSea.LiftAt(x, phases);
            float left = OlympusStormSea.LiftAt(x - 16f, phases);
            float right = OlympusStormSea.LiftAt(x + 16f, phases);
            float angle = MathF.Atan2(left - right, 32f);
            float variation = .5f + .5f * MathF.Sin(i * 2.39996f);
            float depth = 4.8f + 8f * variation;
            Vector2 at = new Vector2(x, OlympusCrossingWaterDepth.SurfaceWorldY + depth - lift) - camera;
            Vector2 size = new(30f + variation * 15f, 6f + density * 11f);
            SpriteEffects flip = (i & 1) == 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            batch.Draw(atlas, at, source, tint * Math.Min(.83f, density * 1.5f), angle, origin,
                size / new Vector2(source.Width, source.Height), flip, 0f);
        }
    }
}
