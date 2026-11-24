using Luxcinder.Configs;
using Luxcinder.Content.MainDialogueSystem.UI.Avatars;
using Luxcinder.Content.MainDialogueSystem.UI.Portraits;
using Luxcinder.Content.MainDialogueSystem.UI.Typewriter;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Layout;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ModLoader;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public partial class DialogueUIState : LuxUIState
{
    private const float EmoteIconSizePercentOfAvatar = 0.34f;
    private const float EmoteIconScaleMultiplier = 1.5f;

    private const float FadeInDuration = 0.4f;
    private const float FadeOutDuration = 0.3f;

    private const float SlideDistance = 20f;
    private const float TypewriterCharsPerSecond = 25f;

    private const int NextStepHoverFrames = 1;
    private const int NextStepFrameTime = 6;
    private const float NextStepFadeInDuration = 0.5f;
    private const float NextStepFadeOutDuration = 0.12f;
    private const float NextStepPulseScale = 0.03f;
    private const float NextStepPulseSpeed = 10f;
    private const float ParagraphFadeOutDuration = 0.22f;
    private const float ParagraphFadeInDuration = 0.22f;
    private const float ParagraphFloatInPixels = 2f;
    private const float ParagraphFloatInDuration = 0.24f;

    private const float TopicIconNudgeDownPixels = 20f;

    private LuxUIPanel _panel;
    private DialogueTransformContainer _dialoguePanelMotion;
    private DialogueTransformContainer _nameplateMotion;
    private DialogueTransformContainer _avatarClip;
    private LuxUIContainer _historyContainer;
    private DialogueHistoryView _historyView;
    private string _panelTexturePath = string.Empty;
    private LuxUIVerticalAlign _contentContainer;
    private LuxUISmoothHeight _dialogueTextSizer;
    private DialogueAnimatedText _dialogueText;
    private LuxUISmoothHeight _optionsSizer;
    private DialogueOptionsContainer _optionsContainer;
    private BlinkingAvatar _legacyAvatar;
    private LayeredSpriteSheetDialogueAvatar _layeredAvatar;
    private bool _useLayeredAvatar;
    private DialogueAvatarStyle? _appliedLayeredAvatarStyle;
    private AvatarEmoteIcon _avatarEmoteIcon;
    private LuxUIText _npcNameText;
    private LuxUIFramedImage _nextStepButton;
    private Asset<Texture2D> _textureNextStepHover;
    private AvatarPopupText _avatarPopupText;
    private int _lastExclamationEmoteParagraphIndex = -1;
    private string _lastExclamationEmoteScriptSourcePath = string.Empty;

    private Asset<Texture2D> _textureTopicNotSelected;
    private Asset<Texture2D> _textureTopicSelected;

    private LuxUIImage _nameplateDecoration;
    private string _nameplateDecorationPath;
    private bool _useEntryAnimation;
    private DialogueAnimationTiming _animationTiming = DialogueAnimationTiming.For(DialogueAnimationPreset.Standard);
    private float _nameplateBreathElapsed;
    private DialogueEntranceFrame _entryFrame = DialogueEntranceAnimation.Sample(DialogueEntranceAnimation.Duration);

    private readonly List<OptionUIRefs> _optionUIRefs = new();

    private readonly DialogueTypewriterSession _typewriter = new();
    private float _typewriterSoundCooldown = 0f;
    private Core.DialogueParagraph _currentParagraphRef;
    private bool _customActionsFiredForCurrentParagraph;
    private int _selectedOption = -1;
    private float _alpha = 0f;
    private float _slideOffset = 0f;
    private float _animTimer = 0f;
    private bool _isAnimating = false;
    private bool _isFadingIn = false;
    private bool _fadeOutRequested;
    private NPC _targetNPC;
    private List<Core.DialogueOption> _currentOptions = new();
    private bool _nextStepPromptVisible = false;
    private float _nextStepPromptProgress = 0f;
    private float _optionsFadeProgress = 0f;
    private bool _optionsVisible = false;
    private float _paragraphFloatTimer = ParagraphFloatInDuration;
    private int _hoveredOptionIndex = -1;
    private int _lastPromptSoundOptionIndex = -1;

    private static readonly SoundStyle OptionPromptSound = new("Luxcinder/Assets/Sounds/UI/OptionPromptSound")
    {
        MaxInstances = 6,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest,
    };

    public bool IsTypingComplete => _typewriter.IsComplete && (_dialogueText?.GlyphEntranceComplete ?? true);

    public int GetAndClearSelectedOption()
    {
        int result = _selectedOption;
        _selectedOption = -1;
        return result;
    }

    public override void OnInitialize()
    {
        _panel = new LuxUIPanel(
            ModContent.Request<Texture2D>(DialogueAssetPaths.DialoguePanel, AssetRequestMode.AsyncLoad),
            PanelCornerSize, PanelCornerSize, PanelCornerSize, PanelCornerSize);
        _panelTexturePath = DialogueAssetPaths.DialoguePanel;
        _panel.Width.Set(0, PanelWidthPercent);
        _panel.Height.SetAuto(true);
        _panel.SetPadding(PanelPadding);
        _panel.OverflowHidden = true;
        _panel.OnLeftClick += OnPanelClick;

        _dialoguePanelMotion = new DialogueTransformContainer();
        _dialoguePanelMotion.IgnoresMouseInteraction = false;
        _dialoguePanelMotion.Width.Set(0f, 1f);
        _dialoguePanelMotion.Height.Set(0f, 1f);
        _dialoguePanelMotion.AddChild(_panel);

        _contentContainer = new LuxUIVerticalAlign();
        _contentContainer.Width.Set(0, 1f);
        _contentContainer.Height.SetAuto(true);
        _panel.AddChild(_contentContainer);

        _dialogueTextSizer = new LuxUISmoothHeight
        {
            UseSpring = true,
            SpringStrength = PanelSpringStrength,
            SpringDamping = PanelSpringDamping,
            SnapPixels = 0.5f,
            MinimumTargetOuterHeight = FontAssets.MouseText.Value.LineSpacing * DialogueStableMinLines,
            IncludeInvisibleChildren = true,
            OverflowHidden = true,
            UpdateAutomatically = false,
        };
        _dialogueTextSizer.Width.Set(0, 1f);
        _dialogueTextSizer.Height.SetAuto(true);
        _dialogueTextSizer.MarginTop = DialogueTextOffsetY;
        _contentContainer.AddChild(_dialogueTextSizer);

        _dialogueText = new DialogueAnimatedText()
        {
            CustomFont = DialogueFontSystem.Font,
            TextScale = DialogueFontSystem.UiScale,
            SamplerStateOverride = DialogueFontSystem.TextSampler,
        };
        _dialogueText.TextLayout = TextLayout.AutoWrap;
        _dialogueText.Width.Set(0, 1f);
        _dialogueTextSizer.AddChild(_dialogueText);

        _optionsSizer = new LuxUISmoothHeight
        {
            UseSpring = true,
            SpringStrength = PanelSpringStrength,
            SpringDamping = PanelSpringDamping,
            SnapPixels = 0.5f,
            IncludeInvisibleChildren = true,
            UpdateAutomatically = false,
        };
        _optionsSizer.Width.Set(0, 1f);
        _optionsSizer.Height.SetAuto(true);
        _optionsSizer.MarginTop = 16f;
        _contentContainer.AddChild(_optionsSizer);

        _optionsContainer = new DialogueOptionsContainer();
        _optionsContainer.Width.Set(0, 1f);
        _optionsContainer.Height.SetAuto(true);
        _optionsSizer.AddChild(_optionsContainer);

        _legacyAvatar = new BlinkingAvatar();
        _legacyAvatar.BlinkFrameIndex = -1;
        _legacyAvatar.Width.Set(AvatarSize, 0);
        _legacyAvatar.Height.Set(AvatarSize, 0);

        _layeredAvatar = new LayeredSpriteSheetDialogueAvatar();
        _layeredAvatar.Width.Set(AvatarSize, 0);
        _layeredAvatar.Height.Set(AvatarSize, 0);
        _layeredAvatar.Visible = false;
        _useLayeredAvatar = false;

        _nameplateDecoration = new LuxUIImage(TextureAssets.MagicPixel);
        _nameplateDecoration.Visible = false;
        _nameplateDecoration.AllowResizingDimensions = false;
        _nameplateDecoration.ScaleToFit = true;
        _nameplateDecoration.ImageScale = 1f;
        _nameplateDecoration.SamplerStateOverride = SamplerState.PointClamp;
        _nameplateDecorationPath = string.Empty;

        _npcNameText = new LuxUIText("")
        {
            CustomFont = DialogueFontSystem.Font,
            TextScale = DialogueFontSystem.UiScale,
            SamplerStateOverride = DialogueFontSystem.TextSampler,
        };
        _npcNameText.TextColor = Color.Gold;

        _nameplateMotion = new DialogueTransformContainer();
        _nameplateMotion.IgnoresMouseInteraction = true;
        _nameplateMotion.Width.Set(0f, 1f);
        _nameplateMotion.Height.Set(0f, 1f);
        _nameplateMotion.AddChild(_nameplateDecoration);
        _nameplateMotion.AddChild(_npcNameText);

        _avatarPopupText = new AvatarPopupText();

        _avatarEmoteIcon = new AvatarEmoteIcon
        {
            IgnoresMouseInteraction = true,
            Visible = false,
        };

        _textureNextStepHover = ModContent.Request<Texture2D>(DialogueAssetPaths.NextStep, AssetRequestMode.AsyncLoad);

        _nextStepButton = new LuxUIFramedImage(_textureNextStepHover, NextStepHoverFrames, NextStepFrameTime);

        _textureTopicNotSelected = ModContent.Request<Texture2D>(DialogueAssetPaths.TopicNotSelected, AssetRequestMode.AsyncLoad);
        _textureTopicSelected = ModContent.Request<Texture2D>(DialogueAssetPaths.TopicSelected, AssetRequestMode.AsyncLoad);
        _nextStepButton.NormalizedOrigin = Vector2.One;
        _nextStepButton.Visible = false;
        _nextStepButton.OnLeftClick += OnNextStepClick;

        _avatarClip = new DialogueTransformContainer { OverflowHidden = true };
        _referenceAvatarFrame = new LuxUIImage(TextureAssets.MagicPixel)
        {
            Visible = false,
            AllowResizingDimensions = false,
            ScaleToFit = true,
            SamplerStateOverride = SamplerState.PointClamp,
            IgnoresMouseInteraction = true,
        };
        _avatarClip.AddChild(_referenceAvatarFrame);
        _avatarClip.AddChild(_legacyAvatar);
        _avatarClip.AddChild(_layeredAvatar);
        base.AddChild(_avatarClip);

        _historyContainer = new LuxUIContainer();
        _historyContainer.IgnoresMouseInteraction = true;
        _historyView = new DialogueHistoryView(_historyContainer);
        base.AddChild(_historyContainer);

        base.AddChild(_dialoguePanelMotion);
        base.AddChild(_nameplateMotion);
        base.AddChild(_avatarPopupText);
        base.AddChild(_nextStepButton);
        base.AddChild(_avatarEmoteIcon);
    }

    private void OnPanelClick(LuxUIMouseEvent evt, LuxUIContainer element)
    {
        if (_fadeOutRequested)
            return;
        if (_useEntryAnimation && !_entryFrame.IsComplete)
            return;

        if (_isDragging)
            return;

        if (!IsTypingComplete)
        {
            _typewriter.Skip();
            _dialogueText.CompleteGlyphEntrance();
            if (GetLayoutStyle().AnimatePanelToTypewriterText)
            {
                _panelWidthInitialized = false;
                _dialogueTextSizer.ResetSmoothing();
            }
        }
        else if (_currentOptions.Count == 0)
        {
            if (!GetLayoutStyle().ShowNextStepPrompt)
                _selectedOption = 0;
        }
    }

    private void OnNextStepClick(LuxUIMouseEvent evt, LuxUIContainer element)
    {
        if (!_fadeOutRequested && IsTypingComplete && _currentOptions.Count == 0)
        {
            _selectedOption = 0;
        }
    }

    public override void OnActivate()
    {
        ApplyDialogueFont();
        ResetReferenceExit();
        _missionPopupSlide.Reset();
        _dismissInput.Reset();
        _elasticDrag.Reset();
        _layeredAvatar?.ResetFaceGaze();
        _fadeOutRequested = false;
        // Keep stage offsets stable for the whole dialogue, including an interrupted entrance/exit.
        _animationTiming = DialogueAnimationTiming.For(LuxcinderClientConfig.Instance.DialogueAnimationSpeed);
        _useEntryAnimation = GetLayoutStyle().AnimateEntryMotion;
        _isFadingIn = true;
        _isAnimating = true;
        _animTimer = 0f;
        _alpha = _useEntryAnimation ? 1f : 0f;
        _slideOffset = _useEntryAnimation ? 0f : -SlideDistance;
        _entryFrame = _useEntryAnimation
            ? DialogueEntranceAnimation.Sample(0f, _animationTiming.OverlapEntrance)
            : DialogueEntranceAnimation.Sample(DialogueEntranceAnimation.Duration);
        _nameplateBreathElapsed = 0f;
        _avatarEmoteIcon?.Stop();
        _lastExclamationEmoteParagraphIndex = -1;
        _lastExclamationEmoteScriptSourcePath = string.Empty;
        _dragCandidate = false;
        _isDragging = false;
    }

    public override void OnDeactivate()
    {
        _isFadingIn = false;
        _isAnimating = true;
        _animTimer = 0f;
    }

    public void BeginFadeOut()
    {
        if (_fadeOutRequested)
            return;
        _fadeOutRequested = true;
        OnDeactivate();
        if (_referenceCompositionActive)
            BeginReferenceExit();
    }

    public bool IsFadingOut => _fadeOutRequested && _isAnimating;

    public bool IsFadeOutComplete => _fadeOutRequested && !_isAnimating;

    public void SetDialogue(Core.DialogueParagraph paragraph, string language)
    {
        if (paragraph == null || _fadeOutRequested)
            return;

        bool paragraphChanged = _currentParagraphRef != null &&
            !ReferenceEquals(_currentParagraphRef, paragraph);
        if (paragraphChanged)
            SendCurrentParagraphToHistory();

        if (_currentParagraphRef == null)
        {
            _currentParagraphRef = paragraph;
            _customActionsFiredForCurrentParagraph = false;
            ApplyParagraphContent(paragraph, language, true);
            return;
        }

        if (!paragraphChanged)
        {
            ApplyParagraphContent(paragraph, language, false);
            return;
        }

        _currentParagraphRef = paragraph;
        _customActionsFiredForCurrentParagraph = false;
        ApplyParagraphContent(paragraph, language, true, useQuickFade: false);
    }

    private void ApplyParagraphContent(Core.DialogueParagraph paragraph, string language, bool paragraphChanged, bool useQuickFade = true)
    {
        string newText = paragraph.SayText?.Get(language) ?? "";
        newText = Runtime.DialogueTextFormatter.FormatForDisplay(newText);

        if (paragraphChanged || newText != _typewriter.Text)
        {
            DialogueLayoutStyle layoutStyle = GetLayoutStyle();
            _dialogueText.SizeToTypewriterVisibleText = layoutStyle.AnimatePanelToTypewriterText;
            if (layoutStyle.AnimatePanelToTypewriterText)
            {
                _panelWidthInitialized = false;
                _dialogueTextSizer.ResetSmoothing();
            }

            if (useQuickFade)
                _dialogueText.BeginQuickFadeFromCurrent(ParagraphFadeOutDuration, ParagraphFadeInDuration);
            // A fully parenthesized line is a stage direction in the dialogue scripts.
            ReadOnlySpan<char> line = newText.AsSpan().Trim();
            bool stageDirection = line.Length >= 2 &&
                (line[0] == '（' && line[^1] == '）' || line[0] == '(' && line[^1] == ')');
            _typewriter.Reset(newText, animateMouth: !stageDirection);
            _typewriterSoundCooldown = 0f;
            _nextStepPromptVisible = false;
            _nextStepPromptProgress = 0f;
            if (_nextStepButton != null)
                _nextStepButton.Visible = false;

            _optionsFadeProgress = 0f;
            _optionsVisible = false;
            _optionsContainer?.SetVisibleRecursive(false);
            _hoveredOptionIndex = -1;
            _lastPromptSoundOptionIndex = -1;

            _paragraphFloatTimer = 0f;

            _dialogueText.SetText(_typewriter.Text);
            _dialogueText.ResetGlyphEntrance(_typewriter.Text, layoutStyle.ReferenceComposition != null, Main.rand.Next(),
                _typewriter.Punctuation);
            if (!_dialogueText.UseGlyphEntrance)
                _dialogueText.SetTypewriterVisibleText("");
            _customActionsFiredForCurrentParagraph = false;
        }

        string defaultAvatarId = Runtime.DialogueAPI.State?.Script?.DefaultAvatarId;
        string avatarKey = paragraph.AvatarId ?? defaultAvatarId;
        string scriptSourcePath = GetCurrentScriptSourcePath();
        NPC avatarNpc = GetCurrentDialogueNpc();

        var avatarStyle = PortraitResolver.ResolveAvatarStyle(avatarNpc, scriptSourcePath, avatarKey, defaultAvatarId);
        bool wantLayered = avatarStyle.HasValue;
        if (_useLayeredAvatar != wantLayered)
        {
            _useLayeredAvatar = wantLayered;
            _layeredAvatar.Visible = _useLayeredAvatar;
            _legacyAvatar.Visible = !_useLayeredAvatar;
        }

        if (wantLayered)
        {
            if (!_appliedLayeredAvatarStyle.HasValue || !_appliedLayeredAvatarStyle.Value.Equals(avatarStyle.Value))
            {
                _layeredAvatar.ApplyStyle(avatarStyle.Value);
                _appliedLayeredAvatarStyle = avatarStyle.Value;
            }
        }
        else
        {
            _appliedLayeredAvatarStyle = null;
            _legacyAvatar.SetAvatar(PortraitResolver.ResolveAvatarId(avatarNpc, scriptSourcePath, avatarKey, defaultAvatarId));
            _legacyAvatar.AvatarScale2D = PortraitResolver.GetLegacyAvatarScale2D(avatarNpc, scriptSourcePath);
            _legacyAvatar.AvatarOffset = PortraitResolver.GetLegacyAvatarOffsetPixels(avatarNpc, scriptSourcePath);
        }

        if (paragraphChanged)
            _avatarEmoteIcon?.Stop();

        if (ShouldTriggerExclamationMark(paragraph))
        {
            int pIndex = paragraph.Index;
            if (pIndex != _lastExclamationEmoteParagraphIndex ||
                !string.Equals(scriptSourcePath, _lastExclamationEmoteScriptSourcePath, StringComparison.Ordinal))
            {
                _avatarEmoteIcon.Trigger();
                _lastExclamationEmoteParagraphIndex = pIndex;
                _lastExclamationEmoteScriptSourcePath = scriptSourcePath ?? string.Empty;
            }
        }

        UpdateOptions(paragraph, language);
    }

    private static bool ShouldTriggerExclamationMark(Core.DialogueParagraph paragraph)
    {
        return paragraph != null &&
            string.Equals(paragraph.EmoteId, "Exclamation", StringComparison.OrdinalIgnoreCase);
    }

    private void SendCurrentParagraphToHistory()
    {
        DialogueLayoutStyle layoutStyle = GetLayoutStyle();
        if (layoutStyle.ReferenceComposition != null)
            return;

        DialogueHistorySettings historySettings = PortraitResolver.GetHistorySettings(
            _targetNPC,
            GetCurrentScriptSourcePath());
        if (!historySettings.Enabled)
            return;

        if (_currentParagraphRef == null)
            return;

        string oldText = _typewriter.Text;
        if (string.IsNullOrWhiteSpace(oldText))
            return;

        if (!layoutStyle.UseFixedScreenComposition)
            return;

        int maxCount = Math.Max(1, historySettings.MaxCount);
        float panelWidth = _panel.ResolvedOuterWidth;
        if (panelWidth <= 0f)
            panelWidth = _panel.Width.Pixels;
        _historyView.Add(oldText, maxCount, layoutStyle, _panel.GetDimensions().ToRectangle(), panelWidth);
    }

    private NPC GetCurrentDialogueNpc()
    {
        var npc = Runtime.DialogueAPI.TargetNPC;
        if (npc != null)
            return npc;

        if (Main.LocalPlayer == null ||
            Main.LocalPlayer.talkNPC < 0 ||
            Main.LocalPlayer.talkNPC >= Main.maxNPCs)
            return null;

        npc = Main.npc[Main.LocalPlayer.talkNPC];
        return npc != null && npc.active ? npc : null;
    }

    private string GetCurrentScriptSourcePath()
    {
        return Runtime.DialogueAPI.State?.Script?.SourcePath;
    }

    public override void Update(GameTime gameTime)
    {
        ApplyDialogueFont();
        base.Update(gameTime);

        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        float animationDt = _animationTiming.ScaleDelta(dt);

        if (_referenceExit != null)
        {
            _layeredAvatar?.UpdateFaceGaze(dt, Vector2.Zero, false, false);
            UpdateReferenceExit(animationDt);
            return;
        }

        if (_dismissInput.Update(Main.mouseLeft, Main.hasFocus, IsPointerOverDialogue(LuxUI.ActiveInstance.MousePosition)))
        {
            Runtime.DialogueAPI.Close();
            BeginFadeOut();
            return;
        }

        if (PlayerInput.Triggers.JustPressed.Inventory)
        {
            Runtime.DialogueAPI.Close();
            return;
        }

        // Movement keys, including Space for jumping, remain gameplay input; dialogue uses its own hit targets.
        UpdateAnimation(animationDt);

        if (_useEntryAnimation && _entryFrame.IsComplete)
            _nameplateBreathElapsed += animationDt;
        // Text release, punctuation pauses and individual glyph motion never use the interface speed.
        float presentationDt = _useEntryAnimation && !_entryFrame.IsComplete ? 0f : dt;
        float presentationAnimationDt = _useEntryAnimation && !_entryFrame.IsComplete ? 0f : animationDt;
        _typewriterSoundCooldown = Math.Max(0f, _typewriterSoundCooldown - presentationDt);
        DialogueTypewriterSettings typewriterSettings = GetTypewriterSettings();
        DialogueTypewriterAdvance advance = _typewriter.Update(
            presentationDt,
            GetEffectiveTypewriterCharsPerSecond(typewriterSettings),
            typewriterSettings);
        if (advance.ContainsNonWhitespace)
            PlayTypewriterSound(advance.StartTextIndex, advance.AddedTextLength);

        _dialogueText.UpdateGlyphEntrance(presentationDt, _typewriter.DisplayedTextElements);
        if (!_dialogueText.UseGlyphEntrance)
            _dialogueText.SetTypewriterVisibleText(_typewriter.VisibleText);
        TryRunCustomActionsAfterTypewriterComplete();

        if (_useLayeredAvatar)
        {
            _layeredAvatar.SetTyping(!IsTypingComplete);
        }

        UpdateParagraphFloat(presentationDt);

        UpdateOptionsReveal(presentationAnimationDt);
        UpdateHoveredOption();
        UpdateOptionHoverAnimation(animationDt);

        UpdateNextStepPrompt(presentationAnimationDt);

        UpdateDragAndZoom(dt);
        UpdateLayout(animationDt);
        Vector2 mouse = LuxUI.ActiveInstance.MousePosition;
        Vector2 facePointer = mouse - _avatarClip.Translation;
        bool faceActive = _useLayeredAvatar && Main.hasFocus && !_fadeOutRequested &&
            (!_useEntryAnimation || _entryFrame.IsComplete);
        _layeredAvatar.UpdateFaceGaze(dt, facePointer,
            allowPointerTracking: !_isDragging && _avatarClip.Visible, animate: faceActive,
            mouthOpen: _typewriter.IsMouthOpen);

        if (_targetNPC != null)
        {
            _npcNameText.SetText(_targetNPC.GivenOrTypeName);
        }

        bool avatarHovered = (!_useEntryAnimation || _entryFrame.IsComplete) && (_useLayeredAvatar
            ? _layeredAvatar.IsMouseHovering
            : _legacyAvatar.IsMouseHovering);

        bool optionHovered = false;
        for (int i = 0; i < _optionUIRefs.Count && !optionHovered; i++)
            optionHovered = _optionUIRefs[i].Container.IsMouseHovering;

        if (_panel.IsMouseHovering || avatarHovered || optionHovered || _isDragging || _dragCandidate)
        {
            Main.LocalPlayer.mouseInterface = true;
        }

        ApplyAlpha();
    }

    private void ApplyDialogueFont()
    {
        var font = DialogueFontSystem.Font;
        if (ReferenceEquals(_dialogueText.CustomFont, font))
            return;
        _dialogueText.CustomFont = _npcNameText.CustomFont = font;
        foreach (OptionUIRefs option in _optionUIRefs)
            option.Text.CustomFont = font;
        _historyView?.SetFont(font);
        _compositionTextFits.Clear();
        _expandedComposition = default;
    }

    private void UpdateAnimation(float dt)
    {
        if (_isFadingIn && _useEntryAnimation)
        {
            _animTimer += dt;
            _entryFrame = DialogueEntranceAnimation.Sample(_animTimer, _animationTiming.OverlapEntrance);
            _alpha = 1f;
            _slideOffset = 0f;
            if (_entryFrame.IsComplete)
            {
                _isAnimating = false;
                _isFadingIn = false;
                _alpha = 1f;
            }
            return;
        }

        if (!_isAnimating)
            return;

        _animTimer += dt;

        float duration = _isFadingIn ? FadeInDuration : FadeOutDuration;
        float progress = duration <= 0f ? 1f : Math.Min(_animTimer / duration, 1f);
        float eased = UIEasing.SmootherStep(progress);

        if (_isFadingIn)
        {
            _alpha = eased;
            _slideOffset = MathHelper.Lerp(-SlideDistance, 0f, eased);
        }
        else
        {
            _alpha = 1f - eased;
            _slideOffset = MathHelper.Lerp(0f, SlideDistance, eased);
        }

        if (progress >= 1f)
        {
            _isAnimating = false;
            _alpha = _isFadingIn ? 1f : 0f;
        }
    }

    private void TryRunCustomActionsAfterTypewriterComplete()
    {
        if (_customActionsFiredForCurrentParagraph)
            return;

        if (!IsTypingComplete)
            return;

        var paragraph = _currentParagraphRef;
        if (paragraph == null)
            return;

        if (paragraph.Actions == null || paragraph.Actions.Count == 0)
        {
            _customActionsFiredForCurrentParagraph = true;
            return;
        }

        for (int i = 0; i < paragraph.Actions.Count; i++)
        {
            var action = paragraph.Actions[i];
            if (action == null)
                continue;

            if (action.Type != Core.DialogueActionType.CustomAction)
                continue;

            Runtime.DialogueActionRegistry.ExecuteCustomAction(
                action.Parameter,
                action.SecondStringParameter ?? string.Empty);
        }

        _customActionsFiredForCurrentParagraph = true;
    }

    private void UpdateParagraphFloat(float dt)
    {
        if (_dialogueText.UseGlyphEntrance || _paragraphFloatTimer >= ParagraphFloatInDuration)
        {
            _dialogueText.GfxOffset = Vector2.Zero;
            return;
        }

        _paragraphFloatTimer = Math.Min(ParagraphFloatInDuration, _paragraphFloatTimer + dt);
        float t = _paragraphFloatTimer / ParagraphFloatInDuration;
        float eased = UIEasing.SmootherStep(t);
        float offsetY = MathHelper.Lerp(ParagraphFloatInPixels, 0f, eased);
        _dialogueText.GfxOffset = new Vector2(0f, offsetY);
    }

    private void ApplyAlpha()
    {
        float a = _alpha;
        float avatarAlpha = a * (_useEntryAnimation ? _entryFrame.AvatarAlpha : 1f);
        float panelAlpha = a * (_useEntryAnimation ? _entryFrame.PanelAlpha : 1f);
        float nameplateAlpha = a * (_useEntryAnimation ? _entryFrame.NameplateAlpha : 1f);
        float contentAlpha = _useEntryAnimation && !_entryFrame.IsComplete ? 0f : panelAlpha;
        _panel.Alpha = panelAlpha;
        _dialogueText.TextColor = Color.White * contentAlpha;
        _npcNameText.TextColor = PortraitResolver.GetHeaderStyle(_targetNPC, GetCurrentScriptSourcePath()).NameplateTextColor * nameplateAlpha;
        if (_legacyAvatar != null)
            _legacyAvatar.Color = Color.White * avatarAlpha;
        if (_layeredAvatar != null)
            _layeredAvatar.Color = Color.White * avatarAlpha;
        if (_referenceAvatarFrame != null)
            _referenceAvatarFrame.Color = Color.White * a * (_useEntryAnimation ? _entryFrame.FrameAlpha : 1f);
        if (_nameplateDecoration != null)
            _nameplateDecoration.Color = Color.White * nameplateAlpha;
        if (_avatarPopupText != null)
            _avatarPopupText.MasterAlpha = avatarAlpha;
        if (_avatarEmoteIcon != null)
            _avatarEmoteIcon.MasterAlpha = avatarAlpha;
        if (_nextStepButton != null)
        {
            float nextAlpha = UIEasing.SmootherStep(_nextStepPromptProgress);
            _nextStepButton.Color = Color.White * (panelAlpha * nextAlpha);
        }

        _historyView?.SetAlpha(panelAlpha);

        float optionsAlpha = _optionsVisible ? UIEasing.SmootherStep(_optionsFadeProgress) : 0f;
        float optionA = panelAlpha * optionsAlpha;
        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            var option = _optionUIRefs[i];
            float hover = UIEasing.SmootherStep(option.HoverT);
            float rowAlpha = optionA * option.EntranceAlpha;
            var optionColor = Color.Lerp(Color.White, OptionHoverColor, hover) * rowAlpha;
            if (option.Container is LuxUIPanel optionPanel)
                optionPanel.Alpha = rowAlpha;
            option.Icon.Color = Color.White * rowAlpha;
            option.Text.TextColor = optionColor;
        }
    }

    private void UpdateNextStepPrompt(float dt)
    {
        if (_nextStepButton == null)
            return;

        if (!GetLayoutStyle().ShowNextStepPrompt)
        {
            _nextStepPromptVisible = false;
            _nextStepPromptProgress = 0f;
            _nextStepButton.Visible = false;
            _nextStepButton.ImageScale = 1f;
            return;
        }

        bool shouldShow = (!_useEntryAnimation || _entryFrame.IsComplete) &&
            IsTypingComplete && _currentOptions.Count == 0;

        if (shouldShow)
        {
            if (!_nextStepPromptVisible)
            {
                _nextStepPromptVisible = true;
                _nextStepButton.Visible = true;
                _nextStepButton.ResetAnimation();
                _nextStepPromptProgress = 0f;
            }

            _nextStepPromptProgress = NextStepFadeInDuration <= 0f
                ? 1f
                : Math.Min(1f, _nextStepPromptProgress + dt / NextStepFadeInDuration);
        }
        else
        {
            if (_nextStepPromptProgress > 0f)
            {
                _nextStepPromptProgress = NextStepFadeOutDuration <= 0f
                    ? 0f
                    : Math.Max(0f, _nextStepPromptProgress - dt / NextStepFadeOutDuration);
            }

            if (_nextStepPromptProgress <= 0f)
            {
                _nextStepPromptProgress = 0f;
                _nextStepPromptVisible = false;
                _nextStepButton.Visible = false;
            }
        }

        if (_nextStepPromptProgress > 0f)
        {
            float a = UIEasing.SmootherStep(_nextStepPromptProgress);
            float pulse = UIPulseEffect.Sample(
                Main.GameUpdateCount,
                1f - NextStepPulseScale,
                1f + NextStepPulseScale,
                MathHelper.TwoPi * NextStepPulseSpeed);
            _nextStepButton.ImageScale = 1f + (pulse - 1f) * a;
        }
        else
        {
            _nextStepButton.ImageScale = 1f;
        }
    }

    private static float MoveTowards(float current, float target, float maxDelta)
    {
        if (current < target)
            return Math.Min(current + maxDelta, target);
        if (current > target)
            return Math.Max(current - maxDelta, target);
        return target;
    }

    private void PlayTypewriterSound(int startIndex, int addedCount)
    {
        DialogueTypewriterEngine.Play(
            PortraitResolver.GetTypewriterKind(GetCurrentDialogueNpc(), GetCurrentScriptSourcePath()),
            PortraitResolver.GetTypewriterSoundSetId(GetCurrentDialogueNpc(), GetCurrentScriptSourcePath()),
            _typewriter.Text,
            startIndex,
            addedCount,
            ref _typewriterSoundCooldown);
    }

    public override void Draw(SpriteBatchX spriteBatch)
    {
        if (_alpha <= 0.01f)
            return;

        base.Draw(spriteBatch);
    }

    public void Reset()
    {
        ResetReferenceExit();
        _missionPopupSlide.Reset();
        _dismissInput.Reset();
        _elasticDrag.Reset();
        _layeredAvatar?.ResetFaceGaze();
        _fadeOutRequested = false;
        _isAnimating = false;
        _isFadingIn = false;
        _useEntryAnimation = false;
        _animTimer = 0f;
        _alpha = 0f;
        _slideOffset = 0f;
        _entryFrame = DialogueEntranceAnimation.Sample(DialogueEntranceAnimation.Duration);
        _nameplateBreathElapsed = 0f;
        _typewriter.Clear();
        _typewriterSoundCooldown = 0f;
        _dialogueText.SetText("");
        _dialogueText.DisableTypewriter();
        _dialogueText.ResetGlyphEntrance("", false, 0);
        _selectedOption = -1;
        _hoveredOptionIndex = -1;
        _lastPromptSoundOptionIndex = -1;
        _currentOptions.Clear();
        _optionsContainer.ClearChildren();
        _compositionTextFits.Clear();
        _optionUIRefs.Clear();
        _nextStepPromptVisible = false;
        _nextStepPromptProgress = 0f;
        _optionsFadeProgress = 0f;
        _optionsVisible = false;
        _paragraphFloatTimer = ParagraphFloatInDuration;
        _panelWidthInitialized = false;
        _panelWidth = 0f;
        _panelWidthVelocity = 0f;
        _dialogueText.GfxOffset = Vector2.Zero;
        _avatarPopupText?.Clear();
        _historyView?.Clear();
        if (_nextStepButton != null)
        {
            _nextStepButton.Visible = false;
            _nextStepButton.ImageScale = 1f;
        }
    }

    private static float GetEffectiveTypewriterCharsPerSecond(DialogueTypewriterSettings settings)
    {
        float cps = LuxcinderClientConfig.Instance?.DialogueBaseCharsPerSecond ?? TypewriterCharsPerSecond;
        if (float.IsNaN(cps) || float.IsInfinity(cps) || cps <= 0f)
            cps = TypewriterCharsPerSecond;

        return cps * settings.ResolveSpeedMultiplier() * settings.SpeedScale;
    }

    private DialogueTypewriterSettings GetTypewriterSettings()
        => PortraitResolver.GetTypewriterSettings(GetCurrentDialogueNpc(), GetCurrentScriptSourcePath());
}
