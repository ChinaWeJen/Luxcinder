using Luxcinder.Content.Vehicles.Boats;

namespace Luxcinder.Content.World.OlympusRange;

internal struct OlympusBoatWaveMotion
{
    private OlympusHullBuoyancy _hull;
    private float _lastX;
    private float _airClearance;
    private uint _lastTick;
    private Vector3 _lastWater;
    private Vector3 _lastImmersion;
    private bool _sampled;

    internal bool Airborne { get; private set; }
    internal float DeckOffset => _hull.Heave;
    internal float Pitch => _hull.Pitch;
    internal float VerticalSpeed => _hull.VerticalSpeed;

    internal void TrackWater(float x)
    {
        ResetAfterTeleport(x);
        uint tick = Main.GameUpdateCount;
        if (_sampled && tick == _lastTick) return;

        _hull.Update(OlympusStormSea.HullWaterLevels(x, OlympusStormSea.Phases));
        _lastTick = tick;
        _lastX = x;
        _sampled = true;
    }

    internal void Update(Player rider, BoatDriver boat, bool freeToLift)
    {
        float x = rider.Center.X;
        ResetAfterTeleport(x);
        uint tick = Main.GameUpdateCount;
        if (_sampled && tick == _lastTick) return;

        Vector3 water = OlympusStormSea.HullWaterLevels(x, OlympusStormSea.Phases);
        _hull.Update(water);

        // The same heave and trim carry through the crest. Once all probes clear it, there is only gravity.
        Vector3 immersion = _hull.ImmersionAt(water);
        float clearance = -Math.Max(immersion.Y, Math.Max(immersion.X, immersion.Z));
        bool wasAirborne = Airborne;
        Airborne = freeToLift && clearance >= 0f;
        if (freeToLift && _sampled)
            CheckImpacts(rider, boat, water, immersion, wasAirborne && !Airborne && _airClearance >= 2f);

        _airClearance = Airborne ? Math.Max(_airClearance, clearance) : 0f;
        _sampled = true;
        _lastTick = tick;
        _lastX = x;
        _lastImmersion = immersion;
        _lastWater = water;
    }

    internal Vector2 WakeContact(float calmDeck, float riderFeet, float roll, int heading, float speed)
    {
        float bowTrim = MathF.Tan(roll) * OlympusHullBuoyancy.ProbeOffset * heading;
        float sternWater = heading > 0 ? _lastWater.X : _lastWater.Z;
        float bowWater = heading > 0 ? _lastWater.Z : _lastWater.X;
        // The bow's point of contact moves toward midships as the hull rides higher.
        float bowProbe = MathHelper.Lerp(1f, .55f, BoatDriver.PlaningAt(speed));
        return new Vector2(Wetness(sternWater + bowTrim),
            Wetness(MathHelper.Lerp(_lastWater.Y, bowWater, bowProbe) - bowTrim * bowProbe));

        float Wetness(float lift) => 1f - OlympusDarkSeaIncidents.Fade(2f, 15f, calmDeck + lift - riderFeet);
    }

    private void ResetAfterTeleport(float x)
    {
        if (_sampled && Math.Abs(x - _lastX) > BoatDriver.BoostSpeed * 2f)
            this = default;
    }

    private void CheckImpacts(Player rider, BoatDriver boat, Vector3 water, Vector3 immersion, bool landed)
    {
        float left = EntrySpeed(immersion.X, _lastImmersion.X);
        float center = EntrySpeed(immersion.Y, _lastImmersion.Y);
        float right = EntrySpeed(immersion.Z, _lastImmersion.Z);
        bool facingRight = rider.direction > 0;
        float bowWater = facingRight ? water.Z : water.X;
        float bowEntry = facingRight ? right : left;
        float bowOffset = rider.direction * OlympusHullBuoyancy.ProbeOffset;
        float speed = Math.Abs(rider.velocity.X);
        bool breaksCrest = bowEntry >= 2.5f && speed >= 6f && bowWater <= -18f && water.Y - bowWater >= 4f &&
            OlympusStormSea.RecentBoatImpact is not { Age: < 12 };

        if (breaksCrest)
        {
            float force = Math.Clamp((speed * .25f + bowEntry * 1.5f) / 18f, 0f, 1f);
            Splash(rider, boat, rider.Center.X + bowOffset, bowEntry, force, true);
        }
        else if (landed && OlympusStormSea.RecentBoatImpact is not { Age: < 4 })
        {
            float closingSpeed = Math.Max(center, Math.Max(left, right));
            if (closingSpeed < 1.75f) return;

            float offset = closingSpeed == center ? 0f : (right > left ? 1f : -1f) * OlympusHullBuoyancy.ProbeOffset;
            float force = Math.Clamp((speed * .15f + closingSpeed * 1.3f) / 18f, 0f, 1f);
            Splash(rider, boat, rider.Center.X + offset, closingSpeed, force, false);
        }

        static float EntrySpeed(float depth, float lastDepth) => depth > 0f && lastDepth <= 0f ? depth - lastDepth : 0f;
    }

    private static void Splash(Player rider, BoatDriver boat, float x, float closingSpeed, float force, bool breakCrest)
    {
        OlympusStormSea.HitByBoat(x, rider.velocity.X, closingSpeed, rider.direction, force, breakCrest);
        boat.ApplyWaterDrag(force * (breakCrest ? .19f : .09f));
    }

    internal void LandFromWaterspout(Player rider, BoatDriver boat, Vector3 water, float heave, float pitch,
        float verticalSpeed)
    {
        this = default;
        float force = Math.Clamp((Math.Abs(rider.velocity.X) * .45f + verticalSpeed * 1.7f) / 18f, .23f, 1f);
        Splash(rider, boat, rider.Center.X, verticalSpeed, force, verticalSpeed >= 11f);
        _hull.TouchDown(water, heave, pitch, verticalSpeed);
    }
}
