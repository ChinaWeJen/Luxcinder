using System;

namespace Luxcinder.Content.MainDialogueSystem.UI.Avatars;

/// <summary>Smooth logical gaze, quantized only at its output with hysteresis on the source pixel grid.</summary>
public sealed class FacialAvatarGaze
{
    private readonly FacialAvatarLayout _layout;
    private readonly float[] _x = new float[2], _y = new float[2];
    private readonly FacialEyeOffset[] _offsets = new FacialEyeOffset[2];
    private readonly float[] _moveStartX = new float[2], _moveStartY = new float[2];
    private readonly FacialEyeOffset[] _moveTargets = new FacialEyeOffset[2];
    private bool _hasMoveTarget;
    private float _moveElapsed, _moveDuration;
    public float MoveProgress => !_hasMoveTarget || _moveDuration <= 0f ? 1f : Math.Clamp(_moveElapsed / _moveDuration, 0f, 1f);

    public FacialAvatarGaze(FacialAvatarLayout layout) => _layout = layout;
    public FacialEyeOffset GetOffset(int eye) => _offsets[eye];

    public void Update(float dt, bool following, float pointerX, float pointerY, float response = 18f)
    {
        if (!float.IsFinite(dt) || dt <= 0f || !float.IsFinite(response) || response <= 0f)
            return;
        _hasMoveTarget = false;
        following &= float.IsFinite(pointerX) && float.IsFinite(pointerY);
        for (int i = 0; i < 2; i++)
        {
            var eye = _layout.Eyes[i];
            float targetX = following ? Math.Clamp((pointerX - eye.CenterX) / (_layout.Width * 1.5f), -1f, 1f) * eye.MaxOffsetX : 0f;
            float targetY = following ? Math.Clamp((pointerY - eye.CenterY) / (_layout.Height * 0.25f), -1f, 1f) * eye.MaxOffsetY : 0f;
            ApplyTarget(i, dt, targetX, targetY, following ? response : 6f);
        }
    }

    public void UpdateNormalized(float dt, float horizontal, float vertical, float response = 12f)
    {
        if (!float.IsFinite(dt) || dt <= 0f || !float.IsFinite(response) || response <= 0f) return;
        _hasMoveTarget = false;
        horizontal = float.IsFinite(horizontal) ? Math.Clamp(horizontal, -1f, 1f) : 0f;
        vertical = float.IsFinite(vertical) ? Math.Clamp(vertical, -1f, 1f) : 0f;
        for (int i = 0; i < 2; i++)
            ApplyTarget(i, dt, horizontal * _layout.Eyes[i].MaxOffsetX,
                vertical * _layout.Eyes[i].MaxOffsetY, response);
    }

    public void MoveNormalized(float dt, float horizontal, float vertical, float duration)
    {
        if (!float.IsFinite(dt) || dt <= 0f || !float.IsFinite(duration) || duration <= 0f) return;
        var left = FacialGazeDirections.PixelTarget(_layout.Eyes[0], _layout.PixelStep, horizontal, vertical);
        var right = FacialGazeDirections.PixelTarget(_layout.Eyes[1], _layout.PixelStep, horizontal, vertical);
        bool changed = !_hasMoveTarget || left != _moveTargets[0] || right != _moveTargets[1];
        bool fasterInterruption = _hasMoveTarget && _moveElapsed < _moveDuration &&
            duration < _moveDuration - _moveElapsed;
        if (changed || fasterInterruption)
        {
            _hasMoveTarget = true; _moveElapsed = 0f; _moveDuration = duration;
            _moveTargets[0] = left; _moveTargets[1] = right;
            Array.Copy(_x, _moveStartX, 2); Array.Copy(_y, _moveStartY, 2);
        }
        _moveElapsed = Math.Min(_moveDuration, _moveElapsed + Math.Min(dt, 0.25f));
        float t = MoveProgress;
        // One shared minimum-jerk progress for both axes/eyes; no overshoot or independent-axis drift.
        float ease = t * t * t * (10f + t * (-15f + 6f * t));
        for (int i = 0; i < 2; i++)
        {
            var target = _moveTargets[i];
            _x[i] = _moveStartX[i] + (target.X - _moveStartX[i]) * ease;
            _y[i] = _moveStartY[i] + (target.Y - _moveStartY[i]) * ease;
            _offsets[i] = t >= 1f ? target : new FacialEyeOffset(
                Snap(_x[i], _offsets[i].X, _layout.Eyes[i].MaxOffsetX),
                Snap(_y[i], _offsets[i].Y, _layout.Eyes[i].MaxOffsetY));
        }
    }

    private void ApplyTarget(int index, float dt, float targetX, float targetY, float response)
    {
        var eye = _layout.Eyes[index];
        float blend = 1f - MathF.Exp(-response * dt);
        _x[index] += (targetX - _x[index]) * blend;
        _y[index] += (targetY - _y[index]) * blend;
        if (targetX == 0f && targetY == 0f && MathF.Abs(_x[index]) + MathF.Abs(_y[index]) < 0.001f)
            _x[index] = _y[index] = 0f;
        _offsets[index] = new FacialEyeOffset(Snap(_x[index], _offsets[index].X, eye.MaxOffsetX),
            Snap(_y[index], _offsets[index].Y, eye.MaxOffsetY));
    }

    private int Snap(float value, int previous, int maximum)
    {
        float threshold = _layout.PixelStep * 0.6f;
        if (MathF.Abs(value - previous) <= threshold)
            return previous;
        int limit = maximum / _layout.PixelStep * _layout.PixelStep;
        return Math.Clamp((int)MathF.Round(value / _layout.PixelStep) * _layout.PixelStep, -limit, limit);
    }

    public void Reset()
    {
        Array.Clear(_x); Array.Clear(_y); Array.Clear(_offsets);
        Array.Clear(_moveStartX); Array.Clear(_moveStartY); Array.Clear(_moveTargets);
        _hasMoveTarget = false; _moveElapsed = _moveDuration = 0f;
    }
}
