#nullable enable

using System;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public static class DialogueLayoutMath
{
    public static bool IsWithinMargin(DialogueCompositionRect bounds, float x, float y, float margin)
    {
        if (bounds.Width <= 0f || bounds.Height <= 0f || margin < 0f)
            return false;
        float dx = x - Math.Clamp(x, bounds.X, bounds.Right);
        float dy = y - Math.Clamp(y, bounds.Y, bounds.Bottom);
        return dx * dx + dy * dy <= margin * margin;
    }

    public static float CalculateFixedPanelWidth(
        float screenWidth,
        float panelLeftScreenPercent,
        float panelMinWidth,
        float panelMaxWidth,
        float panelWidthScreenPercent,
        float panelPadding,
        float contentInsetX,
        bool animatePanelToText,
        float visibleTextWidth)
    {
        (float minWidth, float maxWidth) = GetFixedPanelWidthBounds(
            screenWidth,
            panelLeftScreenPercent,
            panelMinWidth,
            panelMaxWidth);

        if (!animatePanelToText)
            return MathF.Round(Math.Clamp(screenWidth * panelWidthScreenPercent, minWidth, maxWidth));

        return CalculateContentWidth(
            visibleTextWidth,
            panelPadding + contentInsetX,
            minWidth,
            maxWidth);
    }

    public static (float Min, float Max) GetFixedPanelWidthBounds(
        float screenWidth,
        float panelLeftScreenPercent,
        float configuredMinWidth,
        float configuredMaxWidth,
        float screenMargin = 10f)
    {
        float availableWidth = Math.Max(64f, screenWidth * (1f - panelLeftScreenPercent) - screenMargin);
        float maxWidth = Math.Min(configuredMaxWidth, availableWidth);
        float minWidth = Math.Min(configuredMinWidth, maxWidth);
        return (minWidth, maxWidth);
    }

    public static float CalculateContentWidth(
        float contentWidth,
        float horizontalPadding,
        float minWidth,
        float maxWidth)
    {
        float desiredWidth = Math.Max(0f, contentWidth) + Math.Max(0f, horizontalPadding) * 2f;
        return MathF.Round(Math.Clamp(desiredWidth, minWidth, maxWidth));
    }

    public static float CalculateOptionWidth(
        float screenWidth,
        float contentWidth,
        float iconWidth,
        float horizontalPadding,
        float configuredMinWidth,
        float configuredMaxWidth,
        float screenMargin = 10f)
    {
        float maxWidth = Math.Min(configuredMaxWidth, Math.Max(1f, screenWidth - screenMargin * 2f));
        float minWidth = Math.Min(configuredMinWidth, maxWidth);
        float desiredWidth = Math.Max(0f, contentWidth) + Math.Max(0f, iconWidth) + 8f +
                             Math.Max(0f, horizontalPadding) * 2f;
        return MathF.Round(Math.Clamp(desiredWidth, minWidth, maxWidth));
    }

    public static float ClampPanelTop(
        float desiredTop,
        float screenHeight,
        float panelHeight,
        float optionsOffset,
        float optionsHeight,
        float screenMargin = 10f)
    {
        float optionsExtent = optionsHeight > 1f ? Math.Max(0f, optionsOffset) + optionsHeight : 0f;
        float maxTop = screenHeight - panelHeight - optionsExtent - screenMargin;
        return Math.Clamp(desiredTop, screenMargin, Math.Max(screenMargin, maxTop));
    }
}
