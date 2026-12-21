using Luxcinder.Content.Vehicles.Boats;
using static Luxcinder.Content.World.OlympusRange.OlympusDarkSeaIncidents;

namespace Luxcinder.Content.World.OlympusRange;

internal struct OlympusWaterspoutBoatMotion
{
    internal enum Stage : byte { None, Orbit, Thrown, Righting }

    private const int RiseTicks = 238;
    private Vector2 _velocity;
    private Vector2 _entry;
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

    internal float ApplySurfaceWind(OlympusDarkSeaIncidents incidents, BoatDriver boat, Player rider)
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
        float lane = spout.LanePressure;
        if (large && distance < core && lane >= .35f)
        {
            Phase = Stage.Orbit;
            _incident = incidents.Serial;
            _age = 0;
            _releaseAt = RiseTicks + Main.rand.Next(30, 62);
            _spin = -side;
            _orbit = side < 0 ? MathHelper.Pi : 0f;
            _turbulence = Main.rand.NextFloat(0f, MathHelper.TwoPi);
            _entry = new Vector2(dx, rider.Bottom.Y);
            _angularSpeed = 0f;
            _velocity = rider.velocity;
            Roll = boat.Roll;
            OlympusBoatAudio.PlayLiftOff(rider, 5.5f);
            return 0f;
        }

        float pressure = (1f - Fade(core, outer, distance)) * lane;
        float gust = .84f + .16f * MathF.Sin(incidents.Age * .13f + distance * .025f);
        float pull = large ? .68f : .15f * Fade(0f, SmallCore, distance);
        float suction = pressure * MathHelper.Lerp(.54f, 1f, Fade(.1f, .79f, pressure));
        boat.ApplyForce(-side * suction * gust * pull);
        return 1f - suction * (large ? .93f : .65f);
    }

    internal static float SmallSpoutRoll(OlympusDarkSeaIncidents incidents, float worldX)
    {
        if (incidents.Kind != Incident.SmallSpout || !incidents.TryGetActiveSpout(out var spout)) return 0f;

        float dx = worldX - spout.X;
        float pressure = (1f - Fade(SmallCore, SmallOuter, Math.Abs(dx))) * spout.LanePressure;
        float gust = .12f * MathF.Sin(incidents.Age * .18f + dx * .024f) +
            .04f * MathF.Sin(incidents.Age * .37f - dx * .013f);
        float heel = Math.Clamp(dx / SmallCore, -1f, 1f) * .034f;
        return (gust + heel) * pressure;
    }

    internal bool MoveInAir(OlympusDarkSeaIncidents incidents, BoatDriver boat, Player rider)
    {
        bool released = false;
        if (Phase == Stage.Orbit)
        {
            if (++_age >= _releaseAt || incidents.Serial != _incident || !incidents.TryGetActiveSpout(out var spout))
            {
                Release();
                released = _age >= RiseTicks * .65f;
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
        velocity.Y = Math.Min(velocity.Y + .36f, 16f);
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
        float entrain = Fade(0f, 62f, _age);
        float rise = Fade(25f, RiseTicks, _age);
        _orbit += MathHelper.Lerp(.009f, .039f, entrain) *
            (1f + .11f * MathF.Sin(_age * .054f + _turbulence));
        float radius = MathHelper.Lerp(Math.Abs(_entry.X), 64f + 9f * MathF.Sin(_orbit * .71f + _turbulence), entrain);
        float nearSide = -MathF.Sin(_orbit);
        Depth = nearSide * entrain * .66f;
        Vector2 target = new(spoutX + MathF.Cos(_orbit) * radius,
            MathHelper.Lerp(_entry.Y, Surface - BoatMount.DeckHeightAboveWater - 468f, rise) +
                nearSide * entrain * 13f);

        // Carry the boat's entry momentum, then converge on the tightening orbit with bounded acceleration.
        Vector2 desired = Vector2.Clamp((target - feet) * .115f, new Vector2(-8.6f, -6f), new Vector2(8.6f, 4.8f));
        float drag = MathHelper.Lerp(.43f, .26f, entrain);
        _velocity += Vector2.Clamp((desired - _velocity) * drag, new Vector2(-1.7f, -.36f), new Vector2(1.7f, .36f));
        float roll = entrain * (_spin * .20f + nearSide * .28f + .09f * MathF.Sin(_orbit * 1.53f + _turbulence));
        float rollError = MathHelper.WrapAngle(roll - Roll);
        _angularSpeed = Math.Clamp((_angularSpeed + rollError * .027f) * .82f, -.043f, .043f);
    }

    private void Release()
    {
        Phase = Stage.Thrown;
        int side = Math.Abs(_velocity.X) > .3f ? Math.Sign(_velocity.X) : _spin;
        float strength = Fade(28f, RiseTicks * .8f, _age);
        _velocity.X += side * Main.rand.NextFloat(8.5f, 13f) * strength;
        _velocity.Y -= Main.rand.NextFloat(1.5f, 4f) * strength;
        _angularSpeed = Math.Clamp(_angularSpeed + side * .037f * strength, -.075f, .075f);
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
        boat.CarryMomentum(Math.Clamp(_velocity.X * .43f, -BoatDriver.BoostSpeed, BoatDriver.BoostSpeed));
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
