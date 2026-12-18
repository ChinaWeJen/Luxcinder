using Luxcinder.Content.Vehicles.Boats;
using static Luxcinder.Content.World.OlympusRange.OlympusCrossingIncidents;

namespace Luxcinder.Content.World.OlympusRange;

internal struct OlympusWaterspoutBoatMotion
{
    internal enum Stage : byte { None, Orbit, Thrown, Righting }

    private Vector2 _velocity;
    private uint _incident;
    private int _age;
    private int _releaseAt;
    private int _recaptureDelay;
    private int _spin;
    private float _orbit;
    private float _turbulence;
    private float _angularSpeed;

    internal Stage Phase { get; private set; }
    internal float Roll { get; private set; }
    internal float Depth { get; private set; }
    internal bool Airborne => Phase is Stage.Orbit or Stage.Thrown;

    internal float ApplySurfaceWind(OlympusCrossingIncidents incidents, BoatDriver boat, Player rider)
    {
        if (_recaptureDelay > 0)
        {
            _recaptureDelay--;
            return Phase == Stage.Righting ? MathHelper.SmoothStep(.26f, 1f, _age / 48f) : 1f;
        }
        if (!incidents.TryGetActiveSpout(out var spout)) return 1f;

        bool large = incidents.IsLargeSpout;
        float dx = rider.Center.X - spout.X;
        float distance = Math.Abs(dx);
        float core = large ? LargeCore : SmallCore;
        float outer = large ? LargeOuter : SmallOuter;
        if (distance >= outer) return 1f;

        int side = dx == 0f ? -incidents.Direction : Math.Sign(dx);
        float lane = LanePressure(spout);
        if (large && distance < core && lane >= .35f)
        {
            Phase = Stage.Orbit;
            _incident = incidents.Serial;
            _age = 0;
            _releaseAt = Main.rand.Next(110, 151);
            _spin = -side;
            _orbit = side < 0 ? MathHelper.Pi : 0f;
            _turbulence = Main.rand.NextFloat(0f, MathHelper.TwoPi);
            _angularSpeed = _spin * .05f;
            _velocity = new Vector2(rider.velocity.X, Math.Min(rider.velocity.Y, -3.2f));
            Roll = boat.Roll;
            OlympusBoatAudio.PlayLiftOff(rider, 5.5f);
            return 0f;
        }

        float pressure = (1f - Fade(core, outer, distance)) * lane;
        float gust = .84f + .16f * MathF.Sin(incidents.Age * .13f + distance * .025f);
        float pull = large ? .39f : .056f * Fade(0f, SmallCore, distance);
        boat.ApplyForce(-side * pressure * gust * pull);
        return 1f - pressure * (large ? .94f : .55f);
    }

    internal static float SmallSpoutRoll(OlympusCrossingIncidents incidents, float worldX)
    {
        if (incidents.Kind != Incident.SmallSpout || !incidents.TryGetActiveSpout(out var spout)) return 0f;

        float dx = worldX - spout.X;
        float pressure = (1f - Fade(SmallCore, SmallOuter, Math.Abs(dx))) * LanePressure(spout);
        float gust = .12f * MathF.Sin(incidents.Age * .18f + dx * .024f) +
            .04f * MathF.Sin(incidents.Age * .37f - dx * .013f);
        float heel = Math.Clamp(dx / SmallCore, -1f, 1f) * .034f;
        return (gust + heel) * pressure;
    }

    private static float LanePressure(WaterspoutPosition spout) => 1f - Fade(.14f, LaneDepth, spout.Offshore);

    internal bool MoveInAir(OlympusCrossingIncidents incidents, BoatDriver boat, Player rider)
    {
        bool released = false;
        if (Phase == Stage.Orbit)
        {
            if (++_age >= _releaseAt || incidents.Serial != _incident || !incidents.TryGetActiveSpout(out var spout))
            {
                Release();
                released = true;
            }
            else
                Orbit(spout.X, rider.Bottom);
        }
        else
        {
            Fall(ref _velocity, ref _angularSpeed);
            Depth = EaseOutDepth(Depth);
        }

        Roll = MathHelper.WrapAngle(Roll + _angularSpeed);
        boat.CarryMomentum(_velocity.X);
        rider.velocity = _velocity;
        rider.fallStart = (int)(rider.Bottom.Y / 16f);
        return released;
    }

    internal OlympusWaterspoutEjection Separate(Player rider) =>
        new(rider.Bottom, _velocity, Roll, _angularSpeed, Depth, rider.direction);

    internal static float EaseOutDepth(float depth) => Math.Abs(depth) < .012f ? 0f : depth * .85f;

    internal static float ScaleAtDepth(float depth) => 1f + depth * (depth > 0f ? .25f : .35f);

    internal static float OpacityAtDepth(float depth) => 1f - .90f * Fade(.04f, .24f, -depth);

    internal void DelayRecapture() => _recaptureDelay = 120;

    internal static void Fall(ref Vector2 velocity, ref float angularSpeed)
    {
        velocity.X *= .996f;
        velocity.Y = Math.Min(velocity.Y + .36f, 13.5f);
        angularSpeed *= .992f;
    }

    internal static float RightInWater(float roll, ref float angularSpeed)
    {
        angularSpeed = Math.Clamp((angularSpeed - roll * .022f) * .83f, -.16f, .16f);
        roll = MathHelper.WrapAngle(roll + angularSpeed);
        if (Math.Abs(roll) >= .012f || Math.Abs(angularSpeed) >= .008f) return roll;
        angularSpeed = 0f;
        return 0f;
    }

    internal static void DampenOnWaterContact(float roll, float depth, ref float angularSpeed)
    {
        // A tilted hull touches with one end first, losing spin before the center settles.
        float lowEnd = Math.Abs(MathF.Sin(roll)) * OlympusHullBuoyancy.ProbeOffset +
            MathF.Cos(roll) * BoatMount.DeckHeightAboveWater;
        if (depth + lowEnd > BoatMount.DeckHeightAboveWater)
            angularSpeed *= .84f;
    }

    private void Orbit(float spoutX, Vector2 feet)
    {
        float rise = Fade(0f, 74f, _age);
        _orbit += .090f + .028f * MathF.Sin(_age * .107f + _turbulence) +
            .017f * MathF.Sin(_age * .271f - _turbulence);
        float radius = MathHelper.Lerp(LargeCore * .58f, 122f, rise);
        radius *= 1f + .21f * MathF.Sin(_orbit * .73f + _turbulence) + .10f * MathF.Sin(_age * .17f);
        float sway = MathF.Sin(_orbit * .57f + _turbulence) * rise;
        float bounce = MathF.Sin(_orbit * 1.39f + _turbulence) * .66f + sway * .34f;
        // A positive turn moves the right-hand side upward on screen. The near half of the orbit projects lower.
        float nearSide = -MathF.Sin(_orbit);
        Depth = nearSide * Fade(0f, 21f, _age);
        Vector2 target = new(spoutX + MathF.Cos(_orbit) * radius + sway * 28f,
            Surface - BoatMount.DeckHeightAboveWater - rise * (320f - bounce * 41f) +
                nearSide * MathHelper.Lerp(14f, 57f, rise));

        // The changing airflow pulls on velocity, leaving inertia through each reversal.
        Vector2 previous = _velocity;
        _velocity = (_velocity + (target - feet) * new Vector2(.071f, .044f)) * new Vector2(.78f, .82f);
        _velocity = Vector2.Clamp(_velocity, new Vector2(-21f, -14f), new Vector2(21f, 12f));
        _angularSpeed = Math.Clamp(_angularSpeed * .956f + _spin * .0068f +
            (_velocity.X - previous.X) * .0038f + MathF.Sin(_orbit - _turbulence) * .003f, -.18f, .18f);
    }

    private void Release()
    {
        Phase = Stage.Thrown;
        int side = Main.rand.NextBool() ? 1 : -1;
        _velocity.X = side * (Main.rand.NextFloat(12.5f, 18f) +
            Math.Clamp(_velocity.X * side * .18f, -2f, 2f));
        _velocity.Y = Main.rand.NextFloat(-8.8f, .5f) + _velocity.Y * .22f;
        _angularSpeed = Math.Clamp(_angularSpeed + side * Main.rand.NextFloat(.018f, .049f), -.21f, .21f);
    }

    internal void ResolveWaterContact(Player rider, BoatDriver boat, ref OlympusBoatWaveMotion waves,
        float calmDeck, float calmRoll)
    {
        if (Phase == Stage.Righting)
        {
            _age++;
            Roll = RightInWater(Roll, ref _angularSpeed);
            if (Roll == 0f)
                Phase = Stage.None;
            return;
        }

        if (Phase != Stage.Thrown || _velocity.Y <= 0f) return;
        float x = rider.Center.X;
        Vector3 water = OlympusStormSea.HullWaterLevels(x, OlympusStormSea.Phases);
        float deck = calmDeck + water.Y;
        float depth = rider.Bottom.Y - deck;
        DampenOnWaterContact(Roll, depth, ref _angularSpeed);
        if (depth < 0f) return;

        float pitch = MathF.Atan2((water.Z - water.X) * .5f, OlympusHullBuoyancy.ProbeOffset);
        waves.LandFromWaterspout(rider, boat, water, water.Y + Math.Min(depth, 7f), pitch, _velocity.Y);
        boat.CarryMomentum(Math.Clamp(_velocity.X * .58f, -BoatDriver.BoostSpeed, BoatDriver.BoostSpeed));
        Roll = MathHelper.WrapAngle(Roll - calmRoll - pitch);
        _angularSpeed *= .44f;
        Phase = Stage.Righting;
        Depth = 0f;
        _age = 0;
        DelayRecapture();
    }

    internal void ReceivePose(Stage phase, float roll, float depth)
    {
        Phase = phase;
        Roll = roll;
        Depth = depth;
    }
}
