using Luxcinder.Content.Vehicles.Boats;

namespace Luxcinder.Content.World.OlympusRange;

internal struct OlympusBoatWaveMotion
{
    private const float Gravity = .34f;
    private const float TakeoffLift = 28f;
    private const float BreakableLift = 18f;
    private OlympusHullBuoyancy _hull;
    private float _lastX;
    private float _lastLift;
    private float _rise;
    private float _verticalSpeed;
    private float _lowestLift;
    private float _launchPush;
    private float _lastWaterDeck;
    private float _lastBowWater;
    private float _lastAirPitch;
    private uint _lastTick;
    private Vector3 _lastWater;
    private bool _sampled;
    private bool _brokeCrest;

    internal bool Airborne { get; private set; }
    internal float DeckOffset => _hull.Heave;
    internal float Pitch => _hull.Pitch;

    internal void PrepareMovement(Player rider)
    {
        if (!Airborne) return;
        float push = Math.Min(.74f, _launchPush);
        _launchPush -= push;
        _verticalSpeed += Gravity - push;
        rider.velocity.Y = _verticalSpeed;
        rider.fallStart = (int)(rider.Bottom.Y / 16f);
    }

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

    internal void Update(Player rider, BoatDriver boat, float calmDeck, bool canTakeOff)
    {
        float x = rider.Center.X;
        float speed = rider.velocity.X;
        ResetAfterTeleport(x);
        uint tick = Main.GameUpdateCount;
        if (_sampled && tick == _lastTick) return;

        Vector3 phases = OlympusStormSea.Phases;
        Vector3 water = OlympusStormSea.HullWaterLevels(x, phases);
        float lift = OlympusStormSea.UnbrokenLiftAt(x, phases, OlympusCrossingWeather.StormAt(x));
        float waterDeck = calmDeck + water.Y;
        float bowWater = OlympusCrossingWaterDepth.SurfaceWorldY + (rider.direction > 0 ? water.Z : water.X);

        float rise = lift - _lastLift;
        if (Airborne)
            ResolveWaterContact(rider, boat, calmDeck, water, bowWater, lift);
        else
        {
            _hull.Update(water);
            if (canTakeOff && _sampled && Math.Abs(_hull.Heave - water.Y) <= 9f && lift >= TakeoffLift && Math.Abs(speed) >= 8.5f &&
                _rise >= .85f && rise >= .30f && _rise - rise >= .13f)
            {
                // Release on the upper face as it curves away beneath the moving hull.
                Airborne = true;
                _brokeCrest = false;
                _lowestLift = lift;
                float launch = Math.Min(6.6f, 3.25f + _rise + (Math.Abs(speed) - 8.5f) * .24f);
                _launchPush = launch * .29f;
                _verticalSpeed = -launch + _launchPush;
                boat.PlaceRiderOnDeck(calmDeck + _hull.Heave);
                rider.velocity.Y = _verticalSpeed;
                OlympusBoatAudio.PlayLiftOff(rider, launch);
            }
        }

        _sampled = true;
        _lastTick = tick;
        _lastX = x;
        _lastLift = lift;
        _rise = rise;
        _lastWaterDeck = waterDeck;
        _lastBowWater = bowWater;
        _lastWater = water;
        _lastAirPitch = AirRoll(rider);
    }

    internal Vector2 WakeContact(float calmDeck, float riderFeet, float roll, int heading)
    {
        float bowTrim = MathF.Tan(roll) * OlympusHullBuoyancy.ProbeOffset * heading;
        float sternWater = heading > 0 ? _lastWater.X : _lastWater.Z;
        float bowWater = heading > 0 ? _lastWater.Z : _lastWater.X;
        return new Vector2(Wetness(sternWater + bowTrim), Wetness(bowWater - bowTrim));

        float Wetness(float lift) => 1f - OlympusCrossingIncidents.Fade(2f, 15f, calmDeck + lift - riderFeet);
    }

    private void ResetAfterTeleport(float x)
    {
        if (_sampled && Math.Abs(x - _lastX) > BoatDriver.BoostSpeed * 2f)
            this = default;
    }

    private void ResolveWaterContact(Player rider, BoatDriver boat, float calmDeck, Vector3 water, float bowWater, float lift)
    {
        if (_verticalSpeed < 0f && rider.velocity.Y >= 0f)
            _verticalSpeed = _launchPush = 0f;

        _lowestLift = Math.Min(_lowestLift, lift);
        float deckY = calmDeck + water.Y;
        float closingSpeed = Math.Max(0f, _verticalSpeed - (deckY - _lastWaterDeck));
        bool landed = rider.Bottom.Y >= deckY && closingSpeed > 0f;
        float airPitch = AirRoll(rider);
        if (!_brokeCrest && _verticalSpeed > 0f && Math.Abs(rider.velocity.X) >= 6f)
        {
            float bowOffset = rider.direction * OlympusHullBuoyancy.ProbeOffset;
            float bowX = rider.Center.X + bowOffset;
            float bowLift = OlympusCrossingWaterDepth.SurfaceWorldY - bowWater;
            float bowY = rider.Bottom.Y + BoatMount.DeckHeightAboveWater - 7f +
                MathF.Tan(airPitch) * bowOffset;
            float bowClosing = _verticalSpeed + (MathF.Tan(airPitch) - MathF.Tan(_lastAirPitch)) * bowOffset -
                (bowWater - _lastBowWater);
            if (bowLift >= BreakableLift && bowLift >= Math.Max(_lowestLift + 6f, lift + 4f) &&
                bowY >= bowWater && bowClosing > .8f)
                Splash(rider, boat, bowX, bowClosing, true);
            else if (landed && lift >= BreakableLift && lift >= _lowestLift + 6f && closingSpeed > .8f)
                Splash(rider, boat, rider.Center.X, closingSpeed, true);
        }

        if (!landed) return;
        if (closingSpeed > 1.4f)
        {
            if (!_brokeCrest)
                Splash(rider, boat, rider.Center.X, closingSpeed, false);
            else
            {
                float strength = Math.Clamp(closingSpeed / 9f, .28f, .65f);
                if (OlympusStormSea.RecentBoatImpact is { Age: < 4 })
                    OlympusBoatAudio.PlayImpact(new Vector2(rider.Center.X, OlympusCrossingWaterDepth.SurfaceWorldY + water.Y),
                        rider.direction, strength, false);
                else
                    OlympusStormSea.HitByBoat(rider.Center.X, rider.velocity.X, closingSpeed, rider.direction, strength, false);
            }
        }
        _hull.TouchDown(water, Math.Min(rider.Bottom.Y, deckY + 7f) - calmDeck, airPitch, _verticalSpeed);
        Airborne = false;
    }

    private void Splash(Player rider, BoatDriver boat, float x, float closingSpeed, bool breakCrest)
    {
        _brokeCrest = breakCrest;
        float force = Math.Clamp((Math.Abs(rider.velocity.X) * .45f + closingSpeed * 1.7f) / 18f, .23f, 1f);
        OlympusStormSea.HitByBoat(x, rider.velocity.X, closingSpeed, rider.direction, force, breakCrest);
        boat.ApplyWaterDrag(force * (breakCrest ? .19f : .09f));
    }

    internal void LandFromWaterspout(Player rider, BoatDriver boat, Vector3 water, float heave, float pitch,
        float verticalSpeed)
    {
        this = default;
        Splash(rider, boat, rider.Center.X, verticalSpeed, false);
        _hull.TouchDown(water, heave, pitch, verticalSpeed);
    }

    internal static float AirRoll(Player rider) => rider.direction * Math.Clamp(
        MathF.Atan2(rider.velocity.Y, Math.Max(1f, Math.Abs(rider.velocity.X))) * .52f, -.23f, .23f);
}
