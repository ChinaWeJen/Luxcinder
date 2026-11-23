using System;
using System.Collections.Generic;
using Luxcinder.Configs;
using Luxcinder.Core.Renderer;
using Luxcinder.Content.MainDialogueSystem.UI.Avatars;
using Luxcinder.Content.MainDialogueSystem.UI.Portraits;
using Luxcinder.Content.MainDialogueSystem.UI.Typewriter;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Layout;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using Luxcinder.Functions.UI.Assets;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.GameInput;
using Terraria.UI;
using Terraria.UI.Chat;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public partial class DialogueUIState : LuxUIState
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

    private const float EmoteIconSizePercentOfAvatar = 0.34f;
    private const float EmoteIconScaleMultiplier = 1.5f;

    private const float PanelShiftLeftPercentOfWidth = 0f;
    private const float PanelAnchorOffsetFromNpcY = 120f;
    private const float PanelExtraOffsetY = 0f;

    private const float HeaderBottomLineBaseOffsetFromPanelTop = -32f;
    private const float HeaderShiftDownPercentOfAvatar = 0.30f;
    private const float LayeredHeaderShiftUpPercentOfAvatar = 0.10f;

    private const float FadeInDuration = 0.4f;
    private const float FadeOutDuration = 0.3f;
    private const float DialogueTextOffsetY = 5f;
    private const int DialogueStableMinLines = 3;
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
    private const float PanelSpringStrength = 120f;
    private const float PanelSpringDamping = 24f;

    private const float OptionsFadeInDuration = 0.12f;
    private const float OptionsFadeOutDuration = 0.08f;
    private const float OptionsInteractableFadeThreshold = 0.5f;

    private const float OptionHoverTransitionDuration = 0.08f;
    private const float OptionHoverTextShiftPixels = 6f;

    private static readonly Color OptionHoverColor = new(154, 149, 232);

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

    private sealed class DialogueTransformContainer : LuxUIContainer
    {
        public Vector2 Pivot { get; set; }
        public float Rotation { get; set; }
        public Vector2 Translation { get; set; }
        public float? ClipLeft { get; set; }
        private static readonly RasterizerState RetractRasterizer = new()
        {
            CullMode = CullMode.None,
            ScissorTestEnable = true,
        };

        public override bool ContainsPoint(Vector2 point)
        {
            foreach (LuxUIContainer child in Children)
                if (child.Visible && !child.IgnoresMouseInteraction && child.ContainsPoint(point))
                    return true;
            return false;
        }

        public override void Draw(SpriteBatchX spriteBatch)
        {
            if (!Visible)
                return;

            if (MathF.Abs(Rotation) < 0.0001f && Translation == Vector2.Zero && ClipLeft == null)
            {
                base.Draw(spriteBatch);
                return;
            }

            SpriteBatchXState state = spriteBatch.CurrentState;
            Matrix transform = Matrix.CreateTranslation(-Pivot.X, -Pivot.Y, 0f) *
                Matrix.CreateRotationZ(Rotation) *
                Matrix.CreateTranslation(Pivot.X + Translation.X, Pivot.Y + Translation.Y, 0f) *
                state.TransformMatrix;

            Rectangle clip = state.ScissorRectangle;
            if (ClipLeft is float clipLeft)
            {
                // Keep the drawer opening fixed in the parent coordinate space while its contents slide.
                int left = (int)MathF.Floor(Vector2.Transform(new Vector2(clipLeft, 0f), state.TransformMatrix).X);
                left = Math.Clamp(left, clip.Left, clip.Right);
                clip = new Rectangle(left, clip.Top, clip.Right - left, clip.Height);
            }

            spriteBatch.Push(
                state.SpriteSortMode,
                state.BlendState,
                state.SamplerState,
                state.DepthStencilState,
                ClipLeft.HasValue ? RetractRasterizer : state.RasterizerState,
                state.Effect,
                transform,
                clip);
            try
            {
                base.Draw(spriteBatch);
            }
            finally
            {
                spriteBatch.Pop();
            }
        }
    }

    private sealed class OptionUIRefs
    {
        public int Index;
        public LuxUIContainer Container;
        public LuxUIText Text;
        public DialogueTopicIcon Icon;
        public float HoverT;
        public float EntranceAlpha = 1f;
        public bool EntranceInteractable = true;
    }

    private sealed class DialogueOptionRow : LuxUIContainer
    {
        protected override float ResolveHeight(CalculatedStyle topMostDimensions)
        {
            float contentHeight = 0f;
            foreach (LuxUIContainer child in Children)
            {
                if (child.Visible)
                    contentHeight = Math.Max(contentHeight, child.ResolvedOuterHeight);
            }

            float height = Math.Max(OptionHeight, contentHeight + PaddingTop + PaddingBottom);
            return height + MarginTop + MarginBottom;
        }
    }

    private sealed class DialogueOptionPanel : LuxUIPanel
    {
        public float FixedHeight { get; set; }

        public DialogueOptionPanel(Asset<Texture2D> texture) : base(texture)
        {
        }

        protected override float ResolveHeight(CalculatedStyle topMostDimensions)
        {
            if (FixedHeight > 0f)
                return FixedHeight;

            float contentHeight = 0f;
            foreach (LuxUIContainer child in Children)
            {
                if (child.Visible)
                    contentHeight = Math.Max(contentHeight, child.Top.Pixels + child.ResolvedOuterHeight);
            }

            float minHeight = MinHeight.GetValue(topMostDimensions.Height);
            float height = Math.Max(minHeight, contentHeight + PaddingTop + PaddingBottom);
            return height + MarginTop + MarginBottom;
        }
    }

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
    private bool _layoutInsetsInitialized;
    private float _layoutInsetXApplied;
    private float _layoutExtraTopApplied;
    private float _layoutExtraOptionsTopApplied;
    private bool _panelWidthInitialized;
    private float _panelWidth;
    private float _panelWidthVelocity;
    private bool _optionsDetached;

    private bool _dragCandidate;
    private readonly DialogueDismissInput _dismissInput = new();
    private readonly DialogueElasticDrag _elasticDrag = new();
    private bool _isDragging;
    private DialogueLayoutEditTarget _dragTarget;
    private Vector2 _dragMouseStart;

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

    private void UpdateOptions(Core.DialogueParagraph paragraph, string language)
    {
        var availableOptions = Runtime.DialogueAPI.GetAvailableOptions();
        bool layoutModeChanged = ApplyOptionsLayoutMode(GetLayoutStyle());

        bool needsUpdate = layoutModeChanged || availableOptions.Count != _currentOptions.Count;
        if (!needsUpdate)
        {
            for (int i = 0; i < availableOptions.Count; i++)
            {
                if (availableOptions[i] != _currentOptions[i])
                {
                    needsUpdate = true;
                    break;
                }
            }
        }

        if (!needsUpdate)
            return;

        _currentOptions = new List<Core.DialogueOption>(availableOptions);
        _optionsContainer.ClearChildren();
        _compositionTextFits.Clear();
        _optionsEntranceElapsed = 0f;
        _optionUIRefs.Clear();
        _hoveredOptionIndex = -1;
        _lastPromptSoundOptionIndex = -1;

        for (int i = 0; i < _currentOptions.Count; i++)
        {
            var option = _currentOptions[i];
            string optionText = option.Text?.Get(language) ?? "";
            optionText = Runtime.DialogueTextFormatter.FormatForDisplay(optionText);
            int capturedIndex = i;

            var optionUI = CreateOptionUI(optionText, capturedIndex);
            _optionsContainer.AddChild(optionUI);
        }

        _optionsContainer.SetVisibleRecursive(_optionsVisible);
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

    private LuxUIContainer CreateOptionUI(string text, int index)
    {
        DialogueLayoutStyle layoutStyle = GetLayoutStyle();
        LuxUIContainer container;
        if (layoutStyle.UseDetachedOptionPanels)
        {
            var panel = new DialogueOptionPanel(ModContent.Request<Texture2D>(layoutStyle.OptionPanelTexturePath!, AssetRequestMode.AsyncLoad))
            {
                UseCenterStretch = true,
                CenterStretchPixels = layoutStyle.OptionPanelStretchPixels,
                AssetScale = layoutStyle.OptionPanelAssetScale,
                HorizontalEndCapPixels = layoutStyle.OptionPanelHorizontalEndCapPixels,
            };
            panel.PaddingLeft = layoutStyle.OptionPanelHorizontalPadding;
            panel.PaddingRight = layoutStyle.OptionPanelHorizontalPadding;
            panel.PaddingTop = layoutStyle.OptionPanelVerticalPadding;
            panel.PaddingBottom = layoutStyle.OptionPanelVerticalPadding;
            panel.MinHeight.Set(layoutStyle.OptionPanelMinHeight, 0f);
            container = panel;
        }
        else
        {
            container = new DialogueOptionRow();
        }

        container.Width.Set(0, 1f);
        container.Height.SetAuto(true);
        container.MarginTop = index > 0
            ? (layoutStyle.UseDetachedOptionPanels ? layoutStyle.OptionPanelSpacing : OptionSpacing)
            : 0f;

        var topicIcon = new DialogueTopicIcon(_textureTopicNotSelected, _textureTopicSelected);
        topicIcon.IgnoresMouseInteraction = true;
        topicIcon.Visible = layoutStyle.ShowOptionTopicIcon;
        if (layoutStyle.UseDetachedOptionPanels)
            topicIcon.Top.Set(0f, 0f);
        else if (_textureTopicNotSelected?.Value != null)
            topicIcon.Top.Set(-_textureTopicNotSelected.Value.Height + TopicIconNudgeDownPixels, 0f);
        else
            topicIcon.Top.Set(0f, 0f);
        topicIcon.MarginRight = 8f;
        container.AddChild(topicIcon);

        var textUI = new LuxUIText(text)
        {
            CustomFont = DialogueFontSystem.Font,
            TextScale = DialogueFontSystem.UiScale,
            SamplerStateOverride = DialogueFontSystem.TextSampler,
        };
        textUI.IgnoresMouseInteraction = true;
        textUI.TextLayout = TextLayout.AutoWrap;
        textUI.TextColor = Color.White;
        if (layoutStyle.UseDetachedOptionPanels)
            textUI.Top.Set(4f, 0f);
        float textOffset = layoutStyle.ShowOptionTopicIcon
            ? (_textureTopicNotSelected?.Value?.Width ?? 0f) + 8f
            : 0f;
        textUI.Left.Set(textOffset, 0f);
        textUI.Width.Set(-textOffset, 1f);
        if (layoutStyle.CenterOptionText)
        {
            textUI.Top.Set(0f, 0.5f);
            textUI.ApplyTextOrigin = true;
            textUI.TextOriginX = 0.5f;
            textUI.TextOriginY = 0.5f;
        }
        container.AddChild(textUI);

        container.OnLeftClick += (evt, elem) =>
        {
            if (_isDragging || _fadeOutRequested)
                return;
            _selectedOption = index;
        };
        _optionUIRefs.Add(new OptionUIRefs
        {
            Index = index,
            Container = container,
            Text = textUI,
            Icon = topicIcon,
            HoverT = 0f,
        });

        return container;
    }

    private DialogueLayoutStyle GetLayoutStyle()
        => PortraitResolver.GetLayoutStyle(GetCurrentDialogueNpc(), GetCurrentScriptSourcePath());

    private bool ApplyOptionsLayoutMode(DialogueLayoutStyle layoutStyle)
    {
        bool shouldDetach = layoutStyle.UseDetachedOptionPanels;
        if (_optionsDetached == shouldDetach)
            return false;

        if (shouldDetach)
        {
            _contentContainer.RemoveChild(_optionsSizer);
            base.AddChild(_optionsSizer);
        }
        else
        {
            base.RemoveChild(_optionsSizer);
            _contentContainer.AddChild(_optionsSizer);
        }

        _optionsDetached = shouldDetach;
        _panelWidthInitialized = false;
        return true;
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

    private bool ShouldPlayOptionPromptSound()
    {
        NPC npc = GetCurrentDialogueNpc();
        if (npc == null)
            return false;

        string scriptSourcePath = GetCurrentScriptSourcePath();
        return PortraitResolver.ShouldPlayOptionPromptSound(npc, scriptSourcePath);
    }

    private void TryPlayOptionPromptSound(int index)
    {
        if (!ShouldPlayOptionPromptSound())
            return;

        if (_lastPromptSoundOptionIndex == index)
            return;

        _lastPromptSoundOptionIndex = index;
        SoundEngine.PlaySound(OptionPromptSound with
        {
            Volume = 0.6f,
            Pitch = Main.rand.NextFloat(-0.03f, 0.03f),
        });
    }

    private void UpdateHoveredOption()
    {
        bool optionsInteractable = (!_useEntryAnimation || _entryFrame.IsComplete) &&
            IsTypingComplete && _optionsVisible && _optionsFadeProgress >= OptionsInteractableFadeThreshold;
        if (!optionsInteractable)
        {
            _hoveredOptionIndex = -1;
            _lastPromptSoundOptionIndex = -1;
            return;
        }

        Vector2 mouse = LuxUI.ActiveInstance.MousePosition;

        int hovered = -1;
        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            if (_optionUIRefs[i].EntranceInteractable && _optionUIRefs[i].Container.Visible && _optionUIRefs[i].Container.ContainsPoint(mouse))
            {
                hovered = _optionUIRefs[i].Index;
                break;
            }
        }

        if (hovered == _hoveredOptionIndex)
            return;

        _hoveredOptionIndex = hovered;
        if (_hoveredOptionIndex == -1)
        {
            _lastPromptSoundOptionIndex = -1;
            return;
        }

        TryPlayOptionPromptSound(_hoveredOptionIndex);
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

    private void UpdateDragAndZoom(float dt)
    {
        string scriptSourcePath = GetCurrentScriptSourcePath();
        IDialogueLayoutEditStrategy editor = PortraitResolver.GetLayoutEditStrategy(_targetNPC, scriptSourcePath);
        if (editor == null || !editor.IsEnabled)
        {
            _dragCandidate = false;
            _isDragging = false;
            _elasticDrag.Release();
            _elasticDrag.Update(_animationTiming.ScaleDelta(dt));
            return;
        }

        if (_fadeOutRequested || _targetNPC == null || (_useEntryAnimation && !_entryFrame.IsComplete))
        {
            _dragCandidate = false;
            _isDragging = false;
            _elasticDrag.Release();
            _elasticDrag.Update(_animationTiming.ScaleDelta(dt));
            return;
        }

        LuxUI ui = LuxUI.ActiveInstance;
        Vector2 mouse = ui.MousePosition;
        bool leftPressed = PlayerInput.Triggers.JustPressed.MouseLeft;
        bool leftDown = Main.mouseLeft && Main.hasFocus;

        bool elastic = GetLayoutStyle().ReferenceComposition != null;
        Rectangle avatarRect = _avatarClip.GetDimensions().ToRectangle();

        bool overOption = false;
        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            if (!_optionUIRefs[i].Container.Visible)
                continue;
            if (_optionUIRefs[i].Container.ContainsPoint(mouse))
            {
                overOption = true;
                break;
            }
        }

        bool overAvatar = avatarRect.Contains(mouse.ToPoint());
        bool overPanel = _panel.ContainsPoint(mouse) && !overOption;

        if (!_dragCandidate && !_isDragging && leftPressed)
        {
            if (overAvatar)
            {
                _dragCandidate = true;
                _dragTarget = DialogueLayoutEditTarget.Avatar;
                _dragMouseStart = mouse;
                if (elastic)
                    _elasticDrag.Begin(Math.Clamp(ui.GetDimensions().Width * 0.055f, 40f, 140f));
                else
                    editor.BeginDrag(_dragTarget);
            }
            else if (overPanel)
            {
                _dragCandidate = true;
                _dragTarget = DialogueLayoutEditTarget.Panel;
                _dragMouseStart = mouse;
                if (elastic)
                    _elasticDrag.Begin(Math.Clamp(ui.GetDimensions().Width * 0.055f, 40f, 140f));
                else
                    editor.BeginDrag(_dragTarget);
            }
        }

        if (_dragCandidate || _isDragging)
        {
            if (!leftDown)
            {
                _dragCandidate = false;
                _isDragging = false;
                _elasticDrag.Release();
            }
            else
            {
                Vector2 delta = mouse - _dragMouseStart;
                if (!_isDragging && (Math.Abs(delta.X) > 4f || Math.Abs(delta.Y) > 4f))
                    _isDragging = true;

                if (_isDragging)
                {
                    if (elastic)
                        _elasticDrag.Pull(delta.X, delta.Y);
                    else
                    {
                        Vector2 rootSize = new(ui.GetDimensions().Width, ui.GetDimensions().Height);
                        Vector2 screenSize = new(Main.screenWidth / Main.UIScale, Main.screenHeight / Main.UIScale);
                        editor.Drag(_dragTarget, delta, rootSize, screenSize);
                    }
                }
            }
        }

        _elasticDrag.Update(_animationTiming.ScaleDelta(dt));
        int scroll = PlayerInput.ScrollWheelDeltaForUI;
        bool controlHeld = Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftControl) ||
            Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.RightControl);
        if (Main.hasFocus && controlHeld && scroll != 0 && !_isDragging && !_dragCandidate)
        {
            if (overAvatar)
            {
                float f = scroll > 0 ? 1.05f : 1f / 1.05f;
                editor.Scale(DialogueLayoutEditTarget.Avatar, f);
            }
            else if (overPanel)
            {
                float f = scroll > 0 ? 1.05f : 1f / 1.05f;
                editor.Scale(DialogueLayoutEditTarget.Panel, f);
            }
        }
    }

    private bool IsPointerOverDialogue(Vector2 mouse)
    {
        if (_panel.Visible && _panel.ContainsPoint(mouse) ||
            _avatarClip.Visible && _avatarClip.GetDimensions().ToRectangle().Contains(mouse.ToPoint()) ||
            _nextStepButton.Visible && _nextStepButton.ContainsPoint(mouse))
            return true;

        // The nameplate is decorative, but its rotated surface is still part of the dialogue UI.
        Vector2 namePoint = Vector2.Transform(mouse - _nameplateMotion.Pivot - _nameplateMotion.Translation,
            Matrix.CreateRotationZ(-_nameplateMotion.Rotation)) + _nameplateMotion.Pivot;
        if (_nameplateDecoration.Visible && _nameplateDecoration.ContainsPoint(namePoint))
            return true;
        foreach (OptionUIRefs option in _optionUIRefs)
            if (option.Container.Visible && option.Container.ContainsPoint(mouse))
                return true;
        foreach (LuxUIContainer history in _historyContainer.Children)
            if (history.Visible && history.ContainsPoint(mouse))
                return true;
        return false;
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

    private void UpdateOptionsReveal(float dt)
    {
        bool shouldShow = (!_useEntryAnimation || _entryFrame.IsComplete) &&
            IsTypingComplete && _currentOptions.Count > 0;

        if (shouldShow)
        {
            if (!_optionsVisible)
            {
                _optionsVisible = true;
                _optionsFadeProgress = 0f;
                _optionsContainer.SetVisibleRecursive(true);
            }

            _optionsFadeProgress = OptionsFadeInDuration <= 0f
                ? 1f
                : Math.Min(1f, _optionsFadeProgress + dt / OptionsFadeInDuration);
        }
        else
        {
            if (_optionsVisible)
            {
                _optionsFadeProgress = OptionsFadeOutDuration <= 0f
                    ? 0f
                    : Math.Max(0f, _optionsFadeProgress - dt / OptionsFadeOutDuration);

                if (_optionsFadeProgress <= 0f)
                {
                    _optionsFadeProgress = 0f;
                    _optionsVisible = false;
                    _optionsContainer.SetVisibleRecursive(false);
                }
            }
            else
            {
                _optionsFadeProgress = 0f;
            }
        }

        bool interactable = (!_useEntryAnimation || _entryFrame.IsComplete) &&
            IsTypingComplete && _optionsVisible && _optionsFadeProgress >= OptionsInteractableFadeThreshold;
        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            _optionUIRefs[i].Container.IgnoresMouseInteraction = !interactable || !_optionUIRefs[i].EntranceInteractable;
        }
    }

    private void UpdateOptionHoverAnimation(float dt)
    {
        float maxDelta = OptionHoverTransitionDuration <= 0f ? 1f : MathHelper.Clamp(dt / OptionHoverTransitionDuration, 0f, 1f);

        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            var option = _optionUIRefs[i];
            float target = option.Index == _hoveredOptionIndex ? 1f : 0f;
            option.HoverT = MoveTowards(option.HoverT, target, maxDelta);

            float eased = UIEasing.SmootherStep(option.HoverT);
            option.Text.GfxOffset = new Vector2(MathF.Round(OptionHoverTextShiftPixels * eased), 0f);
            option.Icon.SelectedLerp = eased;
        }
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
