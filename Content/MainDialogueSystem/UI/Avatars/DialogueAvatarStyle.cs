#nullable enable
using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.MainDialogueSystem.UI.Avatars;

public readonly struct DialogueAvatarStyle : IEquatable<DialogueAvatarStyle>
{
    public readonly string? OuterFrameTexturePath;

    public readonly string IdleSpriteSheetTexturePath;
    public readonly string? SpeakingSpriteSheetTexturePath;
    public readonly string? FacialLayoutPath;
    public readonly string FacialExpression;

    public readonly int FrameWidth;
    public readonly int FrameHeight;
    public readonly int SpriteSheetColumns;
    public readonly int FrameCount;

    public readonly int IdleFrameTime;
    public readonly int SpeakingFrameTime;

    public readonly Vector2 GroupOffsetPixels;
    public readonly Vector2 OuterFrameOffsetPixels;

    public readonly float AvatarScale;
    public readonly Vector2 AvatarOffsetPixels;

    public bool HasOuterFrame => !string.IsNullOrWhiteSpace(OuterFrameTexturePath);
    public bool HasSpeakingSheet => !string.IsNullOrWhiteSpace(SpeakingSpriteSheetTexturePath);

    public DialogueAvatarStyle(
        string idleSpriteSheetTexturePath,
        string? speakingSpriteSheetTexturePath = null,
        string? outerFrameTexturePath = null,
        int frameWidth = 128,
        int frameHeight = 128,
        int spriteSheetColumns = 0,
        int frameCount = 0,
        int idleFrameTime = 8,
        int speakingFrameTime = 7,
        Vector2? groupOffsetPixels = null,
        Vector2? outerFrameOffsetPixels = null,
        float avatarScale = 1f,
        Vector2? avatarOffsetPixels = null,
        string? facialLayoutPath = null,
        string facialExpression = "Default")
    {
        if (string.IsNullOrWhiteSpace(idleSpriteSheetTexturePath))
            throw new ArgumentException("Idle spritesheet path is required.", nameof(idleSpriteSheetTexturePath));

        IdleSpriteSheetTexturePath = idleSpriteSheetTexturePath;
        SpeakingSpriteSheetTexturePath = speakingSpriteSheetTexturePath;
        OuterFrameTexturePath = outerFrameTexturePath;
        FacialLayoutPath = facialLayoutPath;
        FacialExpression = facialExpression;

        FrameWidth = Math.Max(1, frameWidth);
        FrameHeight = Math.Max(1, frameHeight);
        SpriteSheetColumns = Math.Max(0, spriteSheetColumns);
        FrameCount = Math.Max(0, frameCount);

        IdleFrameTime = Math.Max(1, idleFrameTime);
        SpeakingFrameTime = Math.Max(1, speakingFrameTime);

        GroupOffsetPixels = groupOffsetPixels ?? Vector2.Zero;
        OuterFrameOffsetPixels = outerFrameOffsetPixels ?? Vector2.Zero;

        AvatarScale = Math.Max(0.001f, avatarScale);
        AvatarOffsetPixels = avatarOffsetPixels ?? Vector2.Zero;
    }

    public bool Equals(DialogueAvatarStyle other)
    {
        return string.Equals(OuterFrameTexturePath, other.OuterFrameTexturePath, StringComparison.Ordinal) &&
               string.Equals(IdleSpriteSheetTexturePath, other.IdleSpriteSheetTexturePath, StringComparison.Ordinal) &&
               string.Equals(SpeakingSpriteSheetTexturePath, other.SpeakingSpriteSheetTexturePath, StringComparison.Ordinal) &&
               string.Equals(FacialLayoutPath, other.FacialLayoutPath, StringComparison.Ordinal) &&
               string.Equals(FacialExpression, other.FacialExpression, StringComparison.Ordinal) &&
               FrameWidth == other.FrameWidth &&
               FrameHeight == other.FrameHeight &&
               SpriteSheetColumns == other.SpriteSheetColumns &&
               FrameCount == other.FrameCount &&
               IdleFrameTime == other.IdleFrameTime &&
               SpeakingFrameTime == other.SpeakingFrameTime &&
               GroupOffsetPixels.Equals(other.GroupOffsetPixels) &&
               OuterFrameOffsetPixels.Equals(other.OuterFrameOffsetPixels) &&
               AvatarScale.Equals(other.AvatarScale) &&
               AvatarOffsetPixels.Equals(other.AvatarOffsetPixels);
    }

    public override bool Equals(object? obj) => obj is DialogueAvatarStyle other && Equals(other);

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(OuterFrameTexturePath, StringComparer.Ordinal);
        hc.Add(IdleSpriteSheetTexturePath, StringComparer.Ordinal);
        hc.Add(SpeakingSpriteSheetTexturePath, StringComparer.Ordinal);
        hc.Add(FacialLayoutPath, StringComparer.Ordinal);
        hc.Add(FacialExpression, StringComparer.Ordinal);
        hc.Add(FrameWidth);
        hc.Add(FrameHeight);
        hc.Add(SpriteSheetColumns);
        hc.Add(FrameCount);
        hc.Add(IdleFrameTime);
        hc.Add(SpeakingFrameTime);
        hc.Add(GroupOffsetPixels);
        hc.Add(OuterFrameOffsetPixels);
        hc.Add(AvatarScale);
        hc.Add(AvatarOffsetPixels);
        return hc.ToHashCode();
    }
}
