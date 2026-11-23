#nullable enable
using System;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UI.Core;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public sealed class AvatarEmoteIcon : LuxUIContainer
{
    private float _elapsed;

    public float MasterAlpha { get; set; } = 1f;

    public float AppearSeconds { get; set; } = 0.08f;
    public float FadeOutStartSeconds { get; set; } = 0.18f;
    public float LifetimeSeconds { get; set; } = 0.70f;

    public float TargetSizePixels { get; set; } = 56f;
    public Vector2 DriftPixels { get; set; } = new Vector2(26f, -30f);

    public Color Color { get; set; } = Color.White;

    public void Trigger()
    {
        _elapsed = 0f;
        Visible = true;
    }

    public void Stop()
    {
        _elapsed = 0f;
        Visible = false;
    }

    public override bool ContainsPoint(Vector2 point) => false;

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (!Visible)
            return;

        _elapsed += (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_elapsed >= Math.Max(0.01f, LifetimeSeconds))
        {
            Stop();
        }
    }

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        if (!Visible)
            return;

        float lifetime = Math.Max(0.01f, LifetimeSeconds);
        float t = MathHelper.Clamp(_elapsed / lifetime, 0f, 1f);

        float appear = MathHelper.Clamp(_elapsed / Math.Max(0.01f, AppearSeconds), 0f, 1f);
        float appearEase = UIEasing.SmootherStep(appear);

        float fadeOut = MathHelper.Clamp((_elapsed - FadeOutStartSeconds) / Math.Max(0.01f, lifetime - FadeOutStartSeconds), 0f, 1f);
        float fadeOutEase = UIEasing.SmootherStep(fadeOut);

        float alpha = appearEase * (1f - fadeOutEase) * MathHelper.Clamp(MasterAlpha, 0f, 1f);
        if (alpha <= 0.001f)
            return;

        float driftT = UIEasing.SmootherStep(t);
        Vector2 drift = DriftPixels * driftT;

        DynamicSpriteFont font = FontAssets.DeathText.Value;
        Vector2 glyphSize = font.MeasureString("!");
        float target = Math.Max(1f, TargetSizePixels);
        float baseScale = target / Math.Max(1f, glyphSize.Y);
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
            Utils.DrawBorderStringFourWay(spriteBatch.WrappedSpriteBatch, font, "!", pos.X, pos.Y,
                Color * alpha, Microsoft.Xna.Framework.Color.Black * alpha, glyphSize * .5f, scale);
        }
        finally
        {
            if (pushed)
                spriteBatch.Pop();
        }
    }

}
