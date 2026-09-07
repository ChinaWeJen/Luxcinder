#nullable enable

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

/// <summary>
/// 绘制中心像素区域可拉伸的 UI 框。边缘保持原始像素，只放大贴图中心区域。
/// </summary>
public static class UIStretchBoxEffect
{
    public static void Draw(
        SpriteBatch spriteBatch,
        Texture2D texture,
        Rectangle destination,
        Color color,
        int stretchPixels = 2,
        float assetScale = 1f,
        int horizontalEndCapPixels = 0)
    {
        if (spriteBatch == null || texture == null || destination.Width <= 0 || destination.Height <= 0)
            return;

        stretchPixels = Math.Clamp(stretchPixels, 1, Math.Min(texture.Width, texture.Height));
        assetScale = Math.Max(0.01f, assetScale);

        int sourceMiddleWidth = stretchPixels;
        int sourceLeftWidth = (texture.Width - sourceMiddleWidth) / 2;
        int sourceRightWidth = texture.Width - sourceLeftWidth - sourceMiddleWidth;
        if (horizontalEndCapPixels > 0)
        {
            int endCap = Math.Clamp(horizontalEndCapPixels, 1, Math.Max(1, (texture.Width - 1) / 2));
            sourceLeftWidth = endCap;
            sourceRightWidth = endCap;
            sourceMiddleWidth = texture.Width - sourceLeftWidth - sourceRightWidth;
        }

        int sourceTopHeight = (texture.Height - stretchPixels) / 2;
        int sourceBottomHeight = texture.Height - sourceTopHeight - stretchPixels;

        int naturalHeight = Math.Max(stretchPixels, (int)MathF.Round(texture.Height * assetScale));
        int naturalMiddleHeight = Math.Max(1, (int)MathF.Round(stretchPixels * assetScale));
        int naturalLeftWidth = Math.Max(1, (int)MathF.Round(sourceLeftWidth * assetScale));
        int naturalRightWidth = Math.Max(1, (int)MathF.Round(sourceRightWidth * assetScale));
        int leftWidth = Math.Min(naturalLeftWidth, destination.Width / 2);
        int rightWidth = Math.Min(naturalRightWidth, destination.Width - leftWidth);
        int topHeight = Math.Min((naturalHeight - naturalMiddleHeight) / 2, destination.Height / 2);
        int bottomHeight = Math.Min(naturalHeight - naturalMiddleHeight - topHeight, destination.Height - topHeight);
        int middleWidth = Math.Max(0, destination.Width - leftWidth - rightWidth);
        int middleHeight = Math.Max(0, destination.Height - topHeight - bottomHeight);

        int sourceRightX = sourceLeftWidth + sourceMiddleWidth;
        int sourceBottomY = sourceTopHeight + stretchPixels;
        int middleX = destination.X + leftWidth;
        int rightX = destination.Right - rightWidth;
        int middleY = destination.Y + topHeight;
        int bottomY = destination.Bottom - bottomHeight;

        DrawPart(spriteBatch, texture, new Rectangle(destination.X, destination.Y, leftWidth, topHeight),
            new Rectangle(0, 0, sourceLeftWidth, sourceTopHeight), color);
        DrawPart(spriteBatch, texture, new Rectangle(middleX, destination.Y, middleWidth, topHeight),
            new Rectangle(sourceLeftWidth, 0, sourceMiddleWidth, sourceTopHeight), color);
        DrawPart(spriteBatch, texture, new Rectangle(rightX, destination.Y, rightWidth, topHeight),
            new Rectangle(sourceRightX, 0, sourceRightWidth, sourceTopHeight), color);
        DrawPart(spriteBatch, texture, new Rectangle(destination.X, middleY, leftWidth, middleHeight),
            new Rectangle(0, sourceTopHeight, sourceLeftWidth, stretchPixels), color);
        DrawPart(spriteBatch, texture, new Rectangle(middleX, middleY, middleWidth, middleHeight),
            new Rectangle(sourceLeftWidth, sourceTopHeight, sourceMiddleWidth, stretchPixels), color);
        DrawPart(spriteBatch, texture, new Rectangle(rightX, middleY, rightWidth, middleHeight),
            new Rectangle(sourceRightX, sourceTopHeight, sourceRightWidth, stretchPixels), color);
        DrawPart(spriteBatch, texture, new Rectangle(destination.X, bottomY, leftWidth, bottomHeight),
            new Rectangle(0, sourceBottomY, sourceLeftWidth, sourceBottomHeight), color);
        DrawPart(spriteBatch, texture, new Rectangle(middleX, bottomY, middleWidth, bottomHeight),
            new Rectangle(sourceLeftWidth, sourceBottomY, sourceMiddleWidth, sourceBottomHeight), color);
        DrawPart(spriteBatch, texture, new Rectangle(rightX, bottomY, rightWidth, bottomHeight),
            new Rectangle(sourceRightX, sourceBottomY, sourceRightWidth, sourceBottomHeight), color);
    }

    private static void DrawPart(SpriteBatch spriteBatch, Texture2D texture,
        Rectangle destination, Rectangle source, Color color)
    {
        if (destination.Width > 0 && destination.Height > 0 && source.Width > 0 && source.Height > 0)
            spriteBatch.Draw(texture, destination, source, color);
    }
}
