#nullable enable
using System;

namespace Luxcinder.Content.MainDialogueSystem.UI.Avatars;

public sealed class FacialAvatarAttentionSettings
{
    public bool Enabled { get; init; }
    public float IdleDelaySeconds { get; init; } = 1.2f;
    public float MouseAttentionSeconds { get; init; } = 0.9f;
    public float MinimumLookSeconds { get; init; } = 0.8f;
    public float MaximumLookSeconds { get; init; } = 1.8f;
    public float MinimumRestSeconds { get; init; } = 2.2f;
    public float MaximumRestSeconds { get; init; } = 4.8f;
    public float MinimumGazeAmount { get; init; } = 0.55f;
    public float MaximumGazeAmount { get; init; } = 1f;
    public float MinimumMoveSeconds { get; init; } = 0.12f;
    public float MaximumMoveSeconds { get; init; } = 0.22f;
    public float MinimumReturnSeconds { get; init; } = 0.16f;
    public float MaximumReturnSeconds { get; init; } = 0.26f;
    public float FocusMoveSeconds { get; init; } = 0.16f;
    public float MouseMoveSeconds { get; init; } = 0.18f;
    public float MouseDeadZone { get; init; } = 0.12f;
    public float MouseDirectionHysteresisDegrees { get; init; } = 8f;
    public float RecentDirectionPenalty { get; init; } = 0.15f;
    public float ShortFixationChance { get; init; } = 0.12f;
    public float LongFixationChance { get; init; } = 0.08f;
    public float BlinkWithGlanceChance { get; init; } = 0.16f;
    public float BlinkGlanceMinimumAmount { get; init; } = 0.85f;
    public float MouseResponse { get; init; } = 14f;
    public FacialGazeDirectionWeights DirectionWeights { get; init; } = new();

    public void Validate()
    {
        static bool AtLeast(float value, float minimum) => float.IsFinite(value) && value >= minimum;
        static bool Probability(float value) => float.IsFinite(value) && value >= 0f && value <= 1f;
        if (!AtLeast(IdleDelaySeconds, 0f) || !AtLeast(MouseAttentionSeconds, 0f) ||
            !AtLeast(MinimumLookSeconds, 0.1f) || !AtLeast(MaximumLookSeconds, MinimumLookSeconds) ||
            !AtLeast(MinimumRestSeconds, 0.2f) || !AtLeast(MaximumRestSeconds, MinimumRestSeconds) ||
            !AtLeast(MinimumGazeAmount, 0.01f) || !AtLeast(MaximumGazeAmount, MinimumGazeAmount) ||
            MaximumGazeAmount > 1f || !AtLeast(MinimumMoveSeconds, 0.04f) ||
            !AtLeast(MaximumMoveSeconds, MinimumMoveSeconds) || !AtLeast(MinimumReturnSeconds, 0.04f) ||
            !AtLeast(MaximumReturnSeconds, MinimumReturnSeconds) || !AtLeast(FocusMoveSeconds, 0.04f) ||
            !AtLeast(MouseMoveSeconds, 0.04f) || !Probability(MouseDeadZone) ||
            !AtLeast(MouseDirectionHysteresisDegrees, 0f) || MouseDirectionHysteresisDegrees > 20f ||
            !AtLeast(RecentDirectionPenalty, 0.01f) || RecentDirectionPenalty > 1f ||
            !Probability(ShortFixationChance) || !Probability(LongFixationChance) ||
            ShortFixationChance + LongFixationChance > 1f || !Probability(BlinkWithGlanceChance) ||
            !Probability(BlinkGlanceMinimumAmount) || !AtLeast(MouseResponse, 0.1f) || DirectionWeights == null)
            throw new InvalidOperationException("Facial attention timing, gaze amplitude or probability is invalid.");
        DirectionWeights.Validate();
    }
}

public enum FacialAttentionMode { Neutral, Inactive, Focused, MouseTracking, IdleDelay, Moving, Fixating, Returning, Resting }
public enum FacialAttentionDebugMode { Auto, Focus, Idle, Up, UpRight, Right, DownRight, Down, DownLeft, Left, UpLeft }
public readonly record struct FacialAttentionSnapshot(FacialAttentionMode Mode, FacialGazeDirection Direction,
    float TargetX, float TargetY, float MoveDurationSeconds, float SecondsRemaining, float MouseInterestSeconds,
    uint RandomState, int CompletedCycles, int GlanceId, FacialAttentionDebugMode DebugMode);

/// <summary>Chooses one eight-way fixation per idle cycle, with explicit move, hold, return and rest phases.</summary>
public sealed class FacialAvatarAttention
{
    private readonly FacialAvatarAttentionSettings _settings;
    private readonly bool[] _supported = new bool[9];
    private uint _random;
    private int _completed, _glanceId;
    private float _remaining, _mouseInterest, _pointerLock;
    private bool _idleStarted, _wasPointerInside, _blinkRequested;
    private FacialGazeDirection _lastDirection, _olderDirection;
    private FacialAttentionDebugMode _debugMode;
    public FacialAttentionDebugMode DebugMode
    {
        get => _debugMode;
        set
        {
            if (_debugMode == value) return;
            _debugMode = value; _idleStarted = false; _pointerLock = 0f; _blinkRequested = false;
        }
    }
    public FacialAttentionMode Mode { get; private set; } = FacialAttentionMode.Neutral;
    public FacialGazeDirection Direction { get; private set; }
    public float TargetX { get; private set; }
    public float TargetY { get; private set; }
    public float MoveDurationSeconds { get; private set; }
    public FacialAttentionSnapshot Snapshot => new(Mode, Direction, TargetX, TargetY, MoveDurationSeconds,
        _remaining, _mouseInterest, _random, _completed, _glanceId, DebugMode);

    public FacialAvatarAttention(FacialAvatarAttentionSettings settings, uint seed = 1, FacialAvatarLayout? layout = null)
    {
        settings.Validate();
        _settings = settings;
        _random = seed == 0 ? 1u : seed;
        MoveDurationSeconds = settings.FocusMoveSeconds;
        for (int i = 1; i <= 8; i++)
        {
            _supported[i] = true;
            if (layout == null) continue;
            var vector = FacialGazeDirections.Vector((FacialGazeDirection)i);
            foreach (var eye in layout.Eyes)
            {
                var target = FacialGazeDirections.PixelTarget(eye, layout.PixelStep, vector.X, vector.Y);
                if ((vector.X != 0f && target.X == 0) || (vector.Y != 0f && target.Y == 0))
                    _supported[i] = false;
            }
        }
    }

    public void Reset(uint? seed = null)
    {
        if (seed.HasValue) _random = seed.Value == 0 ? 1u : seed.Value;
        _completed = _glanceId = 0; _remaining = _mouseInterest = _pointerLock = 0f;
        _idleStarted = _wasPointerInside = _blinkRequested = false;
        _lastDirection = _olderDirection = FacialGazeDirection.Center;
        _debugMode = FacialAttentionDebugMode.Auto;
        SetTarget(FacialAttentionMode.Neutral, FacialGazeDirection.Center, 0f, _settings.FocusMoveSeconds);
    }

    public bool ConsumeBlinkRequest()
    {
        bool requested = _blinkRequested; _blinkRequested = false;
        return requested;
    }

    public void Update(float dt, bool speaking, bool pointerInside, bool pointerMoved,
        bool active = true, bool allowIdle = true, float pointerX = 0f, float pointerY = 0f)
    {
        if (!float.IsFinite(dt) || dt <= 0f) return;
        float elapsed = Math.Min(dt, 0.25f);
        bool entered = pointerInside && !_wasPointerInside;
        _wasPointerInside = pointerInside;
        _pointerLock = Math.Max(0f, _pointerLock - elapsed);
        _mouseInterest = pointerInside ? Math.Max(0f, _mouseInterest - elapsed) : 0f;
        if (pointerInside && (entered || pointerMoved)) _mouseInterest = _settings.MouseAttentionSeconds;
        if (!active)
        {
            _wasPointerInside = false; _mouseInterest = 0f;
            SetNonIdle(FacialAttentionMode.Inactive);
            return;
        }
        if (DebugMode == FacialAttentionDebugMode.Focus)
        { SetNonIdle(FacialAttentionMode.Focused); return; }
        FacialGazeDirection forced = DebugMode switch
        {
            FacialAttentionDebugMode.Up => FacialGazeDirection.Up, FacialAttentionDebugMode.UpRight => FacialGazeDirection.UpRight,
            FacialAttentionDebugMode.Right => FacialGazeDirection.Right, FacialAttentionDebugMode.DownRight => FacialGazeDirection.DownRight,
            FacialAttentionDebugMode.Down => FacialGazeDirection.Down, FacialAttentionDebugMode.DownLeft => FacialGazeDirection.DownLeft,
            FacialAttentionDebugMode.Left => FacialGazeDirection.Left, FacialAttentionDebugMode.UpLeft => FacialGazeDirection.UpLeft,
            _ => FacialGazeDirection.Center,
        };
        if (forced != FacialGazeDirection.Center)
        {
            _idleStarted = false; _remaining = _mouseInterest = 0f; _blinkRequested = false;
            SetTarget(FacialAttentionMode.Fixating, _supported[(int)forced] ? forced : FacialGazeDirection.Center,
                1f, _settings.FocusMoveSeconds);
            return;
        }
        if (DebugMode != FacialAttentionDebugMode.Idle)
        {
            if (!_settings.Enabled)
            { SetNonIdle(pointerInside ? FacialAttentionMode.MouseTracking : FacialAttentionMode.Neutral); return; }
            if (speaking)
            { _mouseInterest = 0f; SetNonIdle(FacialAttentionMode.Focused); return; }
            // Finish a selected move/return before pointer activity can request another direction.
            if (pointerInside && _mouseInterest > 0f &&
                !(_idleStarted && (Mode is FacialAttentionMode.Moving or FacialAttentionMode.Returning)))
            {
                if (Mode != FacialAttentionMode.MouseTracking || (pointerMoved && _pointerLock <= 0f))
                {
                    var direction = FacialGazeDirections.Classify(pointerX, pointerY, _settings.MouseDeadZone,
                        Mode == FacialAttentionMode.MouseTracking ? Direction : FacialGazeDirection.Center,
                        _settings.MouseDirectionHysteresisDegrees);
                    if (Mode != FacialAttentionMode.MouseTracking || direction != Direction)
                    {
                        if (direction != FacialGazeDirection.Center && !_supported[(int)direction])
                            direction = FacialGazeDirection.Center;
                        float amount = Math.Clamp(Math.Max(Math.Abs(pointerX), Math.Abs(pointerY)),
                            _settings.MinimumGazeAmount, _settings.MaximumGazeAmount);
                        if (!float.IsFinite(amount)) amount = _settings.MinimumGazeAmount;
                        SetTarget(FacialAttentionMode.MouseTracking, direction, amount, _settings.MouseMoveSeconds);
                        _pointerLock = _settings.MouseMoveSeconds;
                    }
                }
                _idleStarted = false; _remaining = 0f; _blinkRequested = false;
                return;
            }
            if (!allowIdle) { SetNonIdle(FacialAttentionMode.Neutral); return; }
        }
        if (!_idleStarted)
        {
            _idleStarted = true; _remaining = _settings.IdleDelaySeconds;
            SetTarget(FacialAttentionMode.IdleDelay, FacialGazeDirection.Center, 0f, ReturnDuration);
        }
        float budget = elapsed;
        while (budget >= _remaining)
        { budget -= _remaining; AdvanceIdle(); }
        _remaining -= budget;
    }

    private float ReturnDuration => (_settings.MinimumReturnSeconds + _settings.MaximumReturnSeconds) * 0.5f;

    private void SetNonIdle(FacialAttentionMode mode)
    {
        _idleStarted = false; _remaining = _pointerLock = 0f; _blinkRequested = false;
        SetTarget(mode, FacialGazeDirection.Center, 0f,
            mode == FacialAttentionMode.Focused ? _settings.FocusMoveSeconds : ReturnDuration);
    }

    private void SetTarget(FacialAttentionMode mode, FacialGazeDirection direction, float amount, float duration)
    {
        Mode = mode; Direction = direction;
        var vector = FacialGazeDirections.Vector(direction);
        TargetX = vector.X * amount; TargetY = vector.Y * amount;
        MoveDurationSeconds = duration;
    }

    private void AdvanceIdle()
    {
        if (Mode is FacialAttentionMode.IdleDelay or FacialAttentionMode.Resting)
        {
            var direction = ChooseDirection();
            if (direction == FacialGazeDirection.Center)
            { BeginRest(); return; }
            float amplitudeRoll = NextRandom();
            float amount = _settings.MinimumGazeAmount + (_settings.MaximumGazeAmount - _settings.MinimumGazeAmount) *
                amplitudeRoll * amplitudeRoll * amplitudeRoll;
            float fraction = _settings.MaximumGazeAmount == _settings.MinimumGazeAmount ? 0.5f :
                (amount - _settings.MinimumGazeAmount) / (_settings.MaximumGazeAmount - _settings.MinimumGazeAmount);
            float duration = _settings.MinimumMoveSeconds +
                (_settings.MaximumMoveSeconds - _settings.MinimumMoveSeconds) * fraction;
            SetTarget(FacialAttentionMode.Moving, direction, amount, duration);
            _remaining = duration; _glanceId++;
            _olderDirection = _lastDirection; _lastDirection = direction;
            _blinkRequested = amount >= _settings.BlinkGlanceMinimumAmount &&
                NextRandom() < _settings.BlinkWithGlanceChance;
        }
        else if (Mode == FacialAttentionMode.Moving)
        {
            Mode = FacialAttentionMode.Fixating;
            _remaining = Between(_settings.MinimumLookSeconds, _settings.MaximumLookSeconds);
            float variation = NextRandom();
            if (variation < _settings.ShortFixationChance) _remaining *= 0.65f;
            else if (variation > 1f - _settings.LongFixationChance) _remaining *= 1.35f;
        }
        else if (Mode == FacialAttentionMode.Fixating)
        {
            float duration = Between(_settings.MinimumReturnSeconds, _settings.MaximumReturnSeconds);
            SetTarget(FacialAttentionMode.Returning, FacialGazeDirection.Center, 0f, duration);
            _remaining = duration;
        }
        else
        { _completed++; BeginRest(); }
    }

    private void BeginRest()
    {
        SetTarget(FacialAttentionMode.Resting, FacialGazeDirection.Center, 0f, ReturnDuration);
        _remaining = Between(_settings.MinimumRestSeconds, _settings.MaximumRestSeconds);
    }

    private FacialGazeDirection ChooseDirection()
    {
        float Weight(int i)
        {
            if (!_supported[i]) return 0f;
            var direction = (FacialGazeDirection)i;
            float weight = _settings.DirectionWeights.Get(direction);
            if (direction == _lastDirection) weight *= _settings.RecentDirectionPenalty;
            if (direction == _olderDirection) weight *= MathF.Sqrt(_settings.RecentDirectionPenalty);
            return weight;
        }
        float total = 0f;
        for (int i = 1; i <= 8; i++) total += Weight(i);
        if (total <= 0f) return FacialGazeDirection.Center;
        float roll = NextRandom() * total;
        var fallback = FacialGazeDirection.Center;
        for (int i = 1; i <= 8; i++)
        {
            float weight = Weight(i);
            if (weight <= 0f) continue;
            fallback = (FacialGazeDirection)i;
            if (roll < weight) return fallback;
            roll -= weight;
        }
        return fallback;
    }

    private float Between(float minimum, float maximum) => minimum + (maximum - minimum) * NextRandom();
    private float NextRandom()
    {
        _random ^= _random << 13; _random ^= _random >> 17; _random ^= _random << 5;
        return (_random >> 8) * (1f / 16777216f);
    }
}
