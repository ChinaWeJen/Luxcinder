#nullable enable
using System;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UISystem.UICore;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;

namespace Luxcinder.Functions.NPCChat2.UI;

public sealed class AvatarEmoteIcon : LuxUIContainer
{
    private Asset<Texture2D>? _texture;
    private float _elapsed;

    public float MasterAlpha { get; set; } = 1f;

    public float AppearSeconds { get; set; } = 0.08f;
    public float FadeOutStartSeconds { get; set; } = 0.18f;
    public float LifetimeSeconds { get; set; } = 0.70f;

    public float TargetSizePixels { get; set; } = 56f;
    public Vector2 DriftPixels { get; set; } = new Vector2(26f, -30f);

    public Color Color { get; set; } = Color.White;

    public void Trigger(Asset<Texture2D> texture)
    {
        _texture = texture;
        _elapsed = 0f;
        Visible = true;
    }

    public void Stop()
    {
        _texture = null;
        _elapsed = 0f;
        Visible = false;
    }

    public override bool ContainsPoint(Vector2 point) => false;

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (!Visible || _texture == null)
            return;

        _elapsed += (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_elapsed >= Math.Max(0.01f, LifetimeSeconds))
        {
            Stop();
        }
    }

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        if (!Visible || _texture == null || !_texture.IsLoaded)
            return;

        float lifetime = Math.Max(0.01f, LifetimeSeconds);
        float t = MathHelper.Clamp(_elapsed / lifetime, 0f, 1f);

        float appear = MathHelper.Clamp(_elapsed / Math.Max(0.01f, AppearSeconds), 0f, 1f);
        float appearEase = SmootherStep01(appear);

        float fadeOut = MathHelper.Clamp((_elapsed - FadeOutStartSeconds) / Math.Max(0.01f, lifetime - FadeOutStartSeconds), 0f, 1f);
        float fadeOutEase = SmootherStep01(fadeOut);

        float alpha = appearEase * (1f - fadeOutEase) * MathHelper.Clamp(MasterAlpha, 0f, 1f);
        if (alpha <= 0.001f)
            return;

        float driftT = SmootherStep01(t);
        Vector2 drift = DriftPixels * driftT;

        Texture2D tex = _texture.Value;
        float target = Math.Max(1f, TargetSizePixels);
        float baseScale = target / Math.Max(1f, Math.Max(tex.Width, tex.Height));
        float scale = baseScale * (0.86f + 0.14f * appearEase);

        var dims = GetDimensions();
        Vector2 pos = new Vector2(dims.X, dims.Y) + drift;
        pos = pos.Floor();

        bool pushed = false;
        if (!ReferenceEquals(spriteBatch.CurrentState.SamplerState, SamplerState.PointClamp))
        {
            spriteBatch.PushWithSamplerState(SamplerState.PointClamp);
            pushed = true;
        }

        try
        {
            spriteBatch.Draw(tex, pos, null, Color * alpha, 0f, tex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        }
        finally
        {
            if (pushed)
                spriteBatch.Pop();
        }
    }

    private static float SmootherStep01(float x)
    {
        x = MathHelper.Clamp(x, 0f, 1f);
        return x * x * x * (x * (x * 6f - 15f) + 10f);
    }
}

