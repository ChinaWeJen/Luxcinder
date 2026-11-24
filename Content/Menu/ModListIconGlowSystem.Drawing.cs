using Terraria.GameContent;
using Terraria.UI;

namespace Luxcinder.Content.Menu
{
    public sealed partial class ModListIconGlowSystem
    {
        private static void DrawRect(SpriteBatch sb, Rectangle rect, Color color)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.Draw(pixel, rect, color);
        }

        private static void DrawRoundedRectFill(SpriteBatch sb, Rectangle rect, int radius, Color color)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            radius = Math.Max(0, Math.Min(radius, Math.Min(rect.Width / 2, rect.Height / 2)));
            if (radius <= 0)
            {
                DrawRect(sb, rect, color);
                return;
            }

            Texture2D pixel = TextureAssets.MagicPixel.Value;

            int innerW = rect.Width - radius * 2;
            int innerH = rect.Height - radius * 2;

            if (innerW > 0)
                sb.Draw(pixel, new Rectangle(rect.X + radius, rect.Y, innerW, rect.Height), color);

            if (innerH > 0)
            {
                sb.Draw(pixel, new Rectangle(rect.X, rect.Y + radius, radius, innerH), color);
                sb.Draw(pixel, new Rectangle(rect.Right - radius, rect.Y + radius, radius, innerH), color);
            }

            Texture2D cornerMask = GetCornerMaskTexture(radius);
            if (cornerMask == null || cornerMask.IsDisposed)
                return;

            var src = new Rectangle(0, 0, cornerMask.Width, cornerMask.Height);

            // 四个角严格复用同一张 mask + 翻转，保证完全对称一致
            sb.Draw(cornerMask, new Rectangle(rect.X, rect.Y, radius, radius), src, color, 0f, Vector2.Zero, SpriteEffects.None, 0f);
            sb.Draw(cornerMask, new Rectangle(rect.Right - radius, rect.Y, radius, radius), src, color, 0f, Vector2.Zero, SpriteEffects.FlipHorizontally, 0f);
            sb.Draw(cornerMask, new Rectangle(rect.X, rect.Bottom - radius, radius, radius), src, color, 0f, Vector2.Zero, SpriteEffects.FlipVertically, 0f);
            sb.Draw(cornerMask, new Rectangle(rect.Right - radius, rect.Bottom - radius, radius, radius), src, color, 0f, Vector2.Zero, SpriteEffects.FlipHorizontally | SpriteEffects.FlipVertically, 0f);
        }

        private static void DrawTiledClipped(SpriteBatch sb, Texture2D texture, Rectangle dest, Vector2 scrollPx, float scale, Color color)
        {
            if (dest.Width <= 0 || dest.Height <= 0)
                return;

            int tileW = Math.Max(1, (int)MathF.Ceiling(texture.Width * scale));
            int tileH = Math.Max(1, (int)MathF.Ceiling(texture.Height * scale));

            float sx = scrollPx.X % tileW;
            float sy = scrollPx.Y % tileH;
            if (sx < 0) sx += tileW;
            if (sy < 0) sy += tileH;

            int startX = dest.X - (int)sx;
            int startY = dest.Y - (int)sy;

            for (int y = startY; y < dest.Bottom; y += tileH)
            {
                for (int x = startX; x < dest.Right; x += tileW)
                {
                    Rectangle tileRect = new Rectangle(x, y, tileW, tileH);
                    Rectangle drawRect = Rectangle.Intersect(dest, tileRect);
                    if (drawRect.Width <= 0 || drawRect.Height <= 0)
                        continue;

                    int srcX = (int)MathF.Floor((drawRect.X - tileRect.X) / scale);
                    int srcY = (int)MathF.Floor((drawRect.Y - tileRect.Y) / scale);
                    int srcW = (int)MathF.Ceiling(drawRect.Width / scale);
                    int srcH = (int)MathF.Ceiling(drawRect.Height / scale);

                    if (srcW <= 0 || srcH <= 0)
                        continue;

                    if (srcX < 0) { srcW += srcX; srcX = 0; }
                    if (srcY < 0) { srcH += srcY; srcY = 0; }
                    if (srcX + srcW > texture.Width) srcW = texture.Width - srcX;
                    if (srcY + srcH > texture.Height) srcH = texture.Height - srcY;
                    if (srcW <= 0 || srcH <= 0)
                        continue;

                    sb.Draw(texture, drawRect, new Rectangle(srcX, srcY, srcW, srcH), color);
                }
            }
        }

        private static Rectangle ExpandRectangleByPixels(Rectangle rect, int pad)
        {
            pad = Math.Max(0, pad);
            int x = rect.X - pad;
            int y = rect.Y - pad;
            int w = rect.Width + pad * 2;
            int h = rect.Height + pad * 2;
            if (w < 0) w = 0;
            if (h < 0) h = 0;
            return new Rectangle(x, y, w, h);
        }

        private static Rectangle ToInsetRectangle(CalculatedStyle style, int inset)
        {
            int left = (int)MathF.Floor(style.X) + inset;
            int top = (int)MathF.Floor(style.Y) + inset;
            int right = (int)MathF.Ceiling(style.X + style.Width) - inset;
            int bottom = (int)MathF.Ceiling(style.Y + style.Height) - inset;

            int x = left;
            int y = top;
            int w = right - left;
            int h = bottom - top;
            if (w < 0) w = 0;
            if (h < 0) h = 0;
            return new Rectangle(x, y, w, h);
        }
    }
}
