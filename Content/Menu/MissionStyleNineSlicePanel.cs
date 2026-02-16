#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.UI;

namespace Luxcinder.Content.Menu;

internal sealed class MissionStyleNineSlicePanel : UIElement
{
    private readonly Asset<Texture2D> _texture;
    private readonly int _cornerTop;
    private readonly int _cornerLeft;
    private readonly int _cornerRight;
    private readonly int _cornerBottom;

    public Color Color { get; set; } = Color.White;

    public MissionStyleNineSlicePanel(
        Asset<Texture2D> texture,
        int cornerSizeTop = 32,
        int cornerSizeLeft = 32,
        int cornerSizeRight = 32,
        int cornerSizeBottom = 32)
    {
        _texture = texture;
        _cornerTop = cornerSizeTop;
        _cornerLeft = cornerSizeLeft;
        _cornerRight = cornerSizeRight;
        _cornerBottom = cornerSizeBottom;
    }

    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        if (_texture == null)
            return;

        Texture2D tex;
        try { tex = _texture.Value; }
        catch { return; }

        var dims = GetDimensions().ToRectangle();
        if (dims.Width <= 0 || dims.Height <= 0)
            return;

        DrawNineSlice(spriteBatch, tex, dims, Color);
    }

    private void DrawNineSlice(SpriteBatch sb, Texture2D tex, Rectangle dest, Color color)
    {
        int texW = tex.Width;
        int texH = tex.Height;

        int left = Math.Clamp(_cornerLeft, 0, texW);
        int right = Math.Clamp(_cornerRight, 0, texW - left);
        int top = Math.Clamp(_cornerTop, 0, texH);
        int bottom = Math.Clamp(_cornerBottom, 0, texH - top);

        int centerW = Math.Max(1, texW - left - right);
        int centerH = Math.Max(1, texH - top - bottom);

        int destLeft = Math.Min(left, dest.Width);
        int destRight = Math.Min(right, Math.Max(0, dest.Width - destLeft));
        int destTop = Math.Min(top, dest.Height);
        int destBottom = Math.Min(bottom, Math.Max(0, dest.Height - destTop));

        int destCenterW = Math.Max(0, dest.Width - destLeft - destRight);
        int destCenterH = Math.Max(0, dest.Height - destTop - destBottom);

        // Corners
        if (destLeft > 0 && destTop > 0)
            sb.Draw(tex, new Rectangle(dest.X, dest.Y, destLeft, destTop), new Rectangle(0, 0, left, top), color);
        if (destRight > 0 && destTop > 0)
            sb.Draw(tex, new Rectangle(dest.Right - destRight, dest.Y, destRight, destTop), new Rectangle(texW - right, 0, right, top), color);
        if (destLeft > 0 && destBottom > 0)
            sb.Draw(tex, new Rectangle(dest.X, dest.Bottom - destBottom, destLeft, destBottom), new Rectangle(0, texH - bottom, left, bottom), color);
        if (destRight > 0 && destBottom > 0)
            sb.Draw(tex, new Rectangle(dest.Right - destRight, dest.Bottom - destBottom, destRight, destBottom), new Rectangle(texW - right, texH - bottom, right, bottom), color);

        // Edges
        if (destCenterW > 0 && destTop > 0)
            sb.Draw(tex, new Rectangle(dest.X + destLeft, dest.Y, destCenterW, destTop), new Rectangle(left, 0, centerW, top), color);
        if (destCenterW > 0 && destBottom > 0)
            sb.Draw(tex, new Rectangle(dest.X + destLeft, dest.Bottom - destBottom, destCenterW, destBottom), new Rectangle(left, texH - bottom, centerW, bottom), color);
        if (destLeft > 0 && destCenterH > 0)
            sb.Draw(tex, new Rectangle(dest.X, dest.Y + destTop, destLeft, destCenterH), new Rectangle(0, top, left, centerH), color);
        if (destRight > 0 && destCenterH > 0)
            sb.Draw(tex, new Rectangle(dest.Right - destRight, dest.Y + destTop, destRight, destCenterH), new Rectangle(texW - right, top, right, centerH), color);

        // Center
        if (destCenterW > 0 && destCenterH > 0)
            sb.Draw(tex, new Rectangle(dest.X + destLeft, dest.Y + destTop, destCenterW, destCenterH), new Rectangle(left, top, centerW, centerH), color);
    }
}
