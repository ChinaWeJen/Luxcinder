#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;

namespace Luxcinder.Content.Menu;

internal sealed class MissionStyleButton : UIElement
{
    private readonly Asset<Texture2D> _normal;
    private readonly Asset<Texture2D> _hover;
    private readonly Asset<Texture2D> _pressed;
    private readonly UIText _text;

    private int _pressedFlashTicks;

    public Color TextColor { get; set; } = Color.White;
    public byte Alpha { get; set; } = 255;

    public MissionStyleButton(string text, Asset<Texture2D> normal, Asset<Texture2D> hover, Asset<Texture2D> pressed, float textScale = 0.85f)
    {
        _normal = normal;
        _hover = hover;
        _pressed = pressed;

        _text = new UIText(text, textScale, large: false);
        _text.HAlign = 0.5f;
        _text.VAlign = 0.5f;
        Append(_text);
    }

    public void SetText(string text)
    {
        _text.SetText(text);
    }

    public void FlashPressed(int ticks = 6)
    {
        _pressedFlashTicks = Math.Max(_pressedFlashTicks, ticks);
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        if (_pressedFlashTicks > 0)
            _pressedFlashTicks--;

        _text.TextColor = new Color(TextColor.R, TextColor.G, TextColor.B, Alpha);
    }

    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        var dims = GetDimensions().ToRectangle();
        if (dims.Width <= 0 || dims.Height <= 0)
            return;

        Texture2D tex;
        try
        {
            if (_pressedFlashTicks > 0)
                tex = _pressed.Value;
            else if (IsMouseHovering)
                tex = _hover.Value;
            else
                tex = _normal.Value;
        }
        catch
        {
            return;
        }

        spriteBatch.Draw(tex, dims, new Color(255, 255, 255, Alpha));
    }
}
