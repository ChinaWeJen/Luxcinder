using System;

namespace Luxcinder.Content.MainDialogueSystem.UI.Avatars;

public enum FacialGazeDirection { Center, Up, UpRight, Right, DownRight, Down, DownLeft, Left, UpLeft }

public sealed class FacialGazeDirectionWeights
{
    public float Up { get; init; } = 0.65f;
    public float UpRight { get; init; } = 0.9f;
    public float Right { get; init; } = 1.7f;
    public float DownRight { get; init; } = 1.05f;
    public float Down { get; init; } = 1f;
    public float DownLeft { get; init; } = 1.05f;
    public float Left { get; init; } = 1.7f;
    public float UpLeft { get; init; } = 0.9f;

    public float Get(FacialGazeDirection direction) => direction switch
    {
        FacialGazeDirection.Up => Up, FacialGazeDirection.UpRight => UpRight,
        FacialGazeDirection.Right => Right, FacialGazeDirection.DownRight => DownRight,
        FacialGazeDirection.Down => Down, FacialGazeDirection.DownLeft => DownLeft,
        FacialGazeDirection.Left => Left, FacialGazeDirection.UpLeft => UpLeft, _ => 0f,
    };

    public void Validate()
    {
        float total = 0f;
        for (int i = 1; i <= 8; i++)
        {
            float value = Get((FacialGazeDirection)i);
            if (!float.IsFinite(value) || value < 0f)
                throw new InvalidOperationException("Gaze direction weights must be finite and nonnegative.");
            total += value;
        }
        if (!float.IsFinite(total) || total <= 0f)
            throw new InvalidOperationException("At least one gaze direction must have a positive weight.");
    }
}

public static class FacialGazeDirections
{
    public static (float X, float Y) Vector(FacialGazeDirection direction) => direction switch
    {
        FacialGazeDirection.Up => (0f, -1f), FacialGazeDirection.UpRight => (1f, -1f),
        FacialGazeDirection.Right => (1f, 0f), FacialGazeDirection.DownRight => (1f, 1f),
        FacialGazeDirection.Down => (0f, 1f), FacialGazeDirection.DownLeft => (-1f, 1f),
        FacialGazeDirection.Left => (-1f, 0f), FacialGazeDirection.UpLeft => (-1f, -1f), _ => (0f, 0f),
    };

    public static FacialGazeDirection Classify(float x, float y, float deadZone = 0.12f,
        FacialGazeDirection previous = FacialGazeDirection.Center, float hysteresisDegrees = 0f)
    {
        if (!float.IsFinite(x) || !float.IsFinite(y) || x * x + y * y < deadZone * deadZone ||
            (x == 0f && y == 0f)) return FacialGazeDirection.Center;
        float angle = MathF.Atan2(y, x);
        if (previous != FacialGazeDirection.Center && hysteresisDegrees > 0f)
        {
            var vector = Vector(previous);
            float delta = MathF.Abs(MathF.IEEERemainder(angle - MathF.Atan2(vector.Y, vector.X), MathF.PI * 2f));
            if (delta < (22.5f + hysteresisDegrees) * MathF.PI / 180f) return previous;
        }
        int sector = ((int)MathF.Floor(angle / (MathF.PI / 4f) + 0.5f) + 8) % 8;
        return sector switch
        {
            0 => FacialGazeDirection.Right, 1 => FacialGazeDirection.DownRight,
            2 => FacialGazeDirection.Down, 3 => FacialGazeDirection.DownLeft,
            4 => FacialGazeDirection.Left, 5 => FacialGazeDirection.UpLeft,
            6 => FacialGazeDirection.Up, _ => FacialGazeDirection.UpRight,
        };
    }

    public static FacialEyeOffset PixelTarget(FacialAvatarEye eye, int step, float x, float y)
    {
        if (step <= 0) throw new ArgumentOutOfRangeException(nameof(step));
        x = float.IsFinite(x) ? Math.Clamp(x, -1f, 1f) : 0f;
        y = float.IsFinite(y) ? Math.Clamp(y, -1f, 1f) : 0f;
        bool diagonal = x != 0f && y != 0f;
        int common = diagonal ? Math.Min(eye.MaxOffsetX, eye.MaxOffsetY) : 0;
        int Quantize(float value, int maximum)
        {
            int limit = maximum / step * step;
            if (value == 0f || limit == 0) return 0;
            int amount = Math.Clamp((int)MathF.Round(MathF.Abs(value) * limit / step) * step, step, limit);
            return Math.Sign(value) * amount;
        }
        return new(Quantize(x, diagonal ? common : eye.MaxOffsetX),
            Quantize(y, diagonal ? common : eye.MaxOffsetY));
    }
}
