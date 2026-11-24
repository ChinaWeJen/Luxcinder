using System;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.GloomMessenger.UI;

internal enum GloomMessengerPage
{
    None,
    FatePerception,
    Memories,
    Construction,
}

internal readonly record struct GloomMessengerSelection(
    GloomMessengerPage Page, Vector2 Center, float Scale, Color Accent, int Index, float Focus, float Opacity);

internal sealed class GloomMessengerMenu
{
    internal const int MistWidth = 224;
    internal const int MistHeight = 100;
    private const string LabelRoot = "Mods.Luxcinder.GloomMessenger.";
    private readonly record struct Option(GloomMessengerPage Page, string LabelKey, Color Color);

    private static readonly Option[] Options =
    {
        new(GloomMessengerPage.FatePerception, "Records.FatePerceptionTitle", new Color(179, 148, 111)),
        new(GloomMessengerPage.Memories, "Records.MemoriesTitle", new Color(155, 143, 193)),
        new(GloomMessengerPage.Construction, "Construction.Title", new Color(108, 169, 153)),
    };

    private readonly float[] _focus = new float[Options.Length];
    private readonly string[] _maskLabels = new string[Options.Length];
    private Asset<Effect> _shader;
    private RenderTarget2D _glyphMask;
    private DynamicSpriteFont _maskFont;
    private float _progress;
    private float _releaseProgress;
    private int _hover = -1;
    private int _released = -1;

    internal bool IsHeld { get; private set; }
    internal bool IsOpen { get; private set; }
    internal bool IsVisible => _progress > 0.003f;
    internal int HoveredOption => _hover;
    internal Effect Shader => _shader?.IsLoaded == true ? _shader.Value : null;

    internal void Load() => _shader = ModContent.Request<Effect>(
        "Luxcinder/Assets/Shaders/GloomMessengerMenu", AssetRequestMode.ImmediateLoad);

    internal void Unload()
    {
        _shader = null;
        RenderTarget2D glyphMask = _glyphMask;
        _glyphMask = null;
        if (glyphMask != null)
            Main.QueueMainThreadAction(glyphMask.Dispose);
        _maskFont = null;
        Array.Clear(_maskLabels);
    }

    internal void Begin(bool held = true)
    {
        IsHeld = held;
        IsOpen = true;
        _hover = -1;
        _released = -1;
    }

    internal void Update(float dt, GloomMessengerMenuLayout layout, Vector2 mouse, int keyboardChoice = -1)
    {
        float closeRate = _released >= 0 ? _releaseProgress / .07f : 6.5f;
        _progress = IsOpen ? Math.Min(1f, _progress + dt * 5.8f) : Math.Max(0f, _progress - dt * closeRate);
        if (IsOpen)
            _hover = keyboardChoice >= 0 ? keyboardChoice : layout.HitTest(mouse, _progress);

        for (int i = 0; i < Options.Length; i++)
        {
            bool hovered = i == _hover;
            float response = 1f - MathF.Exp(-dt * (hovered ? 27f : 16f));
            _focus[i] = MathHelper.Lerp(_focus[i], hovered ? 1f : 0f, response);
        }
    }

    internal GloomMessengerSelection Release(GloomMessengerMenuLayout layout, Vector2 mouse, bool keepOpen = false)
        => Select(layout, HitTest(layout, mouse), keepOpen);

    internal GloomMessengerSelection Select(GloomMessengerMenuLayout layout, int choice, bool keepOpen = false)
    {
        IsHeld = false;
        _released = choice;
        IsOpen = _released < 0 && keepOpen;
        _hover = -1;
        if (_released < 0)
            return default;

        Option option = Options[_released];
        _releaseProgress = Math.Max(_progress, .01f);
        float reveal = Math.Max(.42f, GloomMessengerMenuLayout.Reveal(_released, _progress));
        return new(option.Page, layout.Center(_released), layout.Scale, option.Color,
            _released, _focus[_released], reveal);
    }

    internal void Cancel()
    {
        IsHeld = false;
        IsOpen = false;
        _hover = -1;
        _released = -1;
    }

    internal void Reset()
    {
        Cancel();
        _progress = 0f;
        Array.Clear(_focus);
    }

    internal int HitTest(GloomMessengerMenuLayout layout, Vector2 mouse) => layout.HitTest(mouse, _progress);

    internal static GloomMessengerPage PageAt(int index) => Options[index].Page;
    internal static Color Accent(GloomMessengerPage page) => Options[(int)page - 1].Color;
    internal static string PageLabel(GloomMessengerPage page) => Label((int)page - 1);

    internal void Draw(SpriteBatchX batch, GloomMessengerMenuLayout layout, float uiScale, float time)
    {
        Effect effect = Shader;
        if (!IsVisible || effect == null)
            return;

        DrawMist(batch, effect, layout, uiScale, time);
        DrawLabels(batch.WrappedSpriteBatch, FontAssets.MouseText.Value, layout);
    }

    internal void PrepareGlyphMask(SpriteBatch batch, DynamicSpriteFont font)
    {
        GraphicsDevice device = batch.GraphicsDevice;
        bool allocated = _glyphMask?.IsDisposed == false && _glyphMask.GraphicsDevice == device;
        bool unchanged = allocated && _maskFont == font;
        for (int i = 0; i < Options.Length && unchanged; i++)
            unchanged = _maskLabels[i] == Label(i);
        if (unchanged)
            return;

        foreach (RenderTargetBinding binding in device.GetRenderTargets())
            if (binding.RenderTarget is RenderTarget2D target && target.RenderTargetUsage == RenderTargetUsage.DiscardContents)
                return;

        using var state = new VfxDeviceState(device, true);
        device.Textures[1] = null;
        if (!allocated)
        {
            _glyphMask?.Dispose();
            _glyphMask = new RenderTarget2D(device, MistWidth, MistHeight * Options.Length,
                false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }

        device.SetRenderTarget(_glyphMask);
        device.Clear(Color.Transparent);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
        try
        {
            for (int i = 0; i < Options.Length; i++)
            {
                string label = _maskLabels[i] = Label(i);
                Vector2 size = font.MeasureString(label);
                float scale = LabelScale(size);
                Vector2 center = new(MistWidth * .5f, MistHeight * (i + .5f) + 7f * scale);
                batch.DrawString(font, label, center, Color.White, 0f, size * .5f,
                    scale, SpriteEffects.None, 0f);
            }
        }
        finally
        {
            batch.End();
        }
        _maskFont = font;
    }

    internal void BindGlyphMask(Effect effect)
    {
        bool ready = _glyphMask?.IsDisposed == false;
        effect.Parameters["uGlyphAtlas"].SetValue(ready ? _glyphMask : TextureAssets.MagicPixel.Value);
        effect.Parameters["uGlyphMaskReady"].SetValue(ready ? 1f : 0f);
    }

    internal void DrawMist(SpriteBatchX batch, Effect effect, GloomMessengerMenuLayout layout, float uiScale, float time)
    {
        SetTransform(effect, batch.GraphicsDevice.Viewport, uiScale);
        BindGlyphMask(effect);
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        effect.CurrentTechnique = effect.Techniques["Mist"];
        Vector2 pixelSize = new(pixel.Width, pixel.Height);
        Vector2 size = new Vector2(MistWidth, MistHeight) * layout.Scale;
        Texture previousTexture = batch.GraphicsDevice.Textures[1];
        SamplerState previousSampler = batch.GraphicsDevice.SamplerStates[1];
        batch.Push(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
        try
        {
            for (int i = 0; i < Options.Length; i++)
            {
                float opacity = DrawOpacity(i);
                if (i == _released || opacity <= 0f)
                    continue;

                Vector2 center = layout.Center(i);
                effect.Parameters["uAccent"].SetValue(Options[i].Color.ToVector3());
                effect.Parameters["uMotion"].SetValue(new Vector4(time, opacity, _focus[i], i));
                batch.WrappedSpriteBatch.Draw(pixel, center, null, Color.White, 0f,
                    pixelSize * 0.5f, size / pixelSize, SpriteEffects.None, 0f);
            }
        }
        finally
        {
            batch.Pop();
            batch.GraphicsDevice.Textures[1] = previousTexture;
            batch.GraphicsDevice.SamplerStates[1] = previousSampler;
        }
    }

    internal void DrawLabels(SpriteBatch batch, DynamicSpriteFont font, GloomMessengerMenuLayout layout)
    {
        for (int i = 0; i < Options.Length; i++)
        {
            float opacity = DrawOpacity(i);
            if (i == _released || opacity < 0.01f)
                continue;

            DrawLabel(batch, font, i, layout.Center(i), layout.Scale, opacity, _focus[i]);
        }
    }

    internal static void DrawLabel(SpriteBatch batch, DynamicSpriteFont font, int index,
        Vector2 center, float layoutScale, float opacity, float focus)
    {
        string label = Label(index);
        Vector2 size = font.MeasureString(label);
        float scale = LabelScale(size) * layoutScale;
        Color text = Color.Lerp(new Color(225, 222, 238), new Color(255, 251, 232), focus);
        Utils.DrawBorderStringFourWay(batch, font, label, center.X, center.Y + 7f * scale,
            text * opacity, new Color(12, 8, 20) * opacity, size * 0.5f, scale);
    }

    internal static void SetTransform(Effect effect, Viewport viewport, float uiScale) =>
        effect.Parameters["MatrixTransform"].SetValue(Matrix.CreateScale(uiScale) *
            Matrix.CreateOrthographicOffCenter(0, viewport.Width, viewport.Height, 0, 0, 1));

    private static string Label(int index) => Language.GetTextValue(LabelRoot + Options[index].LabelKey);

    private static float LabelScale(Vector2 size) => Math.Min(0.92f, 135f / Math.Max(size.X, 1f));

    private float DrawProgress => _released >= 0 ? _releaseProgress : _progress;

    private float DrawOpacity(int index)
    {
        float reveal = GloomMessengerMenuLayout.Reveal(index, DrawProgress);
        return _released >= 0 ? reveal * MathHelper.SmoothStep(0f, 1f, _progress / _releaseProgress) : reveal;
    }
}
