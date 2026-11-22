using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics.NightmareNebula;

internal readonly record struct NightmareBackdropSprite(NightmareBackdropLayer Placement, Texture2D Texture);

/// <summary>Replaceable texture layers, composed in JSON order inside the borrowed world batch.</summary>
internal static class NightmareLivingWall
{
    internal static void Draw(SpriteBatch batch, ReadOnlySpan<NightmareBackdropSprite> sprites,
        Vector2 origin, Vector2 camera, float opacity, float time, bool mirrored,
        float effectIntensity, bool reducedFlashes)
    {
        if (opacity <= .001f)
            return;
        SpriteEffects flip = mirrored ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        foreach (NightmareBackdropSprite sprite in sprites)
        {
            NightmareBackdropLayer layer = sprite.Placement;
            Texture2D texture = sprite.Texture;
            if (!layer.Enabled || texture?.IsDisposed != false || layer.Opacity <= 0)
                continue;
            Vector2 position = origin + layer.WorldOffset(mirrored) - camera;
            Vector2 size = layer.DisplaySize;
            Vector2 scale = size / new Vector2(texture.Width, texture.Height);
            float alpha = Math.Clamp(opacity * layer.Opacity, 0f, 1f);
            if (!layer.Pulse)
            {
                batch.Draw(texture, position, null, Color.White * alpha, 0f, Vector2.Zero, scale, flip, 0);
                continue;
            }
            if (effectIntensity <= 0 || texture.Width < 2 || texture.Height < 2)
                continue;
            // Pulses are an optional independent texture, never baked into the artist's base layer.
            for (int i = 0; i < 4; i++)
            {
                int left = (i % 2) * texture.Width / 2, right = (i % 2 + 1) * texture.Width / 2;
                int top = (i / 2) * texture.Height / 2, bottom = (i / 2 + 1) * texture.Height / 2;
                Rectangle source = new(left, top, right - left, bottom - top);
                float breath = .5f + .5f * MathF.Sin(time * (reducedFlashes ? .27f : .43f) + i * 1.83f);
                float slow = .65f + .35f * MathF.Sin(time * .13f - i * .91f);
                float pulse = (.035f + breath * slow * .075f) * Math.Clamp(effectIntensity, 0f, 1.5f);
                if (reducedFlashes)
                    pulse *= .55f;
                float x = mirrored ? texture.Width - source.Right : source.X;
                Vector2 offset = new(x * scale.X, source.Y * scale.Y);
                batch.Draw(texture, position + offset, source, Color.White * (alpha * pulse), 0f, Vector2.Zero, scale, flip, 0);
            }
        }
    }
}