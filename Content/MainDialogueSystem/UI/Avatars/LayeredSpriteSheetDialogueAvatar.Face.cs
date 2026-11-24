#nullable enable
using System;
using System.Collections.Generic;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;

namespace Luxcinder.Content.MainDialogueSystem.UI.Avatars;

public sealed partial class LayeredSpriteSheetDialogueAvatar
{
    private readonly Dictionary<string, FacialAvatarRenderer?> _faces = new(StringComparer.Ordinal);
    private const float FacePointerMarginRatio = 0.25f;

    private void PrepareFace(in DialogueAvatarStyle style)
    {
        if (string.IsNullOrWhiteSpace(style.FacialLayoutPath)) return;
        if (!_faces.TryGetValue(style.FacialLayoutPath, out var face))
        {
            try { face = FacialAvatarResources.Load(style.FacialLayoutPath); }
            catch (Exception error)
            {
                ModContent.GetInstance<Luxcinder>()?.Logger.Warn(
                    "Facial avatar could not load; using its full-image fallback: " + style.FacialLayoutPath, error);
            }
            _faces[style.FacialLayoutPath] = face;
        }
        face?.SetExpression(style.FacialExpression);
    }

    private bool TryDrawFace(SpriteBatchX spriteBatch, Vector2 center, float width, float height,
        in DialogueAvatarStyle style, Color color)
    {
        if (style.FacialLayoutPath == null || !_faces.TryGetValue(style.FacialLayoutPath, out var face) || face == null)
            return false;
        DrawCentered(spriteBatch, face.Texture, null, center, width, height, color, style.AvatarScale, style.AvatarOffsetPixels);
        return true;
    }

    public void UpdateFaceGaze(float dt, Vector2 pointer, bool allowPointerTracking, bool animate = true, bool mouthOpen = false)
    {
        FacialAvatarResources.ActiveRenderer = null;
        if (!_hasStyle || _style.FacialLayoutPath == null ||
            !_faces.TryGetValue(_style.FacialLayoutPath, out var face) || face == null)
            return;
        FacialAvatarResources.ActiveRenderer = animate ? face : null;
        var bounds = GetDimensions();
        float width = bounds.Width * _style.AvatarScale, height = bounds.Height * _style.AvatarScale;
        if (!UseExactBounds)
        {
            float scale = Math.Min(bounds.Width / face.Layout.Width, bounds.Height / face.Layout.Height) * _style.AvatarScale;
            width = face.Layout.Width * scale; height = face.Layout.Height * scale;
        }
        float left = bounds.X + (bounds.Width - width) * 0.5f + _style.AvatarOffsetPixels.X;
        float top = bounds.Y + (bounds.Height - height) * 0.5f + _style.AvatarOffsetPixels.Y;
        if (UseExactBounds)
        {
            left = MathF.Round(left); top = MathF.Round(top);
            width = Math.Max(1f, MathF.Round(width)); height = Math.Max(1f, MathF.Round(height));
        }
        var portrait = new DialogueCompositionRect(left, top, width, height);
        bool following = animate && allowPointerTracking && Visible &&
            DialogueLayoutMath.IsWithinMargin(portrait, pointer.X, pointer.Y, width * FacePointerMarginRatio);
        face.Update(dt, following, (pointer.X - left) / Math.Max(1f, width) * face.Layout.Width,
            (pointer.Y - top) / Math.Max(1f, height) * face.Layout.Height, animate, _isTyping, mouthOpen);
    }

    public void ResetFaceGaze()
    {
        foreach (var face in _faces.Values) face?.Reset();
        FacialAvatarResources.ActiveRenderer = null;
    }
}
