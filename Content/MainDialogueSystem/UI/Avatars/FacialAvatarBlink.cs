#nullable enable
using System;

namespace Luxcinder.Content.MainDialogueSystem.UI.Avatars;

public enum FacialBlinkPhase { Waiting, Blinking, DoubleBlinkGap }

public readonly record struct FacialBlinkSnapshot(FacialBlinkPhase Phase, string Pose, int FrameIndex,
    float SecondsRemaining, bool Paused, float Speed, uint RandomState, int CompletedBlinks);

/// <summary>Deterministic presentation clock, independent of gameplay RNG, gaze and dialogue text timing.</summary>
public sealed class FacialAvatarBlink
{
    private FacialAvatarBlinkProfile? _profile;
    private uint _random;
    private FacialBlinkPhase _phase;
    private int _frame = -1, _completed;
    private float _remaining;
    private bool _doublePending;
    public bool Paused { get; set; }
    public float Speed { get; private set; } = 1f;
    public string Pose => _phase == FacialBlinkPhase.Blinking ? _profile!.Frames[_frame].Pose : "Open";
    public FacialBlinkSnapshot Snapshot => new(_phase, Pose, _frame, _remaining, Paused, Speed, _random, _completed);

    public FacialAvatarBlink(FacialAvatarBlinkProfile? profile, uint seed = 1)
    {
        _random = seed == 0 ? 1u : seed;
        SetProfile(profile);
    }

    public void SetProfile(FacialAvatarBlinkProfile? profile)
    {
        if (ReferenceEquals(_profile, profile)) return;
        profile?.Validate();
        _profile = profile;
        WaitForNextBlink();
    }

    public void Reset(uint? seed = null)
    {
        if (seed.HasValue) _random = seed.Value == 0 ? 1u : seed.Value;
        Paused = false; Speed = 1f; _completed = 0;
        WaitForNextBlink();
    }

    public void SetSpeed(float speed)
    {
        if (!float.IsFinite(speed) || speed < 0.1f || speed > 4f)
            throw new ArgumentOutOfRangeException(nameof(speed), "Blink speed must be between 0.1 and 4.");
        Speed = speed;
    }

    public void Update(float dt, bool active = true)
    {
        if (!active || Paused || _profile == null || !float.IsFinite(dt) || dt <= 0f ||
            (_phase == FacialBlinkPhase.Waiting && !_profile.Enabled))
            return;
        // Avoid a burst of missed blinks after a stalled frame or application suspension.
        float budget = Math.Min(dt, 0.25f) * Speed;
        int transitions = 0;
        while (budget >= _remaining && transitions++ < 256)
        {
            budget -= _remaining;
            Advance();
            if (_phase == FacialBlinkPhase.Waiting && !_profile.Enabled) return;
        }
        _remaining = Math.Max(0f, _remaining - budget);
    }

    public bool Play(bool doubleBlink = false)
    {
        if (_profile == null) return false;
        Paused = false;
        BeginBlink(doubleBlink);
        return true;
    }

    public bool TryPlayGlanceBlink(bool requested)
    {
        if (!requested || _profile?.Enabled != true || Paused || _phase != FacialBlinkPhase.Waiting) return false;
        return Play();
    }

    public bool Step()
    {
        if (_profile == null) return false;
        _doublePending = false;
        if (_phase != FacialBlinkPhase.Blinking) BeginBlink(false);
        else if (_frame + 1 < _profile.Frames.Length)
        { _frame++; _remaining = _profile.Frames[_frame].Seconds; }
        else
        { _completed++; WaitForNextBlink(); }
        Paused = true;
        return true;
    }

    private void Advance()
    {
        if (_phase == FacialBlinkPhase.Waiting)
            BeginBlink(NextRandom() < _profile!.DoubleBlinkChance);
        else if (_phase == FacialBlinkPhase.DoubleBlinkGap)
            BeginBlink(false);
        else if (++_frame < _profile!.Frames.Length)
            _remaining = _profile.Frames[_frame].Seconds;
        else
        {
            _completed++;
            if (_doublePending)
            {
                _doublePending = false; _frame = -1;
                _phase = FacialBlinkPhase.DoubleBlinkGap;
                _remaining = _profile.DoubleBlinkGapSeconds;
            }
            else WaitForNextBlink();
        }
    }

    private void BeginBlink(bool doubleBlink)
    {
        _phase = FacialBlinkPhase.Blinking; _frame = 0; _doublePending = doubleBlink;
        _remaining = _profile!.Frames[0].Seconds;
    }

    private void WaitForNextBlink()
    {
        _phase = FacialBlinkPhase.Waiting; _frame = -1; _doublePending = false;
        _remaining = _profile == null ? 0f : _profile.MinimumIntervalSeconds +
            (_profile.MaximumIntervalSeconds - _profile.MinimumIntervalSeconds) * NextRandom();
    }

    private float NextRandom()
    {
        _random ^= _random << 13; _random ^= _random >> 17; _random ^= _random << 5;
        return (_random >> 8) * (1f / 16777216f);
    }
}
