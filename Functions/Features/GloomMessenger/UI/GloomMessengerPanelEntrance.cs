using System;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace Luxcinder.Functions.Features.GloomMessenger.UI;

internal sealed class GloomMessengerPanelEntrance
{
    internal const float Duration = .22f;

    private GloomMessengerSelection _selection;
    private float _elapsed;

    internal bool IsActive => _selection.Page != GloomMessengerPage.None;
    internal float Progress => Math.Clamp(_elapsed / Duration, 0f, 1f);
    internal float TitleOpacity => Ramp(.46f, .81f);
    internal float ContentOpacity => Ramp(.55f, .93f);

    internal void Start(GloomMessengerSelection selection)
    {
        _selection = selection;
        _elapsed = 0f;
    }

    internal void Update(float delta)
    {
        if (!IsActive)
            return;

        _elapsed += delta;
        if (_elapsed >= Duration)
            Reset();
    }

    internal void Reset() => _selection = default;

    internal void PushPanel(SpriteBatchX batch, Effect effect, Rectangle panel, float uiScale, float time)
    {
        SetMaterial(batch, effect, panel, uiScale, time);
        effect.CurrentTechnique = effect.Techniques["RevealPanel"];
        batch.Push(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
    }

    internal void DrawFog(SpriteBatchX batch, GloomMessengerMenu menu, Effect effect, Rectangle panel, float uiScale, float time)
    {
        Vector2 seed = SetMaterial(batch, effect, panel, uiScale, time);
        menu.BindGlyphMask(effect);
        effect.CurrentTechnique = effect.Techniques["SpreadMist"];
        // Allow room for both the enlarged seed cloud and its outer wisps.
        int halfWidth = (int)MathF.Ceiling(GloomMessengerMenu.MistWidth * _selection.Scale * 1.08f);
        int halfHeight = (int)MathF.Ceiling(GloomMessengerMenu.MistHeight * _selection.Scale * 1.25f);
        Rectangle origin = new((int)MathF.Floor(seed.X) - halfWidth, (int)MathF.Floor(seed.Y) - halfHeight,
            halfWidth * 2 + 2, halfHeight * 2 + 2);
        Rectangle shiftedOrigin = origin;
        shiftedOrigin.Offset((int)((panel.Center.X - seed.X) * .24f), (int)((panel.Center.Y - seed.Y) * .24f));
        Rectangle footprint = Rectangle.Union(panel, Rectangle.Union(origin, shiftedOrigin));
        footprint.Inflate(32, 32);
        var viewport = batch.GraphicsDevice.Viewport;
        footprint = Rectangle.Intersect(footprint, new Rectangle(0, 0,
            (int)MathF.Ceiling(viewport.Width / uiScale), (int)MathF.Ceiling(viewport.Height / uiScale)));
        Texture previousTexture = batch.GraphicsDevice.Textures[1];
        SamplerState previousSampler = batch.GraphicsDevice.SamplerStates[1];
        batch.Push(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
        try
        {
            batch.WrappedSpriteBatch.Draw(TextureAssets.MagicPixel.Value, footprint, Color.White);
        }
        finally
        {
            batch.Pop();
            batch.GraphicsDevice.Textures[1] = previousTexture;
            batch.GraphicsDevice.SamplerStates[1] = previousSampler;
        }

        float textOpacity = _selection.Opacity * (1f - Ramp(.12f, .52f));
        if (textOpacity > .01f)
            GloomMessengerMenu.DrawLabel(batch.WrappedSpriteBatch, FontAssets.MouseText.Value,
                _selection.Index, seed, _selection.Scale, textOpacity, _selection.Focus);
    }

    private Vector2 SetMaterial(SpriteBatchX batch, Effect effect, Rectangle panel, float uiScale, float time)
    {
        Viewport viewport = batch.GraphicsDevice.Viewport;
        Vector2 seed = Vector2.Clamp(_selection.Center, Vector2.Zero,
            new Vector2(viewport.Width / uiScale, viewport.Height / uiScale));
        Vector2 size = new Vector2(GloomMessengerMenu.MistWidth, GloomMessengerMenu.MistHeight) * _selection.Scale;
        Vector2 axes = Vector2.Max(new Vector2(panel.Width * .73f, panel.Height * .85f), size);
        Vector2 nearCorner = new(panel.Left, panel.Top);
        Vector2 farCorner = new(panel.Right, panel.Bottom);
        var farthestX = Math.Max(Math.Abs(seed.X - nearCorner.X), Math.Abs(seed.X - farCorner.X));
        var farthestY = Math.Max(Math.Abs(seed.Y - nearCorner.Y), Math.Abs(seed.Y - farCorner.Y));
        float distance = (new Vector2(farthestX, farthestY) / axes).Length();

        GloomMessengerMenu.SetTransform(effect, viewport, uiScale);
        effect.Parameters["uPanelBox"].SetValue(new Vector4(panel.X, panel.Y, panel.Width, panel.Height));
        effect.Parameters["uSeedBox"].SetValue(new Vector4(seed.X, seed.Y, size.X, size.Y));
        effect.Parameters["uAccent"].SetValue(_selection.Accent.ToVector3());
        effect.Parameters["uMotion"].SetValue(new Vector4(time, 1f, 0f, _selection.Index));
        effect.Parameters["uSpread"].SetValue(new Vector4(Progress, distance, _selection.Opacity, _selection.Focus));
        return seed;
    }

    private float Ramp(float start, float end) =>
        MathHelper.SmoothStep(0f, 1f, Math.Clamp((Progress - start) / (end - start), 0f, 1f));
}
