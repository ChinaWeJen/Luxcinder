using Luxcinder.Content.Vehicles.Boats;
using static Luxcinder.Content.World.OlympusRange.OlympusWaterspoutBoatMotion;

namespace Luxcinder.Content.World.OlympusRange;

internal readonly record struct OlympusEjectedBoatPose(Vector2 Deck, float HullRoll, float RiderRoll, float Depth,
    int Heading, bool Settled)
{
    internal OlympusEjectedBoatPose Follow(OlympusEjectedBoatPose target)
    {
        if (target.Settled)
            return target with { RiderRoll = FollowAngle(RiderRoll, target.RiderRoll) };
        return new OlympusEjectedBoatPose(Vector2.Lerp(Deck, target.Deck, .45f),
            FollowAngle(HullRoll, target.HullRoll), FollowAngle(RiderRoll, target.RiderRoll),
            MathHelper.Lerp(Depth, target.Depth, .45f), target.Heading, false);
    }

    private static float FollowAngle(float angle, float target)
    {
        float difference = MathHelper.WrapAngle(target - angle);
        return Math.Abs(difference) < .01f ? target : MathHelper.WrapAngle(angle + difference * .45f);
    }
}

internal sealed class OlympusWaterspoutEjection
{
    private readonly int _heading;
    private Vector2 _deck;
    private Vector2 _hullVelocity;
    private Vector2 _riderVelocity;
    private float _hullAngle;
    private float _hullSpin;
    private float _riderAngle;
    private float _riderSpin;
    private float _depth;
    private bool _hullWet;
    private bool _settled;
    private OlympusHullBuoyancy _buoyancy;

    internal bool RiderAirborne { get; private set; } = true;
    internal bool AtRest => _settled && !RiderAirborne && _riderAngle == 0f;
    internal OlympusEjectedBoatPose Pose { get; private set; }

    internal OlympusWaterspoutEjection(Vector2 deck, Vector2 velocity, float angle, float spin, float depth, int heading)
    {
        _deck = deck;
        _heading = heading;
        _hullVelocity = velocity;
        _hullAngle = angle;
        _hullSpin = spin;
        _depth = depth;
        _riderVelocity = new Vector2(velocity.X * .72f + Main.rand.NextFloat(-.8f, .8f),
            velocity.Y * .80f - Main.rand.NextFloat(1.6f, 2.9f));
        _riderAngle = angle;
        _riderSpin = Math.Clamp(-spin * .66f + Main.rand.NextFloat(-.018f, .018f), -.075f, .075f);
        Pose = new OlympusEjectedBoatPose(deck, angle, angle, depth, heading, false);
    }

    internal void MoveRider(Player rider)
    {
        if (!RiderAirborne) return;
        Fall(ref _riderVelocity, ref _riderSpin);
        rider.velocity = _riderVelocity;
        rider.fallStart = (int)(rider.Bottom.Y / 16f);
    }

    internal void Update(Player rider)
    {
        if (RiderAirborne)
        {
            _riderAngle = MathHelper.WrapAngle(_riderAngle + _riderSpin);
            if (_riderVelocity.Y > 0f &&
                (rider.Bottom.Y >= OlympusDarkSeaWaterDepth.SurfaceWorldY || rider.velocity.Y == 0f))
            {
                RiderAirborne = false;
                _riderSpin *= .42f;
                rider.velocity *= new Vector2(.45f, .32f);
                rider.fallStart = (int)(rider.Bottom.Y / 16f);
            }
        }
        else if (_riderAngle != 0f)
            _riderAngle = RightInWater(_riderAngle, ref _riderSpin);

        if (!_settled)
            UpdateHull();
        _depth = EaseOutDepth(_depth);
        float roll = _hullWet ? _hullAngle + _buoyancy.Pitch + OlympusVoyageBoat.CalmRollAt(_deck.X, 0f) : _hullAngle;
        Pose = new OlympusEjectedBoatPose(_deck, MathHelper.WrapAngle(roll), _riderAngle, _depth, _heading, _settled);
    }

    private void UpdateHull()
    {
        if (_hullWet)
        {
            _hullVelocity.X *= .86f;
            _deck.X += _hullVelocity.X;
            _buoyancy.Update(OlympusStormSea.HullWaterLevels(_deck.X, OlympusStormSea.Phases));
            _deck.Y = OlympusVoyageBoat.CalmDeckWorldY(_deck.X, 0f, null) + _buoyancy.Heave;
            _hullAngle = RightInWater(_hullAngle, ref _hullSpin);
            _settled = _hullAngle == 0f && Math.Abs(_hullVelocity.X) < .11f;
            return;
        }

        Fall(ref _hullVelocity, ref _hullSpin);
        _deck += _hullVelocity;
        _hullAngle = MathHelper.WrapAngle(_hullAngle + _hullSpin);
        if (_hullVelocity.Y <= 0f) return;

        float calm = OlympusVoyageBoat.CalmDeckWorldY(_deck.X, 0f, null);
        Vector3 water = OlympusStormSea.HullWaterLevels(_deck.X, OlympusStormSea.Phases);
        float depth = _deck.Y - calm - water.Y;
        DampenOnWaterContact(_hullAngle, depth, ref _hullSpin);
        if (depth < 0f) return;

        float pitch = MathF.Atan2((water.Z - water.X) * .5f, OlympusHullBuoyancy.ProbeOffset);
        _buoyancy.TouchDown(water, water.Y + Math.Min(depth, 7f), pitch, _hullVelocity.Y);
        _hullAngle = MathHelper.WrapAngle(_hullAngle - pitch - OlympusVoyageBoat.CalmRollAt(_deck.X, 0f));
        _hullSpin *= .44f;
        _hullWet = true;
        OlympusStormSea.HitByBoat(_deck.X, _hullVelocity.X, _hullVelocity.Y, _heading,
            Math.Clamp(_hullVelocity.Y / 13f, .3f, 1f), _hullVelocity.Y >= 11f);
        _hullVelocity.X *= .46f;
    }
}
