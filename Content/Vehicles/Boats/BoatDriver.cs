using Microsoft.Xna.Framework.Input;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.Vehicles.Boats;

public sealed class BoatDriver : ModPlayer
{
    private const float CruiseAcceleration = .105f;
    private const float BoostAcceleration = .23f;
    private const float BrakeAcceleration = .22f;
    private const float CoastingDrag = .994f;
    private const float SeaCurrentStrength = .005f;
    private const float CruiseSpeed = 7.2f;
    internal const float BoostSpeed = 13f;

    private float _speed;
    private float _impactDrag;
    private float _boost;
    private bool _boosting;
    private bool _braking;

    internal int Steering { get; private set; }
    internal float Thrust { get; private set; }
    internal bool DrawMountedHull { get; private set; } = true;
    internal Color HullColor { get; private set; } = Color.White;
    internal float LanternIntensity { get; private set; }
    internal float Roll { get; private set; }
    internal float RiderRoll { get; private set; }
    internal bool Mounted => Player.mount.Active && Player.mount.Type == BoatMount.Instance.Type;

    internal void Board()
    {
        if (Mounted) return;
        Player.RemoveAllGrapplingHooks();
        Player.gravDir = 1f;
        Player.mount.SetMount(BoatMount.Instance.Type, Player);
    }

    internal void LeaveBoat()
    {
        if (Mounted)
            Player.mount.Dismount(Player);
        ResetMotion();
        SetHullPose(true, Color.White, 0f);
    }

    internal void ResetMotion()
    {
        _speed = 0f;
        _impactDrag = 0f;
        _boost = Thrust = 0f;
        Steering = 0;
        _boosting = _braking = false;
    }

    internal void ReadControls()
    {
        Steering = (Player.controlRight ? 1 : 0) - (Player.controlLeft ? 1 : 0);
        _braking = Player.controlDown;
        _boosting = Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift);
        Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown =
            Player.controlJump = Player.controlHook = Player.controlMount = false;
    }

    internal void Drive(float windSpeedMultiplier, float speedLimit, bool allowBrake, bool airborne,
        float steeringAuthority)
    {
        bool braking = allowBrake && _braking;
        _boost = MathHelper.Lerp(_boost, _boosting && !braking ? 1f : 0f, .12f);
        float throttle = airborne || braking || Steering == 0 ? 0f : MathHelper.Lerp(.40f, 1f, _boost);
        Thrust = MathHelper.Lerp(Thrust, throttle * steeringAuthority, .20f);

        if (airborne)
            _speed *= .998f;
        else if (braking)
            _speed *= MathHelper.Lerp(CoastingDrag, .91f, steeringAuthority);
        else if (Steering == 0)
        {
            float current = MathF.Sin(Main.GlobalTimeWrappedHourly * .31f + Player.Center.X * .0013f) * SeaCurrentStrength;
            _speed = (_speed + current) * CoastingDrag;
        }
        else
        {
            bool reversing = _speed * Steering < 0f;
            float acceleration = reversing ? BrakeAcceleration : MathHelper.Lerp(CruiseAcceleration, BoostAcceleration, _boost);
            float maximumSpeed = MathHelper.Lerp(CruiseSpeed, BoostSpeed, _boost) * windSpeedMultiplier;
            float forward = _speed * Steering;
            _speed = Steering * (forward > maximumSpeed
                ? Math.Max(forward - .30f * steeringAuthority, maximumSpeed)
                : Math.Min(forward + acceleration * steeringAuthority, maximumSpeed));
        }

        _speed *= 1f - _impactDrag * .30f;
        _impactDrag *= .70f;
        _speed = Math.Clamp(_speed, -speedLimit, speedLimit);
        Player.velocity.X = _speed;
        if (Math.Abs(_speed) > .2f)
            Player.direction = Math.Sign(_speed);
    }

    internal void Stop()
    {
        ResetMotion();
        Player.velocity.X = 0f;
    }

    internal void ApplyForce(float force) => _speed = Math.Clamp(_speed + force, -BoostSpeed, BoostSpeed);

    internal void CarryMomentum(float speed)
    {
        _speed = speed;
        Thrust *= .80f;
    }

    internal void ApplyDrag(float multiplier) => _speed *= multiplier;

    internal void ApplyWaterDrag(float drag) => _impactDrag = Math.Max(_impactDrag, drag);

    internal void PlaceRiderOnDeck(float deckY)
    {
        Player.position.Y = deckY - Player.height;
        Player.velocity.Y = 0f;
        Player.fallStart = (int)(deckY / 16f);
    }

    internal void SetHullPose(bool visible, Color color, float roll, float lanternIntensity = 0f,
        float riderRoll = 0f)
    {
        DrawMountedHull = visible;
        HullColor = color;
        LanternIntensity = lanternIntensity;
        Roll = roll;
        RiderRoll = riderRoll;
    }

    public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
    {
        if (!Mounted || RiderRoll == 0f) return;
        // Put the riding pose's pivot on the same deck point as the hull sprite.
        drawInfo.rotation = RiderRoll;
        drawInfo.rotationOrigin = new Vector2(Player.width * .5f, Player.height);
    }
}
