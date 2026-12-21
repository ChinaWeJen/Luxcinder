using Microsoft.Xna.Framework.Input;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.Vehicles.Boats;

public sealed class BoatDriver : ModPlayer
{
    private const float CruiseAcceleration = .105f;
    private const float ExtraBoostAcceleration = .10f;
    private const float DriveBuildRate = 1f / 180f;
    private const float DriveReleaseRate = 1f / 45f;
    private const float BoostBuildRate = 1f / 300f;
    private const float BoostReleaseRate = 1f / 32f;
    private const float RudderResponse = .26f;
    private const float CoastingStopDrag = .008f;
    private const float CoastingLinearDrag = .003f;
    private const float CoastingQuadraticDrag = .005f / BoostSpeed;
    internal const float CruiseSpeed = 7.2f;
    internal const float BoostSpeed = 20f;

    internal static float BoostSpeedFraction(float speed) =>
        Math.Clamp((MathF.Abs(speed) - CruiseSpeed) / (BoostSpeed - CruiseSpeed), 0f, 1f);

    internal static float PlaningAt(float speed) => MathHelper.SmoothStep(0f, 1f, BoostSpeedFraction(speed));

    internal static float RunningTrimAt(float speed) =>
        -Math.Clamp(speed * .0035f, -.04f, .04f) - Math.Sign(speed) * .105f * PlaningAt(speed);

    internal static float RunningLiftAt(float speed) => Math.Min(MathF.Abs(speed) * .09f, 1.2f) + .6f * PlaningAt(speed);

    private float _speed;
    private float _impactDrag;
    private float _boost;
    private float _drive;
    private float _rudder;
    private bool _boosting;
    private bool _braking;

    internal int Steering { get; private set; }
    internal float Thrust { get; private set; }
    internal bool DrawMountedHull { get; private set; } = true;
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
        SetHullPose(true, 0f);
    }

    internal void ResetMotion()
    {
        _speed = 0f;
        _impactDrag = 0f;
        _boost = _drive = _rudder = Thrust = 0f;
        Steering = 0;
        _boosting = _braking = false;
    }

    internal void ResumeMotion(float speed, float thrust)
    {
        _speed = Math.Clamp(speed, -BoostSpeed, BoostSpeed);
        float boostPower = BoostSpeedFraction(_speed);
        // Invert the throttle curve so a world transfer preserves the current equilibrium speed.
        _boost = .5f - MathF.Sin(MathF.Asin(1f - 2f * boostPower) / 3f);
        _drive = Math.Min(MathF.Abs(_speed) / CruiseSpeed, 1f);
        _rudder = Math.Sign(_speed);
        Thrust = Math.Clamp(thrust, 0f, 1f);
    }

    internal void ReadControls()
    {
        Steering = (Player.controlRight ? 1 : 0) - (Player.controlLeft ? 1 : 0);
        _braking = Player.controlDown;
        _boosting = Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift);
        Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown =
            Player.controlJump = Player.controlHook = false;
    }

    internal void Drive(float windSpeedMultiplier, float speedLimit, bool allowBrake, bool airborne,
        float steeringAuthority)
    {
        bool braking = allowBrake && _braking;
        bool steering = !airborne && !braking && Steering != 0;
        _rudder = MathHelper.Lerp(_rudder, steering ? Steering : 0f, RudderResponse);
        float driveAuthority = steering ? Math.Max(0f, _rudder * Steering) * steeringAuthority : 0f;
        float forward = _speed * Steering;
        bool reversing = forward < 0f;
        bool underPower = !reversing && driveAuthority > 0f;
        if (!airborne)
            _drive = underPower ? Math.Min(_drive + DriveBuildRate, 1f) : Math.Max(_drive - DriveReleaseRate, 0f);
        float drivePower = MathHelper.SmoothStep(.18f, 1f, _drive);
        if (_boosting && underPower)
            _boost = Math.Min(_boost + BoostBuildRate, 1f);
        else if (steering || braking || airborne)
            _boost = Math.Max(_boost - BoostReleaseRate, 0f);
        float boostPower = MathHelper.SmoothStep(0f, 1f, _boost);
        float throttle = reversing ? .30f : MathHelper.Lerp(.40f, 1f, boostPower) * drivePower;
        Thrust = MathHelper.Lerp(Thrust, throttle * driveAuthority, .20f);

        if (airborne)
            _speed *= .998f;
        else if (braking)
            _speed *= MathHelper.Lerp(.994f, .91f, steeringAuthority);
        else if (steering && reversing)
        {
            // Ease the braking as the hull slows, then start driving in the new direction from rest.
            float brake = MathHelper.Lerp(.15f, .37f, Math.Clamp(-forward / BoostSpeed, 0f, 1f));
            _speed = Steering * Math.Min(forward + brake * driveAuthority, 0f);
        }
        else if (steering)
        {
            float equilibrium = MathHelper.Lerp(CruiseSpeed, BoostSpeed, boostPower) * windSpeedMultiplier;
            // Propulsion builds under sustained input while water resistance rises with speed.
            float speedRatio = forward / equilibrium;
            float effort = Math.Clamp(3.2f * (1f - speedRatio * speedRatio), -.85f, drivePower);
            float acceleration = CruiseAcceleration + ExtraBoostAcceleration * boostPower;
            forward = Math.Max(0f, forward + acceleration * effort * driveAuthority);
            if (driveAuthority > 0f && Math.Abs(forward - equilibrium) < .01f)
                forward = equilibrium;
            _speed = Steering * forward;
        }
        else
        {
            float speed = MathF.Abs(_speed);
            float drag = CoastingStopDrag + speed * (CoastingLinearDrag + speed * CoastingQuadraticDrag);
            _speed = MathF.CopySign(Math.Max(0f, speed - drag), _speed);
        }

        _speed *= 1f - _impactDrag * .30f;
        _impactDrag *= .70f;
        _speed = Math.Clamp(_speed, -speedLimit, speedLimit);
        Player.velocity.X = _speed;
        if (Math.Abs(_speed) > .30f)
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

    internal void SetHullPose(bool visible, float roll, float lanternIntensity = 0f,
        float riderRoll = 0f)
    {
        DrawMountedHull = visible;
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
