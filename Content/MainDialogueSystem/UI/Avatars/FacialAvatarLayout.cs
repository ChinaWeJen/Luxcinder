#nullable enable
using System;
using System.Collections.Generic;

namespace Luxcinder.Content.MainDialogueSystem.UI.Avatars;

public sealed class FacialAvatarPart
{
    public string Texture { get; init; } = "";
    public int X { get; init; }
    public int Y { get; init; }
}

public readonly record struct FacialAvatarRect(int X, int Y, int Width, int Height);
public readonly record struct FacialEyeOffset(int X, int Y);

public sealed class FacialAvatarEye
{
    public FacialAvatarRect WhiteSource { get; init; }
    public FacialAvatarRect IrisSource { get; init; }
    public float CenterX { get; init; }
    public float CenterY { get; init; }
    public int MaxOffsetX { get; init; } = 4;
    public int MaxOffsetY { get; init; } = 2;
}

public sealed class FacialAvatarExpression
{
    public string Eyebrow { get; init; } = "Default";
    public string Mouth { get; init; } = "Default";
    public string? SpeakingMouth { get; init; }
    public string EyePose { get; init; } = "Open";
    public string BlinkProfile { get; init; } = "Default";
    public bool AllowBlink { get; init; } = true;
    public bool FocusGaze { get; init; }
    public bool AllowIdleGaze { get; init; } = true;
}

public sealed class FacialAvatarEyePose
{
    public FacialAvatarPart Mask { get; init; } = new();
    public FacialAvatarPart Eyelash { get; init; } = new();
    public int EyebrowOffsetY { get; init; }
}

public sealed class FacialAvatarBlinkFrame
{
    public string Pose { get; init; } = "Open";
    public float Seconds { get; init; } = 0.04f;
}

public sealed class FacialAvatarBlinkProfile
{
    public bool Enabled { get; init; } = true;
    public float MinimumIntervalSeconds { get; init; } = 2.8f;
    public float MaximumIntervalSeconds { get; init; } = 5.8f;
    public float DoubleBlinkChance { get; init; } = 0.12f;
    public float DoubleBlinkGapSeconds { get; init; } = 0.14f;
    public FacialAvatarBlinkFrame[] Frames { get; init; } = Array.Empty<FacialAvatarBlinkFrame>();

    public void Validate()
    {
        if (!float.IsFinite(MinimumIntervalSeconds) || MinimumIntervalSeconds < 0.2f ||
            !float.IsFinite(MaximumIntervalSeconds) || MaximumIntervalSeconds < MinimumIntervalSeconds ||
            !float.IsFinite(DoubleBlinkChance) || DoubleBlinkChance < 0f || DoubleBlinkChance > 1f ||
            !float.IsFinite(DoubleBlinkGapSeconds) || DoubleBlinkGapSeconds < 0.01f ||
            Frames == null || Frames.Length == 0 || Frames.Length > 128)
            throw new InvalidOperationException("Facial blink timing or probability is invalid.");
        foreach (var frame in Frames)
            if (frame == null || string.IsNullOrWhiteSpace(frame.Pose) ||
                !float.IsFinite(frame.Seconds) || frame.Seconds < 0.01f || frame.Seconds > 10f)
                throw new InvalidOperationException("Facial blink frames require a pose and a duration of 0.01 to 10 seconds.");
    }
}

/// <summary>All placement and gaze distances are in the unscaled portrait's source pixels.</summary>
public sealed class FacialAvatarLayout
{
    public int Width { get; init; } = 184;
    public int Height { get; init; } = 240;
    public int PixelStep { get; init; } = 2;
    public int? GazePixelStep { get; init; }
    internal int GazeStep => GazePixelStep ?? PixelStep;
    public FacialAvatarPart Base { get; init; } = new();
    public FacialAvatarPart EyeWhite { get; init; } = new();
    public FacialAvatarPart Iris { get; init; } = new();
    public FacialAvatarPart Eyelash { get; init; } = new();
    public FacialAvatarPart Foreground { get; init; } = new();
    public Dictionary<string, FacialAvatarPart> Eyebrows { get; init; } = new();
    public Dictionary<string, FacialAvatarPart> Mouths { get; init; } = new();
    public Dictionary<string, FacialAvatarExpression> Expressions { get; init; } = new();
    public Dictionary<string, FacialAvatarEyePose> EyePoses { get; init; } = new();
    public Dictionary<string, FacialAvatarBlinkProfile> Blinks { get; init; } = new();
    public FacialAvatarAttentionSettings Attention { get; init; } = new();
    public FacialAvatarEye[] Eyes { get; init; } = Array.Empty<FacialAvatarEye>();

    public FacialAvatarExpression ResolveExpression(string key) =>
        Expressions.TryGetValue(key ?? "Default", out var expression) ? expression : Expressions["Default"];

    public void Validate()
    {
        Attention.Validate();
        if (Width <= 0 || Height <= 0 || Width > 2048 || Height > 2048 || PixelStep <= 0 || GazeStep <= 0 ||
            Eyes.Length != 2 || !Eyebrows.ContainsKey("Default") || !Mouths.ContainsKey("Default") ||
            !Expressions.ContainsKey("Default"))
            throw new InvalidOperationException("Facial avatar layout requires a valid canvas, two eyes and default parts.");
        foreach (var expression in Expressions.Values)
        {
            if (!Eyebrows.ContainsKey(expression.Eyebrow) || !Mouths.ContainsKey(expression.Mouth) ||
                (expression.SpeakingMouth != null && !Mouths.ContainsKey(expression.SpeakingMouth)) ||
                !HasEyePose(expression.EyePose) || (expression.AllowBlink && Blinks.Count > 0 &&
                !string.IsNullOrEmpty(expression.BlinkProfile) && !Blinks.ContainsKey(expression.BlinkProfile)))
                throw new InvalidOperationException("Facial avatar expression references an unknown part, eye pose or blink profile.");
        }
        if (EyePoses.ContainsKey("Open"))
            throw new InvalidOperationException("Open is the built-in eye pose and cannot be replaced.");
        foreach (var pose in EyePoses.Values)
            if (pose.EyebrowOffsetY % PixelStep != 0 ||
                pose.EyebrowOffsetY < -Height || pose.EyebrowOffsetY > Height)
                throw new InvalidOperationException("Blink eyebrow offsets must stay on the source pixel grid and within the portrait.");
        foreach (var profile in Blinks.Values)
        {
            profile.Validate();
            foreach (var frame in profile.Frames)
                if (!HasEyePose(frame.Pose))
                    throw new InvalidOperationException("Facial blink frame references an unknown eye pose: " + frame.Pose);
        }
        foreach (var eye in Eyes)
            if (eye.MaxOffsetX < 0 || eye.MaxOffsetY < 0 || eye.WhiteSource.Width <= 0 ||
                eye.WhiteSource.Height <= 0 || eye.IrisSource.Width <= 0 || eye.IrisSource.Height <= 0)
                throw new InvalidOperationException("Facial avatar eye regions and movement limits must be valid.");
    }

    public bool HasEyePose(string key) => key == "Open" || EyePoses.ContainsKey(key);
}
