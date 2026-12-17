using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;

namespace Luxcinder.Content.Menu;

internal sealed class MenuVersionMist : IDisposable
{
    private const float Cycle = 8.6f;
    private const float EnterStart = 0.34f;
    private const float EnterEnd = 1.80f;
    private const float ExitStart = 6.12f;
    private const float ExitEnd = 7.40f;
    private const float LetterHeight = 18f;

    private Texture2D _mask;
    private DynamicSpriteFont _maskFont;
    private Vector2 _canvasSize;
    private float _halfInkWidth;
    private float _phase;
    private float _motionTime;

    public static Vector2 GetAnchorOffset(int logoIndex, Vector2 fittedLogoSize)
    {
        // Each point sits just under the logo's right-side lettering or trim.
        Vector2 trim = logoIndex switch
        {
            0 => new Vector2(0.777f, 0.710f),
            1 => new Vector2(0.775f, 0.923f),
            _ => new Vector2(0.787f, 0.987f)
        };
        return (trim - new Vector2(0.5f)) * fittedLogoSize + new Vector2(0f, 10f);
    }

    public void Reset()
    {
        _phase = 0f;
        _motionTime = 0f;
    }

    public void Update(float elapsedSeconds)
    {
        float step = MathHelper.Clamp(elapsedSeconds, 0f, 0.07f);
        _phase = (_phase + step) % Cycle;
        _motionTime = (_motionTime + step) % 3600f;
    }

    // The anchor marks the left end of the visible lettering, at its vertical center.
    public void Draw(SpriteBatch batch, Effect effect, DynamicSpriteFont font, DynamicSpriteFont fallbackFont, string text,
        Vector2 anchor, float scale, float opacity, Color sceneLight, Matrix transform)
    {
        if (opacity <= 0f || _phase <= 0.02f || _phase >= 8.24f)
            return;
        if (!CanReadGlyphPixels(font, text))
        {
            font = fallbackFont;
            if (!CanReadGlyphPixels(font, text))
                return;
        }


        if (_maskFont != font || _mask == null)
        {
            _mask?.Dispose();
            _mask = null;
            _mask = CreateMask(batch.GraphicsDevice, font, text);
            _maskFont = font;
        }
        bool entering = _phase < 4f;
        float elapsed = _phase - (entering ? EnterStart : ExitStart);
        float progress = entering ? Ease(EnterStart, EnterEnd, _phase) : Ease(ExitStart, ExitEnd, _phase);
        float span = _halfInkWidth + 20f;
        float front = MathHelper.Lerp(-span, span, progress);
        float strength = entering
            ? Ease(0.02f, 0.36f, _phase) * (1f - Ease(1.24f, 2.16f, _phase))
            : Ease(5.82f, 6.43f, _phase) * (1f - Ease(7.11f, 8.24f, _phase));
        float lingering = 0.095f * Ease(1.26f, 2.14f, _phase) * (1f - Ease(5.38f, 6.13f, _phase));
        float center = MathHelper.Lerp(-span + 11f, span - 11f, progress);
        float settle = entering ? Ease(1.59f, 2.35f, _phase) : 1f - Ease(5.30f, 6.18f, _phase);
        float rotation = MathHelper.ToRadians(-5.2f + 1.4f * MathF.Sin(_motionTime * 0.98f + 0.3f));
        Vector2 drift = new(1.25f * MathF.Sin(_motionTime * 1.14f), 1.55f * MathF.Sin(_motionTime * 1.38f + 0.4f));
        Vector2 position = anchor + new Vector2(_halfInkWidth, 0f) * scale + drift * scale;
        float distortion = _phase < EnterStart || _phase >= ExitEnd ? -1f
            : _phase < EnterEnd || _phase >= ExitStart ? 1f : 0f;

        effect.Parameters["uCanvasSize"].SetValue(_canvasSize);
        effect.Parameters["uTextureStep"].SetValue(new Vector2(1f / _mask.Width, 1f / _mask.Height));
        effect.Parameters["uTear"].SetValue(new Vector4(front, entering ? 1f : -1f, elapsed, distortion));
        effect.Parameters["uMist"].SetValue(new Vector3(MathHelper.Lerp(center, 1f, settle),
            Math.Max(strength, lingering), _motionTime));

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, transform);
        var tint = new Color(sceneLight.R, sceneLight.G, sceneLight.B, (byte)(255f * opacity));
        batch.Draw(_mask, position, null, tint, rotation,
            new Vector2(_mask.Width, _mask.Height) * 0.5f, scale * _canvasSize.Y / _mask.Height,
            SpriteEffects.None, 0f);
        batch.End();
    }

    internal static bool CanReadGlyphPixels(DynamicSpriteFont font, string text)
    {
        // SpriteBatch can sample compressed fallback glyphs, but FNA cannot read their pixels into a Color array.
        foreach (char character in text)
        {
            if (!font.SpriteCharacters.TryGetValue(character, out var glyph) ||
                glyph.Texture is not { IsDisposed: false, Format: SurfaceFormat.Color } ||
                glyph.Glyph.Width <= 0 || glyph.Glyph.Height <= 0)
                return false;
        }
        return text.Length > 0;
    }

    private Texture2D CreateMask(GraphicsDevice device, DynamicSpriteFont font, string text)
    {
        // Assemble the full word once so the tear and marble run across the letter boundaries.
        var glyphs = new Dictionary<char, Color[]>();
        var placements = new (Rectangle Rect, Color[] Pixels, int Upscale)[text.Length];
        int maskResolution = MainMenuFontSystem.IsCustom(font) ? MainMenuFontSystem.AtlasResolution : 1;
        Rectangle bounds = Rectangle.Empty;
        float pen = 0f;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            var glyph = font.SpriteCharacters[c];
            Rectangle source = glyph.Glyph;
            if (!glyphs.TryGetValue(c, out Color[] pixels))
            {
                pixels = new Color[source.Width * source.Height];
                glyph.Texture.GetData(0, source, pixels, 0, pixels.Length);
                glyphs.Add(c, pixels);
            }

            pen += i == 0 ? Math.Max(0f, glyph.Kerning.X) : font.CharacterSpacing + glyph.Kerning.X;
            int upscale = MainMenuFontSystem.IsHdAtlas(glyph.Texture) ? 1 : maskResolution;
            Rectangle rect = new((int)MathF.Round((pen + glyph.Padding.X) * maskResolution),
                glyph.Padding.Y * maskResolution, source.Width * upscale, source.Height * upscale);
            placements[i] = (rect, pixels, upscale);
            for (int row = 0; row < rect.Height; row++)
            {
                for (int col = 0; col < rect.Width; col++)
                {
                    if (pixels[(row / upscale) * source.Width + col / upscale].A > 4)
                    {
                        Rectangle pixel = new(rect.X + col, rect.Y + row, 1, 1);
                        bounds = bounds.IsEmpty ? pixel : Rectangle.Union(bounds, pixel);
                    }
                }
            }
            pen += glyph.Kerning.Y + glyph.Kerning.Z;
            if (c == '.')
                pen -= 4f;
        }

        float rasterScale = LetterHeight / bounds.Height;
        int padX = (int)MathF.Ceiling(72f / rasterScale);
        int padY = (int)MathF.Ceiling(40f / rasterScale);
        int width = bounds.Width + padX * 2;
        int height = bounds.Height + padY * 2;
        var coverage = new byte[width * height];
        foreach (var (rect, pixels, upscale) in placements)
        {
            Rectangle crop = Rectangle.Intersect(bounds, rect);
            int sourceWidth = rect.Width / upscale;
            for (int y = crop.Top; y < crop.Bottom; y++)
            {
                for (int x = crop.Left; x < crop.Right; x++)
                {
                    int target = (y - bounds.Y + padY) * width + x - bounds.X + padX;
                    int sourceIndex = ((y - rect.Y) / upscale) * sourceWidth + (x - rect.X) / upscale;
                    coverage[target] = Math.Max(coverage[target], pixels[sourceIndex].A);
                }
            }
        }

        int outline = Math.Max(1, (int)MathF.Round(1.1f / rasterScale));
        var packed = new Color[coverage.Length];
        for (int y = padY - outline; y < height - padY + outline; y++)
        {
            for (int x = padX - outline; x < width - padX + outline; x++)
            {
                int index = y * width + x;
                byte dilated = coverage[index];
                for (int dy = -outline; dy <= outline; dy++)
                {
                    for (int dx = -outline; dx <= outline; dx++)
                    {
                        if (dx * dx + dy * dy <= outline * outline)
                            dilated = Math.Max(dilated, coverage[index + dy * width + dx]);
                    }
                }
                packed[index] = new Color(coverage[index], dilated, (byte)0, (byte)255);
            }
        }

        var mask = new Texture2D(device, width, height);
        mask.SetData(packed);
        _canvasSize = new Vector2(width, height) * rasterScale;
        _halfInkWidth = bounds.Width * rasterScale * 0.5f;
        return mask;
    }

    internal static float Ease(float from, float to, float time)
    {
        float t = MathHelper.Clamp((time - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void Dispose()
    {
        _mask?.Dispose();
        _mask = null;
        _maskFont = null;
    }
}
