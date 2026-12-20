namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusStormSea
{
    private const float SwellHeight = 30f;
    private const float CrossSwellHeight = 15f;
    private const float ChopHeight = 5f;
    private const double CrossSwellRate = 1.80d;
    private const float SurfaceOrbitSpeed = 17f;
    internal const float MaxLift = SwellHeight + CrossSwellHeight + ChopHeight;
    internal const float SurfaceOrbitRadius = SurfaceOrbitSpeed / (float)CrossSwellRate;
    internal const float SurfaceReturnFlow = -46f;
    internal static readonly Vector3 Frequency = new(.0108f, .0064f, .030f);
    internal static readonly Vector3 Height = new(SwellHeight, CrossSwellHeight, ChopHeight);
    internal static readonly Vector3 Shape = new(.29f, .17f, -.13f);

    private static long _clockOffset;
    private static BoatImpact? _boatImpact;
    private static BoatImpact? _boatLanding;

    internal readonly record struct BoatImpact(Vector2 Position, int Heading, Vector2 Ejection, float Current,
        float Strength, float CrestCut, uint Tick)
    {
        internal const int Lifetime = 50;
        private const int CrestRecoveryTicks = 36;
        internal uint Age => unchecked(Main.GameUpdateCount - Tick);
        internal bool BreaksCrest => CrestCut > 0f;

        internal Vector4 BreakParameters
        {
            get
            {
                float age = Age;
                float amount = CrestCut * OlympusDarkSeaIncidents.Fade(0f, 5f, age) *
                    (1f - OlympusDarkSeaIncidents.Fade(10f, CrestRecoveryTicks, age));
                float surge = Heading * Ejection.X * .26f * age / (1f + age * .04f);
                return new Vector4(Position.X + surge + Current * age * .48f, 42f + age * .77f, amount, Heading);
            }
        }
    }

    internal static BoatImpact? RecentBoatImpact => _boatImpact is { } impact && impact.Age < BoatImpact.Lifetime
        ? impact : null;

    internal static BoatImpact? RecentBoatLanding =>
        _boatLanding is { } landing && landing.Age < BoatImpact.Lifetime ? landing : null;

    internal static void ClearBoatImpact() => _boatImpact = _boatLanding = null;

    internal static void HitByBoat(float worldX, float horizontalSpeed, float closingSpeed, int facing,
        float strength, bool breaksCrest)
    {
        float lift = LiftAt(worldX);
        Vector2 position = new(worldX, OlympusDarkSeaWaterDepth.SurfaceWorldY - lift);
        int heading = Math.Abs(horizontalSpeed) > .2f ? Math.Sign(horizontalSpeed) : facing;
        float current = SurfaceFlowAt(worldX, Phases) / 60f;
        float forward = Math.Max(0f, (horizontalSpeed - current) * heading);
        float scale = breaksCrest ? 1f : .62f;
        Vector2 ejection = new(scale * Math.Clamp(.65f + forward * .48f + closingSpeed * .11f, .8f, 7.5f),
            scale * Math.Clamp(1.10f + closingSpeed * .33f + forward * .09f, 1.4f, 6.4f));
        float cut = breaksCrest ? Math.Min(24f, lift * .54f) * strength : 0f;
        BoatImpact impact = new(position, heading, ejection, current, strength, cut, Main.GameUpdateCount);
        if (breaksCrest)
            _boatImpact = impact;
        else
            _boatLanding = impact;
        OlympusSeaImpactSystem.Hit(worldX, OlympusDarkSeaWaterDepth.SurfaceWorldY, horizontalSpeed,
            closingSpeed, .42f + strength * .77f, breaksCrest ? 76f : 51f);
        OlympusBoatAudio.PlayImpact(position, heading, strength, breaksCrest, ejection.X);
    }

    internal static void SyncClock(uint serverTick) => _clockOffset = (long)serverTick - Main.GameUpdateCount;

    internal static Vector3 Phases => PhasesAt(Main.GameUpdateCount);

    internal static Vector3 PhasesAt(uint tick)
    {
        double seconds = ((long)tick + (Main.netMode == NetmodeID.MultiplayerClient ? _clockOffset : 0L)) / 60d;
        return new Vector3(Phase(-2.45d), Phase(CrossSwellRate, .9d), Phase(-4.15d));

        float Phase(double velocity, double start = 0d) => (float)((seconds * velocity + start) % Math.Tau);
    }

    internal static float RenderedLiftAt(float x, Vector3 phases, bool previousTick = false) =>
        Math.Min(MaxLift, LiftAt(x, phases) + OlympusSeaImpactSystem.RiseAt(x, OlympusDarkSeaWaterDepth.SurfaceWorldY, previousTick));

    internal static float LiftAt(float worldX) => LiftAt(worldX, Phases);

    internal static Vector3 HullWaterLevels(float worldX, Vector3 phases)
    {
        const float offset = OlympusHullBuoyancy.ProbeOffset;
        return -new Vector3(LiftAt(worldX - offset, phases), LiftAt(worldX, phases), LiftAt(worldX + offset, phases));
    }

    internal static float LiftAt(float worldX, Vector3 phases)
    {
        float storm = OlympusDarkSeaWeather.StormAt(worldX);
        return storm > 0f ? LiftAt(worldX, phases, storm) : 0f;
    }

    internal static float LiftAt(float worldX, Vector3 phases, float storm)
    {
        float lift = UnbrokenLiftAt(worldX, phases, storm);
        if (lift <= 0f || RecentBoatImpact is not BoatImpact impact) return lift;

        Vector4 cut = impact.BreakParameters;
        float distance = (worldX - cut.X) * cut.W / cut.Y;
        if (cut.Z <= 0f || distance is <= -.75f or >= 1.60f) return lift;
        float span = distance < 0f ? .75f : 1.13f;
        float collapse = 1f - OlympusDarkSeaIncidents.Fade(0f, span, Math.Abs(distance));
        float lip = OlympusDarkSeaIncidents.Fade(.50f, 1.04f, distance) *
            (1f - OlympusDarkSeaIncidents.Fade(1.04f, 1.60f, distance));
        return Math.Clamp(lift + cut.Z * (.22f * lip - collapse), 0f, MaxLift);
    }

    internal static float UnbrokenLiftAt(float worldX, Vector3 phases, float storm)
    {
        Vector3 angle = Frequency * worldX + phases;
        float swell = MathF.Sin(Steepen(angle.X, storm, Shape.Y));
        float crossSwell = MathF.Sin(Steepen(angle.Y, storm, Shape.Z));
        float chop = MathF.Sin(angle.Z + swell * .9f);
        return storm * (Height.X * Crest(swell) + Height.Y * Crest(crossSwell) + Height.Z * Crest(chop));
    }

    // Narrow the moving crest, with a steeper face on the leading side of each swell.
    private static float Steepen(float phase, float storm, float lean)
    {
        float cosine = MathF.Cos(phase);
        return phase + storm * cosine * (-Shape.X + lean * cosine);
    }

    internal static float ProjectedLift(float worldX, float depth, Vector3 phases) =>
        LiftAt(worldX, phases) * MathHelper.SmoothStep(1f, 0f, depth / 152f);

    internal static float BreakingAt(float worldX, Vector3 phases, float storm)
    {
        Vector3 compression = CrestCompression(worldX, phases);
        return OlympusDarkSeaIncidents.Fade(.52f, .86f, Vector3.Dot(Height, compression) * (storm * 1.75f));
    }

    internal static float BreakerPushAt(float worldX, Vector3 phases, float storm)
    {
        Vector3 compression = CrestCompression(worldX, phases) * Height;
        float total = compression.X + compression.Y + compression.Z;
        // The cross swell travels west. The primary swell and chop travel east.
        float heading = Math.Clamp((compression.X - compression.Y + compression.Z) / Math.Max(.01f, total), -1f, 1f);
        return heading * OlympusDarkSeaIncidents.Fade(.52f, .86f, total * (storm * 1.75f));
    }

    private static Vector3 CrestCompression(float worldX, Vector3 phases)
    {
        Vector3 angle = Frequency * worldX + phases;
        float swell = MathF.Sin(angle.X);
        float chopPhase = angle.Z + swell * .9f;
        // The horizontal displacement is proportional to cos(phase). Its derivative measures compression.
        return new(Frequency.X * swell, Frequency.Y * MathF.Sin(angle.Y),
            (Frequency.Z + .9f * Frequency.X * MathF.Cos(angle.X)) * MathF.Sin(chopPhase));
    }

    internal static float SurfaceFlowAt(float worldX, Vector3 phases)
    {
        float wind = OlympusDarkSea.WindAt(worldX / 16f);
        if (OlympusDarkSeaIncidents.Current.TryStormWind(worldX, out float gale, out float gust))
            wind = MathHelper.Lerp(wind, gale, Math.Min(1f, gust * 2f));
        float orbital = MathF.Sin(worldX * Frequency.Y + phases.Y) * SurfaceOrbitSpeed;
        return SurfaceReturnFlow + wind * 24f + orbital;
    }

    internal static float SurfaceWaveOffsetAt(float worldX, Vector3 phases) =>
        -MathF.Cos(worldX * Frequency.Y + phases.Y) * SurfaceOrbitRadius;

    // Steeper crests and broad troughs. Keep in step with the reflection shader's SwellHeight.
    private static float Crest(float wave)
    {
        float ridge = .5f + .5f * wave;
        return ridge * (.55f + .45f * ridge);
    }
}
