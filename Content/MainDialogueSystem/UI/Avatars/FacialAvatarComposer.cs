#nullable enable
using System;
using System.Collections.Generic;

namespace Luxcinder.Content.MainDialogueSystem.UI.Avatars;

/// <summary>RGBA bytes packed red-first, matching both PNG source data and XNA Color.PackedValue.</summary>
public sealed record FacialAvatarImage(int Width, int Height, uint[] Pixels);

/// <summary>Composes only when pose or expression changes; every part shares one original-resolution canvas.</summary>
public sealed class FacialAvatarComposer
{
    private readonly FacialAvatarLayout _layout;
    private readonly Dictionary<string, FacialAvatarImage> _images = new(StringComparer.Ordinal);
    private sealed record EyePose(uint[] Background, bool[][] Masks, FacialAvatarPart Eyelash, int EyebrowOffsetY);
    private readonly Dictionary<string, EyePose> _poses = new(StringComparer.Ordinal);
    public uint[] Pixels { get; }

    public FacialAvatarComposer(FacialAvatarLayout layout, Func<string, FacialAvatarImage> load)
    {
        layout.Validate();
        _layout = layout;
        Pixels = new uint[layout.Width * layout.Height];
        void Cache(FacialAvatarPart part)
        {
            bool cached = _images.TryGetValue(part.Texture, out var image);
            image ??= load(part.Texture);
            if (image.Width <= 0 || image.Height <= 0 || image.Pixels.Length != image.Width * image.Height ||
                part.X < 0 || part.Y < 0 || part.X + image.Width > layout.Width || part.Y + image.Height > layout.Height)
                throw new InvalidOperationException("Facial avatar part lies outside its source canvas: " + part.Texture);
            if (!cached) _images.Add(part.Texture, image);
        }
        Cache(layout.Base); Cache(layout.EyeWhite); Cache(layout.Iris); Cache(layout.Eyelash); Cache(layout.Foreground);
        foreach (var part in layout.Eyebrows.Values) Cache(part);
        foreach (var part in layout.Mouths.Values) Cache(part);
        foreach (var pose in layout.EyePoses.Values) { Cache(pose.Mask); Cache(pose.Eyelash); }
        foreach (var eyebrow in layout.Eyebrows.Values)
            foreach (var pose in layout.EyePoses.Values)
            {
                long top = (long)eyebrow.Y + pose.EyebrowOffsetY;
                if (top < 0 || top + _images[eyebrow.Texture].Height > layout.Height)
                    throw new InvalidOperationException("Blink eyebrow motion lies outside its source canvas: " + eyebrow.Texture);
            }
        var openMasks = new[] { new bool[Pixels.Length], new bool[Pixels.Length] };
        var white = _images[layout.EyeWhite.Texture];
        for (int eyeIndex = 0; eyeIndex < layout.Eyes.Length; eyeIndex++)
        {
            var eye = layout.Eyes[eyeIndex];
            // Only the authored sclera defines the opening. Expanding it to the iris silhouette
            // reveals white over the inner eye corner when the iris moves away.
            AddMask(white, layout.EyeWhite, eye.WhiteSource, openMasks[eyeIndex]);
            ValidateRect(_images[layout.Iris.Texture], eye.IrisSource);
        }
        EyePose MakePose(bool[][] masks, FacialAvatarPart eyelash, int eyebrowOffsetY = 0)
        {
            var background = new uint[Pixels.Length];
            DrawPart(layout.Base, background);
            DrawPartMasked(layout.EyeWhite, background, masks);
            return new EyePose(background, masks, eyelash, eyebrowOffsetY);
        }
        _poses.Add("Open", MakePose(openMasks, layout.Eyelash));
        foreach (var entry in layout.EyePoses)
        {
            var part = entry.Value.Mask;
            var image = _images[part.Texture];
            var masks = new[] { new bool[Pixels.Length], new bool[Pixels.Length] };
            for (int eye = 0; eye < 2; eye++)
                for (int y = 0; y < layout.Height; y++)
                    for (int x = 0; x < layout.Width; x++)
                    {
                        int sx = x - part.X, sy = y - part.Y, index = y * layout.Width + x;
                        masks[eye][index] = openMasks[eye][index] && sx >= 0 && sy >= 0 &&
                            sx < image.Width && sy < image.Height && (image.Pixels[sy * image.Width + sx] >> 24) != 0;
                    }
            _poses.Add(entry.Key, MakePose(masks, entry.Value.Eyelash, entry.Value.EyebrowOffsetY));
        }
    }

    private void AddMask(FacialAvatarImage image, FacialAvatarPart part, FacialAvatarRect rect, bool[] mask)
    {
        ValidateRect(image, rect);
        for (int y = rect.Y; y < rect.Y + rect.Height; y++)
            for (int x = rect.X; x < rect.X + rect.Width; x++)
                if ((image.Pixels[y * image.Width + x] >> 24) != 0)
                    mask[(part.Y + y) * _layout.Width + part.X + x] = true;
    }

    private EyePose GetPose(string key) => _poses.TryGetValue(key, out var pose) ? pose : _poses["Open"];

    public bool IsInEyeOpening(int eye, int x, int y, string pose = "Open") =>
        x >= 0 && y >= 0 && x < _layout.Width && y < _layout.Height && GetPose(pose).Masks[eye][y * _layout.Width + x];

    public void Compose(string expression, FacialEyeOffset left, FacialEyeOffset right, string? eyePose = null,
        bool showMasks = false, bool mouthOpen = false)
    {
        var face = _layout.ResolveExpression(expression);
        var pose = GetPose(eyePose ?? face.EyePose);
        Array.Copy(pose.Background, Pixels, Pixels.Length);
        DrawEye(0, left, pose); DrawEye(1, right, pose);
        DrawPart(pose.Eyelash, Pixels);
        DrawPart(_layout.Eyebrows[face.Eyebrow], Pixels, pose.EyebrowOffsetY);
        string mouth = mouthOpen ? face.SpeakingMouth ?? face.Mouth : face.Mouth;
        DrawPart(_layout.Mouths[mouth], Pixels);
        DrawPart(_layout.Foreground, Pixels);
        if (showMasks)
            for (int i = 0; i < Pixels.Length; i++)
                if (pose.Masks[0][i] || pose.Masks[1][i]) Blend(Pixels, i, 0x78E6EB00u);
    }

    private void DrawEye(int index, FacialEyeOffset offset, EyePose pose)
    {
        var eye = _layout.Eyes[index];
        var rect = eye.IrisSource;
        var image = _images[_layout.Iris.Texture];
        int dx = Math.Clamp(offset.X, -eye.MaxOffsetX, eye.MaxOffsetX);
        int dy = Math.Clamp(offset.Y, -eye.MaxOffsetY, eye.MaxOffsetY);
        for (int y = rect.Y; y < rect.Y + rect.Height; y++)
            for (int x = rect.X; x < rect.X + rect.Width; x++)
            {
                int tx = _layout.Iris.X + x + dx, ty = _layout.Iris.Y + y + dy;
                if (tx >= 0 && ty >= 0 && tx < _layout.Width && ty < _layout.Height &&
                    pose.Masks[index][ty * _layout.Width + tx])
                    Blend(Pixels, ty * _layout.Width + tx, image.Pixels[y * image.Width + x]);
            }
    }

    private void DrawPart(FacialAvatarPart part, uint[] destination, int offsetY = 0)
    {
        var image = _images[part.Texture];
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                Blend(destination, (part.Y + y + offsetY) * _layout.Width + part.X + x, image.Pixels[y * image.Width + x]);
    }

    private void DrawPartMasked(FacialAvatarPart part, uint[] destination, bool[][] masks)
    {
        var image = _images[part.Texture];
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                int index = (part.Y + y) * _layout.Width + part.X + x;
                if (masks[0][index] || masks[1][index]) Blend(destination, index, image.Pixels[y * image.Width + x]);
            }
    }

    private static void ValidateRect(FacialAvatarImage image, FacialAvatarRect rect)
    {
        if (rect.X < 0 || rect.Y < 0 || rect.Width <= 0 || rect.Height <= 0 ||
            rect.X + rect.Width > image.Width || rect.Y + rect.Height > image.Height)
            throw new InvalidOperationException("Facial avatar eye crop lies outside its source texture.");
    }

    private static void Blend(uint[] destination, int index, uint pixel)
    {
        uint alpha = pixel >> 24;
        if (alpha == 0) return;
        if (alpha == 255) { destination[index] = pixel; return; }
        uint old = destination[index], oldAlpha = old >> 24;
        uint outAlpha = alpha + (oldAlpha * (255 - alpha) + 127) / 255;
        uint result = outAlpha << 24;
        for (int shift = 0; shift <= 16; shift += 8)
        {
            uint foreground = (pixel >> shift) & 255, background = (old >> shift) & 255;
            uint channel = (foreground * alpha * 255 + background * oldAlpha * (255 - alpha) + outAlpha * 127) / (outAlpha * 255);
            result |= Math.Min(255u, channel) << shift;
        }
        destination[index] = result;
    }
}
