using Luxcinder.Content.MainDialogueSystem.UI.Portraits;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using ReLogic.Content;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public partial class DialogueUIState
{
    private const float PanelWidthPercent = 0.5f;
    private const float PanelStableWidthPercent = 0.42f;
    private const float PanelMaxWidth = 600f;
    private const float PanelMinWidth = 220f;
    private const float PanelPadding = 24f;
    private const int PanelCornerSize = 32;
    private const float OptionHeight = 36f;
    private const float OptionSpacing = 8f;
    private const float AvatarSize = 144f;
    private const float HeaderSpacing = 12f;

    private const float PanelShiftLeftPercentOfWidth = 0f;
    private const float PanelAnchorOffsetFromNpcY = 120f;
    private const float PanelExtraOffsetY = 0f;

    private const float HeaderBottomLineBaseOffsetFromPanelTop = -32f;
    private const float HeaderShiftDownPercentOfAvatar = 0.30f;
    private const float LayeredHeaderShiftUpPercentOfAvatar = 0.10f;

    private const float DialogueTextOffsetY = 5f;
    private const int DialogueStableMinLines = 3;

    private const float PanelSpringStrength = 120f;
    private const float PanelSpringDamping = 24f;

    private bool _layoutInsetsInitialized;
    private float _layoutInsetXApplied;
    private float _layoutExtraTopApplied;
    private float _layoutExtraOptionsTopApplied;
    private bool _panelWidthInitialized;
    private float _panelWidth;
    private float _panelWidthVelocity;
    private bool _optionsDetached;

    private DialogueLayoutStyle GetLayoutStyle()
        => PortraitResolver.GetLayoutStyle(GetCurrentDialogueNpc(), GetCurrentScriptSourcePath());

    private void UpdateLayout(float dt)
    {
        _targetNPC = GetCurrentDialogueNpc();
        if (_targetNPC == null)
            return;

        Vector2 npcScreenPos = _targetNPC.Center - Main.screenPosition;
        Vector2 npcUIPos = Vector2.Transform(npcScreenPos, Main.GameViewMatrix.ZoomMatrix);
        npcUIPos = Vector2.Transform(npcUIPos, Matrix.Invert(Main.UIScaleMatrix));

        string scriptSourcePath = GetCurrentScriptSourcePath();
        DialogueHeaderStyle headerStyle = PortraitResolver.GetHeaderStyle(_targetNPC, scriptSourcePath);
        DialogueLayoutStyle layoutStyle = PortraitResolver.GetLayoutStyle(_targetNPC, scriptSourcePath);
        ApplyOptionsLayoutMode(layoutStyle);
        string panelTexturePath = PortraitResolver.GetDialoguePanelTexturePath(_targetNPC, scriptSourcePath);
        if (!string.Equals(_panelTexturePath, panelTexturePath, StringComparison.Ordinal))
        {
            _panel.SetTexture(ModContent.Request<Texture2D>(panelTexturePath, AssetRequestMode.AsyncLoad));
            _panelTexturePath = panelTexturePath;
        }
        if (layoutStyle.ReferenceComposition != null)
        {
            UpdateReferenceComposition(layoutStyle, headerStyle, dt);
            return;
        }

        RestoreFlowComposition();
        _referenceAvatarFrame.Visible = false;
        _layeredAvatar.UseExactBounds = false;
        _optionsContainer.UseReferencePositions = false;
        _panel.ScaleTextureToFit = false;
        _panel.HitTestTextureAlpha = false;
        _panel.HitTestRotation = 0f;
        _panel.Height.SetAuto(true);
        _panel.UseCenterStretch = PortraitResolver.UseCenterStretchPanel(_targetNPC, scriptSourcePath);
        _panel.OverflowHidden = !layoutStyle.AnimateEntryMotion || _entryFrame.IsComplete;
        _panel.AssetScale = layoutStyle.PanelAssetScale;
        _panel.HorizontalEndCapPixels = layoutStyle.PanelHorizontalEndCapPixels;
        _panel.SetPadding(layoutStyle.PanelPadding);
        _dialogueTextSizer.MinimumTargetOuterHeight = DialogueFontSystem.Font.LineSpacing *
            DialogueFontSystem.UiScale * layoutStyle.DialogueMinimumLines;
        _dialogueText.SizeToTypewriterVisibleText = layoutStyle.AnimatePanelToTypewriterText;

        float screenWidth = Main.screenWidth / Main.UIScale;
        float targetPanelWidth = layoutStyle.UseFixedScreenComposition
            ? DialogueLayoutMath.CalculateFixedPanelWidth(
                screenWidth,
                layoutStyle.PanelLeftScreenPercent,
                layoutStyle.PanelMinWidth,
                layoutStyle.PanelMaxWidth,
                layoutStyle.PanelWidthScreenPercent,
                layoutStyle.PanelPadding,
                headerStyle.ContentInsetX,
                layoutStyle.AnimatePanelToTypewriterText,
                MeasureLineWidth(_typewriter.GetVisibleTextWithLookahead(layoutStyle.PanelTypewriterLookaheadTextElements)))
            : CalculatePanelWidth(screenWidth, headerStyle.ContentInsetX, includeOptions: true);
        float panelWidth = UpdatePanelWidth(targetPanelWidth, dt);
        if (layoutStyle.UseFixedScreenComposition && layoutStyle.AnimatePanelToTypewriterText)
        {
            float visibleTextWidth = DialogueLayoutMath.CalculateFixedPanelWidth(
                screenWidth,
                layoutStyle.PanelLeftScreenPercent,
                layoutStyle.PanelMinWidth,
                layoutStyle.PanelMaxWidth,
                layoutStyle.PanelWidthScreenPercent,
                layoutStyle.PanelPadding,
                headerStyle.ContentInsetX,
                true,
                MeasureLineWidth(_typewriter.VisibleText));
            panelWidth = Math.Max(panelWidth, visibleTextWidth);
            (float minWidth, float maxWidth) = DialogueLayoutMath.GetFixedPanelWidthBounds(
                screenWidth,
                layoutStyle.PanelLeftScreenPercent,
                layoutStyle.PanelMinWidth,
                layoutStyle.PanelMaxWidth);
            panelWidth = Math.Clamp(panelWidth, minWidth, maxWidth);
        }

        panelWidth = MathF.Round(panelWidth);
        _panel.Width.Set(panelWidth, 0);

        float detachedOptionWidth = 0f;
        if (layoutStyle.UseDetachedOptionPanels)
        {
            detachedOptionWidth = CalculateDetachedOptionWidth(screenWidth, layoutStyle);
            _optionsSizer.Width.Set(detachedOptionWidth, 0f);
            _optionsSizer.MarginTop = 0f;
        }

        ApplyDialogueInsets(headerStyle.ContentInsetX, headerStyle.DialogueExtraTop, headerStyle.OptionsExtraTop);
        _dialogueTextSizer.UseSpring = !layoutStyle.AnimatePanelToTypewriterText;
        _dialogueTextSizer.SmoothDurationSeconds = layoutStyle.PanelHeightAnimationSeconds;
        _dialogueTextSizer.UseWholePixels = layoutStyle.UseFixedScreenComposition;
        _dialogueTextSizer.Advance(dt);
        _optionsSizer.UseWholePixels = layoutStyle.UseFixedScreenComposition;
        _optionsSizer.Advance(dt);

        float panelX;
        float panelY;
        if (layoutStyle.UseFixedScreenComposition)
        {
            panelX = screenWidth * layoutStyle.PanelLeftScreenPercent;
            panelY = (Main.screenHeight / Main.UIScale) * layoutStyle.PanelTopScreenPercent + _slideOffset;
        }
        else
        {
            panelX = npcUIPos.X - panelWidth / 2f;
            panelY = npcUIPos.Y + PanelAnchorOffsetFromNpcY + _slideOffset + PanelExtraOffsetY;
            panelX -= panelWidth * PanelShiftLeftPercentOfWidth;
        }

        float fixedAvatarX = panelX + layoutStyle.AvatarOffsetFromPanel.X;
        float fixedAvatarY = panelY + layoutStyle.AvatarOffsetFromPanel.Y;

        float uiScreenHeight = Main.screenHeight / Main.UIScale;
        float panelHeightForClamp = _panel.ResolvedOuterHeight;
        if (layoutStyle.UseFixedScreenComposition && panelHeightForClamp > 1f)
        {
            float maxPanelX = screenWidth - panelWidth - 10f;
            panelX = Math.Clamp(panelX, 10f, Math.Max(10f, maxPanelX));

            float optionsHeight = layoutStyle.UseDetachedOptionPanels && !layoutStyle.OptionPanelsToRight
                ? _optionsSizer.ResolvedOuterHeight
                : 0f;
            panelY = DialogueLayoutMath.ClampPanelTop(
                panelY,
                uiScreenHeight,
                panelHeightForClamp,
                layoutStyle.OptionsOffsetFromPanelBottom,
                optionsHeight);
        }

        if (panelHeightForClamp > 1f)
            panelY = Math.Clamp(panelY, 10f, uiScreenHeight - panelHeightForClamp - 10f);

        panelX = Math.Clamp(panelX, 10f, screenWidth - panelWidth - 10f);
        panelX = MathF.Round(panelX);
        panelY = MathF.Round(panelY);

        _panel.Left.Set(panelX, 0);
        _panel.Top.Set(panelY, 0);
        _dialoguePanelMotion.Rotation = layoutStyle.AnimateEntryMotion ? _entryFrame.PanelRotation : 0f;
        _dialoguePanelMotion.Pivot = new Vector2(
            panelX,
            panelY + Math.Max(1f, _panel.ResolvedOuterHeight) * 0.75f);

        _legacyAvatar.Width.Set(layoutStyle.AvatarSize.X, 0f);
        _legacyAvatar.Height.Set(layoutStyle.AvatarSize.Y, 0f);
        _layeredAvatar.Width.Set(layoutStyle.AvatarSize.X, 0f);
        _layeredAvatar.Height.Set(layoutStyle.AvatarSize.Y, 0f);
        _legacyAvatar.Left.Set(0f, 0f);
        _legacyAvatar.Top.Set(0f, 0f);
        _layeredAvatar.Left.Set(0f, 0f);
        _layeredAvatar.Top.Set(0f, 0f);

        float headerAvatarHeight = layoutStyle.AvatarSize.Y;
        float headerDownShift = headerAvatarHeight * HeaderShiftDownPercentOfAvatar;
        float bottomLineY = panelY + HeaderBottomLineBaseOffsetFromPanelTop + headerStyle.HeaderOffsetY + headerDownShift;
        float layeredHeaderShiftUp = _useLayeredAvatar ? headerAvatarHeight * LayeredHeaderShiftUpPercentOfAvatar : 0f;
        float headerBottomLineY = bottomLineY - layeredHeaderShiftUp;

        Vector2 layeredGroupOffset = (_useLayeredAvatar && _appliedLayeredAvatarStyle.HasValue)
            ? _appliedLayeredAvatarStyle.Value.GroupOffsetPixels
            : Vector2.Zero;

        float avatarX = layoutStyle.UseFixedScreenComposition
            ? Math.Clamp(fixedAvatarX, 10f, Math.Max(10f, screenWidth - layoutStyle.AvatarSize.X - 10f))
            : panelX;
        float avatarY = layoutStyle.UseFixedScreenComposition
            ? Math.Clamp(fixedAvatarY, 10f, Math.Max(10f, uiScreenHeight - layoutStyle.AvatarSize.Y - 10f))
            : headerBottomLineY - headerAvatarHeight;
        avatarX = MathF.Round(avatarX + layeredGroupOffset.X);
        avatarY = MathF.Round(avatarY + layeredGroupOffset.Y);
        float avatarProgress = layoutStyle.AnimateEntryMotion ? _entryFrame.AvatarProgress : 1f;
        float avatarOffsetX = layoutStyle.AnimateEntryMotion ? _entryFrame.AvatarOffsetX : 0f;
        _avatarClip.OverflowHidden = layoutStyle.AnimateEntryMotion && !_entryFrame.IsComplete;
        _avatarClip.Left.Set(MathF.Round(avatarX + avatarOffsetX), 0f);
        _avatarClip.Top.Set(avatarY, 0f);
        _avatarClip.Width.Set(layoutStyle.AvatarSize.X * avatarProgress, 0f);
        _avatarClip.Height.Set(layoutStyle.AvatarSize.Y, 0f);

        if (_avatarEmoteIcon != null)
        {
            float iconAnchorX = avatarX + layoutStyle.AvatarSize.X * 0.86f;
            float iconAnchorY = avatarY - layoutStyle.AvatarSize.Y * 0.03f;
            _avatarEmoteIcon.Left.Set(MathF.Round(iconAnchorX), 0f);
            _avatarEmoteIcon.Top.Set(MathF.Round(iconAnchorY), 0f);
            _avatarEmoteIcon.TargetSizePixels = Math.Min(layoutStyle.AvatarSize.X, layoutStyle.AvatarSize.Y) * EmoteIconSizePercentOfAvatar * EmoteIconScaleMultiplier;
            _avatarEmoteIcon.DriftPixels = new Vector2(layoutStyle.AvatarSize.X * 0.22f, -layoutStyle.AvatarSize.Y * 0.28f);
        }

        if (_avatarPopupText != null)
        {
            float popupX = avatarX + layoutStyle.AvatarSize.X * 0.78f;
            float popupY = avatarY + 10f;
            _avatarPopupText.Left.Set(MathF.Round(popupX), 0f);
            _avatarPopupText.Top.Set(MathF.Round(popupY), 0f);
        }

        _npcNameText.Visible = layoutStyle.ShowNameplate;
        if (!layoutStyle.ShowNameplate)
        {
            _nameplateDecoration.Visible = false;
        }
        else if (_nameplateDecoration != null &&
            headerStyle.HasNameplateDecoration &&
            !string.IsNullOrWhiteSpace(headerStyle.NameplateDecorationTexturePath) &&
            ModContent.HasAsset(headerStyle.NameplateDecorationTexturePath))
        {
            string decoPath = headerStyle.NameplateDecorationTexturePath;
            if (!string.IsNullOrWhiteSpace(decoPath) && decoPath != _nameplateDecorationPath && ModContent.HasAsset(decoPath))
            {
                _nameplateDecoration.SetImage(ModContent.Request<Texture2D>(decoPath));
                _nameplateDecorationPath = decoPath;
            }

            _nameplateDecoration.NormalizedOrigin = new Vector2(0f, 1f);
            _nameplateDecoration.RemoveFloatingPointsFromDrawPosition = true;
            _nameplateDecoration.Visible = true;

            _nameplateDecoration.AllowResizingDimensions = true;
            float textureWidth = _nameplateDecoration.GetDimensions().Width;
            float textureHeight = _nameplateDecoration.GetDimensions().Height;
            float decorationScale = headerStyle.NameplateDecorationScale;
            NameplateBreathFrame breath = default;
            if (layoutStyle.AnimateEntryMotion && _entryFrame.IsComplete)
            {
                breath = DialogueEntranceAnimation.SampleNameplateBreath(_nameplateBreathElapsed);
            }

            int decoWidth = Math.Max(1, (int)MathF.Round(textureWidth * decorationScale) + breath.WidthDeltaPixels);
            int decoHeight = Math.Max(1, (int)MathF.Round(textureHeight * decorationScale) + breath.HeightDeltaPixels);
            _nameplateDecoration.ImageScale = 1f;
            _nameplateDecoration.Width.Set(decoWidth, 0f);
            _nameplateDecoration.Height.Set(decoHeight, 0f);
            _nameplateDecoration.AllowResizingDimensions = false;
            float decoX = MathF.Round(avatarX + layoutStyle.AvatarSize.X + headerStyle.DecorationOffsetFromAvatarRightX + headerStyle.NameplateOffsetX);
            float nameplateGroupShiftY = headerAvatarHeight * headerStyle.NameplateGroupOffsetYPercentOfAvatar + headerStyle.NameplateGroupOffsetYPixels;
            float decorationBottomY = MathF.Round(headerBottomLineY + nameplateGroupShiftY + breath.VerticalOffsetPixels);
            float decoY = decorationBottomY - decoHeight;

            _nameplateDecoration.Left.Set(decoX, 0);
            _nameplateDecoration.Top.Set(decoY, 0);

            float nameX = decoX + decoWidth * 0.5f + headerStyle.NameTextOffsetFromDecorationX;
            float nameY = decorationBottomY - decoHeight / 2f + headerStyle.NameTextOffsetFromDecorationCenterY;
            _npcNameText.ApplyTextOrigin = true;
            _npcNameText.TextOriginX = 0.5f;
            _npcNameText.TextOriginY = 0.5f;
            _npcNameText.Left.Set(nameX, 0);
            _npcNameText.Top.Set(nameY, 0);
            _nameplateMotion.Pivot = new Vector2(decoX, decorationBottomY);
            _nameplateMotion.Rotation = layoutStyle.AnimateEntryMotion ? _entryFrame.NameplateRotation : 0f;
        }
        else
        {
            if (_nameplateDecoration != null)
                _nameplateDecoration.Visible = false;

            float nameX = avatarX + layoutStyle.AvatarSize.X + HeaderSpacing;
            float nameplateGroupShiftY = headerAvatarHeight * headerStyle.NameplateGroupOffsetYPercentOfAvatar + headerStyle.NameplateGroupOffsetYPixels;
            float nameY = avatarY + headerAvatarHeight * 0.5f - 10f + nameplateGroupShiftY;
            _npcNameText.ApplyTextOrigin = false;
            _npcNameText.Left.Set(nameX, 0);
            _npcNameText.Top.Set(nameY, 0);
            _nameplateMotion.Rotation = 0f;
        }

        if (layoutStyle.UseDetachedOptionPanels)
        {
            float optionX = panelX;
            float optionY = panelY + _panel.ResolvedOuterHeight + layoutStyle.OptionsOffsetFromPanelBottom;
            if (layoutStyle.OptionPanelsToRight)
            {
                float optionsHeight = _optionsSizer.ResolvedOuterHeight;
                optionX = panelX + panelWidth - detachedOptionWidth + layoutStyle.DetachedOptionsOffsetX;
                optionY = panelY + (_panel.ResolvedOuterHeight - optionsHeight) * 0.5f + layoutStyle.OptionsOffsetFromPanelBottom;
            }
            optionX = Math.Clamp(optionX, 10f, Math.Max(10f, screenWidth - detachedOptionWidth - 10f));
            _optionsSizer.Left.Set(MathF.Round(optionX), 0f);
            _optionsSizer.Top.Set(MathF.Round(optionY), 0f);
        }

        if (_nextStepButton != null && layoutStyle.ShowNextStepPrompt)
        {
            const float nextStepOutside = 10f;
            float frameW = _textureNextStepHover.Value.Width;
            float frameH = _textureNextStepHover.Value.Height / (float)NextStepHoverFrames;
            float screenHeight = Main.screenHeight / Main.UIScale;

            float panelHeight = _panel.ResolvedOuterHeight;

            float anchorX = panelX + panelWidth + nextStepOutside;
            float anchorY = panelY + panelHeight + nextStepOutside;

            anchorX = Math.Clamp(anchorX, frameW + 2f, screenWidth - 2f);
            anchorY = Math.Clamp(anchorY, frameH + 2f, screenHeight - 2f);

            const float nextStepExtraOffsetY = -25f;
            _nextStepButton.Left.Set(MathF.Round(anchorX - frameW), 0f);
            _nextStepButton.Top.Set(MathF.Round(anchorY - frameH + nextStepExtraOffsetY), 0f);
        }

        DialogueHistorySettings historySettings = PortraitResolver.GetHistorySettings(
            _targetNPC,
            GetCurrentScriptSourcePath());
        _historyView?.Update(_panel.GetDimensions().ToRectangle(), historySettings.BoxSpacing, dt);
    }

    private float CalculatePanelWidth(float screenWidth, float contentInsetX, bool includeOptions)
    {
        float maxWidth = Math.Min(PanelMaxWidth, Math.Max(1f, screenWidth - 20f));
        float minWidth = Math.Min(PanelMinWidth, maxWidth);
        float contentWidth = MeasureLineWidth(_typewriter.Text);

        if (includeOptions)
        {
            float optionPrefixWidth = (_textureTopicNotSelected?.Value?.Width ?? 0f) + 8f;
            foreach (OptionUIRefs option in _optionUIRefs)
                contentWidth = Math.Max(contentWidth, MeasureLineWidth(option.Text?.Text) + optionPrefixWidth);
        }

        float contentDesiredWidth = contentWidth + (PanelPadding + contentInsetX) * 2f;
        float responsiveLimit = Math.Clamp(screenWidth * PanelWidthPercent, minWidth, maxWidth);
        float stableWidth = Math.Clamp(screenWidth * PanelStableWidthPercent, minWidth, responsiveLimit);
        return MathF.Round(Math.Clamp(Math.Max(stableWidth, contentDesiredWidth), minWidth, responsiveLimit));
    }

    private float CalculateDetachedOptionWidth(float screenWidth, DialogueLayoutStyle style)
    {
        float iconWidth = style.ShowOptionTopicIcon ? _textureTopicNotSelected?.Value?.Width ?? 0f : 0f;
        float contentWidth = 0f;
        foreach (OptionUIRefs option in _optionUIRefs)
            contentWidth = Math.Max(contentWidth, MeasureLineWidth(option.Text.Text));

        return DialogueLayoutMath.CalculateOptionWidth(
            screenWidth,
            contentWidth,
            iconWidth,
            style.OptionPanelHorizontalPadding,
            style.OptionPanelMinWidth,
            style.OptionPanelMaxWidth);
    }

    private float UpdatePanelWidth(float target, float dt)
    {
        if (!_panelWidthInitialized)
        {
            _panelWidthInitialized = true;
            _panelWidth = target;
            _panelWidthVelocity = 0f;
            return _panelWidth;
        }

        UISpringAnimation.Update(ref _panelWidth, ref _panelWidthVelocity, target, dt, PanelSpringStrength, PanelSpringDamping);
        if (MathF.Abs(_panelWidth - target) <= 0.25f && MathF.Abs(_panelWidthVelocity) <= 1f)
        {
            _panelWidth = target;
            _panelWidthVelocity = 0f;
        }

        return Math.Max(64f, _panelWidth);
    }

    private float MeasureLineWidth(string text)
    {
        if (string.IsNullOrEmpty(text))
            return 0f;

        return ChatManager.GetStringSize(DialogueFontSystem.Font, text, Vector2.One).X * _dialogueText.TextScale;
    }

    private void ApplyDialogueInsets(float insetX, float extraTop, float extraOptionsTop)
    {
        if (_layoutInsetsInitialized &&
            _layoutInsetXApplied == insetX &&
            _layoutExtraTopApplied == extraTop &&
            _layoutExtraOptionsTopApplied == extraOptionsTop)
            return;

        _layoutInsetsInitialized = true;
        _layoutInsetXApplied = insetX;
        _layoutExtraTopApplied = extraTop;
        _layoutExtraOptionsTopApplied = extraOptionsTop;

        if (_dialogueTextSizer != null)
        {
            _dialogueTextSizer.Left.Set(insetX, 0f);
            _dialogueTextSizer.Width.Set(-insetX * 2f, 1f);
            _dialogueTextSizer.MarginTop = DialogueTextOffsetY + extraTop;
        }

        if (_optionsSizer != null && !_optionsDetached)
        {
            _optionsSizer.Left.Set(insetX, 0f);
            _optionsSizer.Width.Set(-insetX * 2f, 1f);
            _optionsSizer.MarginTop = 16f + extraOptionsTop;
        }
    }
}
