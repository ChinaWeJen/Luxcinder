using System;

namespace Luxcinder.Functions.UI.Layout;

/// <summary>Three horizontal slices shared by drawing and alpha hit testing.</summary>
public readonly record struct HorizontalTextureStretch(int SourceWidth, int SourceEndCap, int Width, int Left, int Right)
{
    public int Middle => Width - Left - Right;
    public int SourceMiddle => SourceWidth - SourceEndCap * 2;

    public static HorizontalTextureStretch Create(int sourceWidth, int sourceHeight, int width, int height, int endCap)
    {
        int cap = Math.Clamp(endCap, 1, Math.Max(1, (sourceWidth - 1) / 2));
        int naturalCap = Math.Max(1, (int)MathF.Round(cap * height / (float)Math.Max(1, sourceHeight)));
        int left = Math.Min(naturalCap, Math.Max(0, width / 2));
        int right = Math.Min(naturalCap, Math.Max(0, width - left));
        return new HorizontalTextureStretch(sourceWidth, cap, width, left, right);
    }

    public int MapSourceX(float localX)
    {
        float sourceX = localX < Left
            ? localX / Math.Max(1, Left) * SourceEndCap
            : localX >= Width - Right
                ? SourceWidth - SourceEndCap + (localX - Width + Right) / Math.Max(1, Right) * SourceEndCap
                : SourceEndCap + (localX - Left) / Math.Max(1, Middle) * SourceMiddle;
        return Math.Clamp((int)sourceX, 0, SourceWidth - 1);
    }
}
