#nullable enable
using System;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UISystem.UICore;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat2.UI.Avatars;

public sealed class LayeredSpriteSheetDialogueAvatar : LuxUIContainer
{
    private DialogueAvatarStyle _style;
    private bool _hasStyle;

    private Asset<Texture2D>? _outerFrame;
    private Asset<Texture2D>? _idleSheet;
    private Asset<Texture2D>? _speakingSheet;

    private bool _isTyping;

    private int _idleFrame;
    private int _idleCounter;
    private int _speakingFrame;
    private int _speakingCounter;

    public Color Color { get; set; } = Color.White;

    public void ApplyStyle(in DialogueAvatarStyle style)
    {
        _style = style;
        _hasStyle = true;

        _outerFrame = string.IsNullOrWhiteSpace(style.OuterFrameTexturePath)
            ? null
            : ModContent.Request<Texture2D>(style.OuterFrameTexturePath, AssetRequestMode.AsyncLoad);

        _idleSheet = ModContent.Request<Texture2D>(style.IdleSpriteSheetTexturePath, AssetRequestMode.AsyncLoad);

        _speakingSheet = string.IsNullOrWhiteSpace(style.SpeakingSpriteSheetTexturePath)
            ? null
            : ModContent.Request<Texture2D>(style.SpeakingSpriteSheetTexturePath, AssetRequestMode.AsyncLoad);

        ResetAnimations();
    }

    public void SetTyping(bool isTyping)
    {
        if (_isTyping == isTyping)
            return;

        _isTyping = isTyping;
        if (_isTyping)
        {
            _speakingFrame = 0;
            _speakingCounter = 0;
        }
    }

    private void ResetAnimations()
    {
        _idleFrame = 0;
        _idleCounter = 0;
        _speakingFrame = 0;
        _speakingCounter = 0;
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (!_hasStyle)
            return;

        bool speakingActive = _isTyping && _speakingSheet != null;
        if (speakingActive)
        {
            Advance(ref _speakingCounter, ref _speakingFrame, _style.SpeakingFrameTime, _speakingSheet, _style.FrameWidth);
        }
        else
        {
            Advance(ref _idleCounter, ref _idleFrame, _style.IdleFrameTime, _idleSheet, _style.FrameWidth);
        }
    }

    private static void Advance(ref int counter, ref int frame, int frameTime, Asset<Texture2D>? sheet, int frameWidth)
    {
        if (sheet == null || !sheet.IsLoaded)
            return;

        int frames = GetFrameCount(sheet.Value, frameWidth);
        if (frames <= 1)
            return;

        counter++;
        if (counter < frameTime)
            return;

        counter = 0;
        frame = (frame + 1) % frames;
    }

    private static int GetFrameCount(Texture2D texture, int frameWidth)
    {
        if (texture == null)
            return 0;

        if (frameWidth <= 0)
            return 1;

        return Math.Max(1, texture.Width / frameWidth);
    }

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        if (!_hasStyle || _idleSheet == null || !_idleSheet.IsLoaded)
            return;

        var dims = GetDimensions();
        Vector2 destCenter = new Vector2(dims.X + dims.Width * 0.5f, dims.Y + dims.Height * 0.5f);

        if (_outerFrame != null && _outerFrame.IsLoaded)
        {
            DrawCentered(spriteBatch, _outerFrame.Value, null, destCenter, dims.Width, dims.Height, Color, 1f, _style.OuterFrameOffsetPixels);
        }

        bool speakingActive = _isTyping && _speakingSheet != null && _speakingSheet.IsLoaded;
        var sheet = speakingActive ? _speakingSheet! : _idleSheet;
        int frameWidth = _style.FrameWidth;
        int frameHeight = _style.FrameHeight;
        int frames = GetFrameCount(sheet.Value, frameWidth);
        int frameIndex = speakingActive ? _speakingFrame : _idleFrame;
        frameIndex = frames > 0 ? (frameIndex % frames) : 0;

        var src = new Rectangle(frameIndex * frameWidth, 0, Math.Min(frameWidth, sheet.Value.Width), Math.Min(frameHeight, sheet.Value.Height));
        DrawCentered(spriteBatch, sheet.Value, src, destCenter, dims.Width, dims.Height, Color, _style.AvatarScale, _style.AvatarOffsetPixels);
    }

    private static void DrawCentered(
        SpriteBatchX spriteBatch,
        Texture2D texture,
        Rectangle? srcRect,
        Vector2 destCenter,
        float destWidth,
        float destHeight,
        Color color,
        float extraScale,
        Vector2 extraOffsetPixels)
    {
        Rectangle src = srcRect ?? new Rectangle(0, 0, texture.Width, texture.Height);
        if (src.Width <= 0 || src.Height <= 0)
            return;

        float scale = MathF.Min(destWidth / src.Width, destHeight / src.Height);
        scale = MathF.Max(0.0001f, scale) * MathF.Max(0.0001f, extraScale);

        Vector2 origin = new Vector2(src.Width * 0.5f, src.Height * 0.5f);
        spriteBatch.Draw(texture, destCenter + extraOffsetPixels, src, color, 0f, origin, scale, SpriteEffects.None, 0f);
    }
}
