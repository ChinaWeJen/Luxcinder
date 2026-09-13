using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Functions.Features.GloomMessenger.UI;

internal readonly struct GloomMessengerUILayout
{
    public GloomMessengerUILayout(Rectangle iconBounds, Rectangle dialogueBounds, Rectangle functionBounds)
    {
        IconBounds = iconBounds;
        DialogueBounds = dialogueBounds;
        FunctionBounds = functionBounds;
    }

    public Rectangle IconBounds { get; }
    public Rectangle DialogueBounds { get; }
    public Rectangle FunctionBounds { get; }
}

internal static class GloomMessengerUILayoutCalculator
{
    private const float ScreenMargin = 22f;
    private const float IconLeftInset = 0f;
    private const float IconBottomGap = 20f;
    private const float DialogueMinimumLeft = 100f;
    private const float FunctionMinimumLeft = 140f;
    private const float FunctionTopRatio = 2f / 3f;
    private const float PanelGap = 12f;
    private const float DialogueWidth = 420f;
    private const float DialogueHeight = 128f;
    private const float StoryDialogueHeight = 184f;
    private const float FunctionWidth = 520f;
    private const float ConstructionWidth = 640f;

    public static GloomMessengerUILayout Calculate(
        int screenWidth,
        int screenHeight,
        Vector2 iconSize,
        bool storyDialogue,
        bool constructionPanel,
        float functionHeight,
        float iconOffsetUp,
        float iconOffsetRight = 0f,
        Vector2? functionOffset = null)
    {
        screenWidth = Math.Max(1, screenWidth);
        screenHeight = Math.Max(1, screenHeight);

        Rectangle safeArea = CreateSafeArea(screenWidth, screenHeight);
        Rectangle iconBounds = PlaceIcon(screenWidth, screenHeight, iconSize, iconOffsetUp, iconOffsetRight);
        Rectangle dialogueBounds = PlaceDialogue(safeArea, iconBounds, storyDialogue);
        Rectangle functionBounds = PlaceFunction(
            safeArea, screenHeight, constructionPanel, functionHeight, functionOffset);
        return new GloomMessengerUILayout(iconBounds, dialogueBounds, functionBounds);
    }

    private static Rectangle CreateSafeArea(int screenWidth, int screenHeight)
    {
        int horizontalMargin = Math.Min((int)ScreenMargin, Math.Max(0, (screenWidth - 1) / 2));
        int verticalMargin = Math.Min((int)ScreenMargin, Math.Max(0, (screenHeight - 1) / 2));
        return new Rectangle(
            horizontalMargin,
            verticalMargin,
            Math.Max(1, screenWidth - horizontalMargin * 2),
            Math.Max(1, screenHeight - verticalMargin * 2));
    }

    private static Rectangle PlaceIcon(
        int screenWidth, int screenHeight, Vector2 requestedSize, float offsetUp, float offsetRight = 0f)
    {
        int width = Math.Min(screenWidth, Math.Max(1, (int)MathF.Ceiling(requestedSize.X)));
        int height = Math.Min(screenHeight, Math.Max(1, (int)MathF.Ceiling(requestedSize.Y)));
        // The messenger icon is anchored to the physical left edge. Keep the
        // configurable offset as the only horizontal gap from that edge.
        float maximumLeft = Math.Max(0f, screenWidth - width);
        float minimumLeft = 0f;
        float desiredLeft = IconLeftInset + offsetRight;
        float left = MathHelper.Clamp(desiredLeft, minimumLeft, maximumLeft);
        float maximumTop = Math.Max(0f, screenHeight - IconBottomGap - height);
        float minimumTop = Math.Min(ScreenMargin, maximumTop);
        float desiredTop = screenHeight - IconBottomGap - height - offsetUp;
        float top = MathHelper.Clamp(desiredTop, minimumTop, maximumTop);
        return new Rectangle((int)MathF.Round(left), (int)MathF.Round(top), width, height);
    }

    private static Rectangle PlaceDialogue(
        Rectangle safeArea, Rectangle iconBounds, bool storyDialogue)
    {
        int width = Math.Min((int)DialogueWidth, safeArea.Width);
        int height = Math.Min(
            (int)(storyDialogue ? StoryDialogueHeight : DialogueHeight), safeArea.Height);
        float desiredLeft = Math.Max(iconBounds.Right + PanelGap, DialogueMinimumLeft);
        float desiredTop = iconBounds.Center.Y - height * 0.5f;
        return PlaceInside(safeArea, desiredLeft, desiredTop, width, height);
    }

    private static Rectangle PlaceFunction(
        Rectangle safeArea, int screenHeight, bool constructionPanel, float requestedHeight, Vector2? functionOffset = null)
    {
        int preferredWidth = (int)(constructionPanel ? ConstructionWidth : FunctionWidth);
        int width = Math.Min(preferredWidth, safeArea.Width);
        int height = Math.Min(
            Math.Max(1, (int)MathF.Round(requestedHeight)), safeArea.Height);
        float desiredTop = screenHeight * FunctionTopRatio;
        float desiredLeft = FunctionMinimumLeft;
        if (functionOffset.HasValue)
        {
            desiredLeft += functionOffset.Value.X;
            desiredTop += functionOffset.Value.Y;
        }
        return PlaceInside(safeArea, desiredLeft, desiredTop, width, height);
    }

    private static Rectangle PlaceInside(
        Rectangle area, float desiredLeft, float desiredTop, int width, int height)
    {
        float left = MathHelper.Clamp(desiredLeft, area.Left, area.Right - width);
        float top = MathHelper.Clamp(desiredTop, area.Top, area.Bottom - height);
        return new Rectangle((int)MathF.Round(left), (int)MathF.Round(top), width, height);
    }
}
