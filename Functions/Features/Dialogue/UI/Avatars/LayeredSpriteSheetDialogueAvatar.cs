#nullable enable
using System;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UI.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Dialogue.UI.Avatars;

public sealed class LayeredSpriteSheetDialogueAvatar : LuxUIContainer
{
    private DialogueAvatarStyle _style;
    private bool _hasStyle;

    private DialogueAvatarStyle _previousStyle;
    private bool _hasPreviousStyle;

    private Asset<Texture2D>? _outerFrame;
    private Asset<Texture2D>? _idleSheet;
    private Asset<Texture2D>? _speakingSheet;

    private Asset<Texture2D>? _previousOuterFrame;
    private Asset<Texture2D>? _previousIdleSheet;
    private Asset<Texture2D>? _previousSpeakingSheet;

    private bool _isTyping;

    private int _idleFrame;
    private int _idleCounter;
    private int _speakingFrame;
    private int _speakingCounter;

    private int _previousIdleFrame;
    private int _previousSpeakingFrame;

    private int _styleTransitionTicksLeft;

    public Color Color { get; set; } = Color.White;

    public int StyleTransitionTicks { get; set; } = 18;

    public void ApplyStyle(in DialogueAvatarStyle style)
    {
        bool shouldTransition =
            _hasStyle &&
            StyleTransitionTicks > 0 &&
            (!string.Equals(_style.IdleSpriteSheetTexturePath, style.IdleSpriteSheetTexturePath, StringComparison.Ordinal) ||
             !string.Equals(_style.SpeakingSpriteSheetTexturePath, style.SpeakingSpriteSheetTexturePath, StringComparison.Ordinal));

        if (shouldTransition)
        {
            _previousStyle = _style;
            _hasPreviousStyle = true;

            _previousOuterFrame = _outerFrame;
            _previousIdleSheet = _idleSheet;
            _previousSpeakingSheet = _speakingSheet;

            _previousIdleFrame = _idleFrame;
            _previousSpeakingFrame = _speakingFrame;

            _styleTransitionTicksLeft = StyleTransitionTicks;
        }
        else
        {
            _hasPreviousStyle = false;
            _previousOuterFrame = null;
            _previousIdleSheet = null;
            _previousSpeakingSheet = null;
            _styleTransitionTicksLeft = 0;
        }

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

        if (_styleTransitionTicksLeft > 0)
        {
            bool currentReady = _idleSheet != null && _idleSheet.IsLoaded;
            if (currentReady)
            {
                _styleTransitionTicksLeft--;
                if (_styleTransitionTicksLeft <= 0)
                {
                    _hasPreviousStyle = false;
                    _previousOuterFrame = null;
                    _previousIdleSheet = null;
                    _previousSpeakingSheet = null;
                }
            }
        }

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
        bool currentReady = _hasStyle && _idleSheet != null && _idleSheet.IsLoaded;
        bool previousReady = _hasPreviousStyle && _previousIdleSheet != null && _previousIdleSheet.IsLoaded;

        if (!currentReady && !previousReady)
            return;

        var dims = GetDimensions();
        Vector2 destCenter = new Vector2(dims.X + dims.Width * 0.5f, dims.Y + dims.Height * 0.5f);

        var frame = _outerFrame;
        if ((frame == null || !frame.IsLoaded) && _previousOuterFrame != null && _previousOuterFrame.IsLoaded)
            frame = _previousOuterFrame;

        if (frame != null && frame.IsLoaded)
        {
            Vector2 frameOffset = currentReady ? _style.OuterFrameOffsetPixels : _previousStyle.OuterFrameOffsetPixels;
            DrawCentered(spriteBatch, frame.Value, null, destCenter, dims.Width, dims.Height, Color, 1f, frameOffset);
        }

        float transitionProgress = 1f;
        if (_styleTransitionTicksLeft > 0 && StyleTransitionTicks > 0 && currentReady && previousReady)
            transitionProgress = 1f - (_styleTransitionTicksLeft / (float)StyleTransitionTicks);

        if (_styleTransitionTicksLeft > 0 && previousReady)
        {
            float oldAlpha = currentReady ? MathHelper.Clamp(1f - transitionProgress, 0f, 1f) : 1f;
            DrawAvatar(spriteBatch, destCenter, dims.Width, dims.Height, _previousStyle, _previousIdleSheet, _previousSpeakingSheet, _previousIdleFrame, _previousSpeakingFrame, Color * oldAlpha);
        }

        if (currentReady)
        {
            float newAlpha = (_styleTransitionTicksLeft > 0 && previousReady) ? MathHelper.Clamp(transitionProgress, 0f, 1f) : 1f;
            DrawAvatar(spriteBatch, destCenter, dims.Width, dims.Height, _style, _idleSheet, _speakingSheet, _idleFrame, _speakingFrame, Color * newAlpha);
        }
    }

    private void DrawAvatar(
        SpriteBatchX spriteBatch,
        Vector2 destCenter,
        float destWidth,
        float destHeight,
        in DialogueAvatarStyle style,
        Asset<Texture2D>? idleSheet,
        Asset<Texture2D>? speakingSheet,
        int idleFrame,
        int speakingFrame,
        Color color)
    {
        if (idleSheet == null || !idleSheet.IsLoaded)
            return;

        bool speakingActive = _isTyping && speakingSheet != null && speakingSheet.IsLoaded;
        var sheet = speakingActive ? speakingSheet! : idleSheet;

        int frameWidth = style.FrameWidth;
        int frameHeight = style.FrameHeight;
        int frames = GetFrameCount(sheet.Value, frameWidth);
        int frameIndex = speakingActive ? speakingFrame : idleFrame;
        frameIndex = frames > 0 ? (frameIndex % frames) : 0;

        var src = new Rectangle(frameIndex * frameWidth, 0, Math.Min(frameWidth, sheet.Value.Width), Math.Min(frameHeight, sheet.Value.Height));
        DrawCentered(spriteBatch, sheet.Value, src, destCenter, destWidth, destHeight, color, style.AvatarScale, style.AvatarOffsetPixels);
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
