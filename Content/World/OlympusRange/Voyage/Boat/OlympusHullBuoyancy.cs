using Luxcinder.Content.Vehicles.Boats;

namespace Luxcinder.Content.World.OlympusRange;

internal struct OlympusHullBuoyancy
{
    internal const float ProbeOffset = 104f;
    private const float Draft = BoatMount.Draft;
    private const float Stiffness = .018f;
    private const float WaterDamping = .21f;
    private const float MaxSurfaceSpeed = 4.5f;
    private static readonly Vector3 HullWeights = new(.32f, .36f, .32f);

    private Vector3 _lastWater;
    private Vector2 _velocity;
    private float _trim;
    private bool _initialized;

    internal float Heave { get; private set; }
    internal float Pitch => MathF.Atan2(_trim, ProbeOffset);
    internal float VerticalSpeed => _velocity.X;

    internal Vector3 ImmersionAt(Vector3 water) =>
        new Vector3(Heave - _trim, Heave, Heave + _trim) - water + new Vector3(Draft);

    internal void Update(Vector3 water)
    {
        if (!_initialized)
        {
            Heave = Vector3.Dot(water, HullWeights);
            _trim = (water.Z - water.X) * .5f;
            _lastWater = water;
            _initialized = true;
            return;
        }

        Vector3 hullVelocity = new(_velocity.X - _velocity.Y, _velocity.X, _velocity.X + _velocity.Y);
        Vector3 immersion = ImmersionAt(water);
        Vector3 waterVelocity = Vector3.Clamp(water - _lastWater, new Vector3(-MaxSurfaceSpeed), new Vector3(MaxSurfaceSpeed));
        Vector3 wet = Vector3.Clamp(immersion / Draft, Vector3.Zero, Vector3.One);
        // Immersion supplies buoyancy at each probe; drag depends on its speed relative to the passing water.
        Vector3 lift = Vector3.Max(Vector3.Zero, immersion * Stiffness + (hullVelocity - waterVelocity) * WaterDamping * wet);
        _velocity.X = Math.Clamp(_velocity.X + Draft * Stiffness - Vector3.Dot(lift, HullWeights), -5f, 5f);
        _velocity.Y = Math.Clamp((_velocity.Y + (lift.X - lift.Z) * .46f) * .98f, -3f, 3f);
        Heave += _velocity.X;
        _trim += _velocity.Y;
        _lastWater = water;
    }

    internal void TouchDown(Vector3 water, float heave, float pitch, float verticalSpeed)
    {
        _lastWater = water;
        _initialized = true;
        Heave = heave;
        _trim = MathF.Tan(pitch) * ProbeOffset;
        _velocity = new Vector2(Math.Clamp(verticalSpeed * .4f, 0f, 3f), 0f);
    }
}
