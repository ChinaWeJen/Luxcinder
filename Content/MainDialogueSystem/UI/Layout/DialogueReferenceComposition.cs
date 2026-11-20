using System;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public readonly record struct DialogueCompositionRect(float X, float Y, float Width, float Height)
{
    public float Right => X + Width;
    public float Bottom => Y + Height;
}

/// <summary>A reference canvas whose elements retain their relative positions and silhouettes.</summary>
public sealed class DialogueReferenceComposition
{
    public const float PreferredScreenWidth = 0.66f;
    public const float MaximumScreenWidth = 0.90f;
    public const float ScreenCenterX = 0.4925f;
    public const float ScreenCenterY = 0.763f;
    public const float MaximumPanelExtensionRatio = 0.30f;
    public const int PanelStretchEndCapPixels = 280;
    public float Width { get; init; }
    public float Height { get; init; }
    public DialogueCompositionRect Panel { get; init; }
    public DialogueCompositionRect Portrait { get; init; }
    public DialogueCompositionRect AvatarFrame { get; init; }
    public string AvatarFrameTexturePath { get; init; } = "";
    public DialogueCompositionRect Nameplate { get; init; }
    public DialogueCompositionRect BodyText { get; init; }
    public float BodyTextRotationDegrees { get; init; }
    public DialogueCompositionRect NameText { get; init; }
    public float NameTextRotationDegrees { get; init; }
    public DialogueCompositionRect[] Options { get; init; } = Array.Empty<DialogueCompositionRect>();

    public float OptionStepX => Options.Length > 1 ? Options[0].X - Options[1].X : 110f;
    public float OptionStepY => Options.Length > 1 ? Options[0].Y - Options[1].Y : -113f;

    public DialogueCompositionRect GetOption(int index, int count = 2)
    {
        if (Options.Length == 0)
            return default;
        DialogueCompositionRect anchor = Options[^1];
        int depth = Math.Max(0, count - 1 - Math.Max(0, index));
        return anchor with
        {
            X = anchor.X + OptionStepX * depth,
            Y = anchor.Y + OptionStepY * depth,
            Width = depth > 0 ? Options[0].Width : anchor.Width,
        };
    }

    public DialogueCompositionTransform Fit(float viewportWidth, float viewportHeight, int optionCount, float scale = 1f,
        float offsetX = 0f, float offsetY = 0f)
    {
        DialogueCompositionRect upper = GetOption(0, optionCount);
        float top = optionCount > 0 ? Math.Min(0f, upper.Y - 20f) : 0f;
        float right = optionCount > 0 && upper.Right >= Width ? upper.Right + 20f : Width;
        float requiredHeight = Height - top;
        float fit = Math.Min(Math.Max(1f, viewportWidth) / right, Math.Max(1f, viewportHeight) / requiredHeight);
        float uniformScale = fit * Math.Max(0.01f, scale);
        return new DialogueCompositionTransform(uniformScale,
            (viewportWidth - right * uniformScale) * 0.5f + offsetX,
            (viewportHeight - requiredHeight * uniformScale) * 0.5f - top * uniformScale + offsetY);
    }

    public DialogueCompositionRect GetVisibleBounds(int optionCount)
    {
        float left = Panel.X, top = Panel.Y, right = Panel.Right, bottom = Panel.Bottom;
        void Include(DialogueCompositionRect rect)
        {
            left = Math.Min(left, rect.X);
            top = Math.Min(top, rect.Y);
            right = Math.Max(right, rect.Right);
            bottom = Math.Max(bottom, rect.Bottom);
        }
        Include(Portrait);
        Include(AvatarFrame);
        Include(Nameplate);
        if (optionCount > 0 && Options.Length > 0)
        {
            Include(GetOption(0, optionCount));
            Include(GetOption(optionCount - 1, optionCount));
        }
        return new DialogueCompositionRect(left, top, right - left, bottom - top);
    }

    /// <summary>Fits the authored silhouette into the lower screen with space for its pixel motion.</summary>
    public DialogueCompositionTransform FitToScreen(float viewportWidth, float viewportHeight, int optionCount,
        float scale = 1f, float offsetX = 0f, float offsetY = 0f)
    {
        float width = Math.Max(1f, viewportWidth), height = Math.Max(1f, viewportHeight);
        // The authored silhouette determines the preferred size; extra choices only constrain screen safety.
        DialogueCompositionRect authored = GetVisibleBounds(Options.Length);
        // Keep safety space for one extra row too, including when the user has enlarged the composition.
        DialogueCompositionRect bounds = GetVisibleBounds(Math.Max(Options.Length + 1, optionCount));
        const float motionPadding = 32f;
        float requiredWidth = Math.Max(1f, bounds.Width + motionPadding * 2f);
        float requiredHeight = Math.Max(1f, bounds.Height + motionPadding * 2f);
        float preferredFit = Math.Min(width * PreferredScreenWidth / Math.Max(1f, authored.Width),
            height * 0.36f / Math.Max(1f, authored.Height + motionPadding * 2f));
        float maximumFit = Math.Min(width * MaximumScreenWidth / requiredWidth, height * 0.40f / requiredHeight);
        float uniformScale = Math.Min(maximumFit, preferredFit * Math.Max(0.01f, scale));
        float x = width * ScreenCenterX + offsetX - (authored.X + authored.Width * 0.5f) * uniformScale;
        float y = height * ScreenCenterY + offsetY - (authored.Y + authored.Height * 0.5f) * uniformScale;
        return new DialogueCompositionTransform(uniformScale,
            Math.Clamp(x, width * 0.02f - (bounds.X - motionPadding) * uniformScale,
                width * 0.98f - (bounds.Right + motionPadding) * uniformScale),
            Math.Clamp(y, height * 0.02f - (bounds.Y - motionPadding) * uniformScale,
                height * 0.98f - (bounds.Bottom + motionPadding) * uniformScale));
    }

    public float GetMaximumPanelExtension(DialogueCompositionTransform transform, float viewportWidth, int optionCount)
    {
        DialogueCompositionRect bounds = GetVisibleBounds(Math.Max(Options.Length, optionCount));
        float right = transform.X + bounds.Right * transform.Scale;
        float available = (viewportWidth * 0.98f - right) / Math.Max(0.01f, transform.Scale) - 16f;
        float widthBudget = viewportWidth * MaximumScreenWidth / Math.Max(0.01f, transform.Scale) - bounds.Width - 32f;
        return Math.Max(0f, Math.Min(Panel.Width * MaximumPanelExtensionRatio, Math.Min(available, widthBudget)));
    }

    public DialogueReferenceComposition WithPanelExtension(float extension)
    {
        float extra = Math.Clamp(extension, 0f, Panel.Width * MaximumPanelExtensionRatio);
        if (extra <= 0f)
            return this;
        var options = new DialogueCompositionRect[Options.Length];
        for (int i = 0; i < options.Length; i++)
            options[i] = Options[i] with { X = Options[i].X + extra };
        return new DialogueReferenceComposition
        {
            Width = Width + extra, Height = Height,
            Panel = Panel with { Width = Panel.Width + extra },
            BodyText = BodyText with { Width = BodyText.Width + extra },
            Portrait = Portrait, AvatarFrame = AvatarFrame, AvatarFrameTexturePath = AvatarFrameTexturePath,
            Nameplate = Nameplate, NameText = NameText, BodyTextRotationDegrees = BodyTextRotationDegrees,
            NameTextRotationDegrees = NameTextRotationDegrees, Options = options,
        };
    }
}

public readonly record struct DialogueCompositionTransform(float Scale, float X, float Y)
{
    public DialogueCompositionRect Map(DialogueCompositionRect rect) => new(
        MathF.Round(X + rect.X * Scale), MathF.Round(Y + rect.Y * Scale),
        Math.Max(1f, MathF.Round(rect.Width * Scale)), Math.Max(1f, MathF.Round(rect.Height * Scale)));
}
