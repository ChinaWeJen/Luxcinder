using System;
using Luxcinder.Core.Renderer;
using Luxcinder.VFXLibrary.UIsEffect.Advanced;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;

namespace Luxcinder.Content.Menu;

internal readonly record struct MenuSceneLighting(
    Vector2 LightDirection, Color Highlight, Color Shade, Color Air, Color Ink, Color Focus)
{
    private static readonly MenuSceneLighting Mountain = new(
        new Vector2(-0.78f, -0.63f), new Color(247, 202, 148), new Color(91, 82, 139),
        new Color(144, 162, 199), new Color(216, 224, 245), new Color(255, 237, 210));

    private static readonly MenuSceneLighting Ruins = new(
        new Vector2(-0.32f, 0.95f), new Color(119, 214, 248), new Color(39, 75, 116),
        new Color(136, 175, 199), new Color(209, 232, 240), new Color(229, 250, 255));

    public static MenuSceneLighting ForWallpaper(int index) => index == 1 ? Ruins : Mountain;

    public void DrawTextFog(SpriteBatchX batch, Vector2 topLeft, Vector2 size, float seconds,
        float opacity = 1f, bool emphasized = false)
    {
        var bounds = new Rectangle((int)MathF.Floor(topLeft.X), (int)MathF.Floor(topLeft.Y),
            (int)MathF.Ceiling(size.X), (int)MathF.Ceiling(size.Y));
        Color shade = Color.Lerp(new Color(7, 12, 24), Shade, 0.25f);
        Color mist = emphasized ? Color.Lerp(Air, Highlight, 0.52f) : Air;
        UIFogEffect.Draw(batch, bounds, seconds, shade, mist, opacity * (emphasized ? 1f : 0.76f));
    }

    public void DrawPanelFog(SpriteBatchX batch, Rectangle bounds, float seconds, float opacity = 1f) =>
        UIFogEffect.Draw(batch, bounds, seconds, Color.Lerp(new Color(6, 10, 20), Shade, 0.13f),
            Air, opacity, depth: 1f);

    public static MenuSceneLighting Blend(MenuSceneLighting from, MenuSceneLighting to, float progress) => new(
        Vector2.Lerp(from.LightDirection, to.LightDirection, progress),
        Color.Lerp(from.Highlight, to.Highlight, progress),
        Color.Lerp(from.Shade, to.Shade, progress),
        Color.Lerp(from.Air, to.Air, progress),
        Color.Lerp(from.Ink, to.Ink, progress),
        Color.Lerp(from.Focus, to.Focus, progress));

    public void DrawLogo(SpriteBatch batch, Effect effect, Texture2D texture, Vector2 center, float scale,
        float opacity, float focus, float pressDepth, float flare)
    {
        if (opacity <= 0f)
            return;

        effect.Parameters["uLogoTexel"].SetValue(new Vector2(1f / texture.Width, 1f / texture.Height));
        effect.Parameters["uLogoLight"].SetValue(LightDirection);
        effect.Parameters["uLogoLitColor"].SetValue(Highlight.ToVector3());
        effect.Parameters["uLogoShadeColor"].SetValue(Shade.ToVector3());
        effect.Parameters["uLogoFocus"].SetValue(focus);
        effect.Parameters["uLogoInteraction"].SetValue(new Vector2(pressDepth, flare));
        Vector2 origin = new(texture.Width * 0.5f, texture.Height * 0.5f);
        batch.Draw(texture, center, null, new Color(1f, 1f, 1f, opacity), 0f, origin, scale, SpriteEffects.None, 0f);
    }

    public void DrawLabel(SpriteBatch batch, Texture2D pixel, DynamicSpriteFont font, string text, Vector2 position,
        Vector2 origin, float scale, bool focused, bool onCenterColumn, float opacity = 1f, bool underlineFocus = true)
    {
        Color shadow = Color.Lerp(new Color(8, 13, 24), Shade, 0.11f) * opacity;
        Color face = (focused ? Focus : Ink) * opacity;
        float edge = MathHelper.Clamp(scale, 0.75f, 1.25f);
        batch.DrawString(font, text, position + new Vector2(0f, 2.1f) * edge, shadow * 0.65f,
            0f, origin, scale, SpriteEffects.None, 0f);
        batch.DrawString(font, text, position - LightDirection * edge, shadow * 0.64f,
            0f, origin, scale, SpriteEffects.None, 0f);
        if (onCenterColumn)
        {
            // The single column can sit directly on a bright pillar or mountain rim.
            batch.DrawString(font, text, position + new Vector2(-edge, 0f), shadow * 0.86f,
                0f, origin, scale, SpriteEffects.None, 0f);
            batch.DrawString(font, text, position + new Vector2(edge, 0f), shadow * 0.86f,
                0f, origin, scale, SpriteEffects.None, 0f);
            batch.DrawString(font, text, position + new Vector2(0f, -edge), shadow * 0.70f,
                0f, origin, scale, SpriteEffects.None, 0f);
        }
        if (!MainMenuFontSystem.IsCustom(font))
            batch.DrawString(font, text, position + LightDirection * (edge * 0.7f),
                Color.Lerp(Air, Highlight, focused ? 0.77f : 0.32f) * (opacity * (focused ? 0.53f : 0.29f)),
                0f, origin, scale, SpriteEffects.None, 0f);
        batch.DrawString(font, text, position, face * (focused ? 1f : 0.94f),
            0f, origin, scale, SpriteEffects.None, 0f);

        if (!focused || !underlineFocus)
            return;

        float labelCenter = origin.X > 0f ? origin.X : font.MeasureString(text).X * 0.5f;
        int halfWidth = Math.Max(8, (int)MathF.Round(labelCenter * scale * 0.84f));
        int center = (int)MathF.Round(position.X + (labelCenter - origin.X) * scale);
        int y = (int)MathF.Round(position.Y + origin.Y * scale + 2f);
        int left = center - halfWidth;
        int right = center + halfWidth;
        var source = new Rectangle(0, 0, 1, 1);
        const int sections = 12;
        for (int i = 0; i < sections; i++)
        {
            int start = left + (right - left) * i / sections;
            int end = left + (right - left) * (i + 1) / sections;
            float brightness = MathF.Sin(MathHelper.Pi * (i + 0.5f) / sections);
            batch.Draw(pixel, new Rectangle(start, y, end - start, 1), source, Focus * (opacity * brightness * 0.74f));
            batch.Draw(pixel, new Rectangle(start, y + 1, end - start, 1), source, Highlight * (opacity * brightness * 0.15f));
        }
    }
}
