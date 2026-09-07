#nullable enable

using System;

namespace Luxcinder.Functions.Features.Dialogue.UI.Avatars;

public static class DialogueSpriteSheetLayout
{
    public static int CalculateFrameCount(
        int textureWidth,
        int textureHeight,
        int frameWidth,
        int frameHeight,
        int configuredColumns,
        int configuredFrameCount)
    {
        int availableColumns = Math.Max(1, textureWidth / Math.Max(1, frameWidth));
        int columns = configuredColumns > 0
            ? Math.Min(configuredColumns, availableColumns)
            : availableColumns;
        int rows = Math.Max(1, textureHeight / Math.Max(1, frameHeight));
        int availableFrames = columns * rows;
        return configuredFrameCount > 0
            ? Math.Min(configuredFrameCount, availableFrames)
            : availableFrames;
    }

    public static (int Column, int Row) GetCell(int frameIndex, int columns, int frameCount)
    {
        columns = Math.Max(1, columns);
        frameCount = Math.Max(1, frameCount);
        int normalizedFrame = ((frameIndex % frameCount) + frameCount) % frameCount;
        return (normalizedFrame % columns, normalizedFrame / columns);
    }
}
