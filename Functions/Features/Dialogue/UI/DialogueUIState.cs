using System;
using System.Collections.Generic;
using Luxcinder.Configs;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.Features.Dialogue.UI.Avatars;
using Luxcinder.Functions.Features.Dialogue.UI.Portraits;
using Luxcinder.Functions.Features.Dialogue.UI.Typewriter;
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

namespace Luxcinder.Functions.Features.Dialogue.UI;

/// <summary>
/// 对话 UI 状态。
/// </summary>
public class DialogueUIState : LuxUIState
{
    // =============== 布局参数（百分比为主） ===============
    private const float PanelWidthPercent = 0.5f;      // 面板宽度：屏幕 50%
    private const float PanelStableWidthPercent = 0.42f; // 短句也保持稳定的基础宽度
    private const float PanelMaxWidth = 600f;          // 最大宽度
    private const float PanelMinWidth = 220f;          // 最小宽度
    private const float PanelPadding = 24f;            // 内边距
    private const int PanelCornerSize = 32;             // DialoguePanel.png 四角实际尺寸
    private const float OptionHeight = 36f;            // 选项高度
    private const float OptionSpacing = 8f;            // 选项间距
    private const float AvatarSize = 144f;             // 头像大小（+50%）
    private const float HeaderSpacing = 12f;           // 头像与面板间距

    private const float EmoteIconSizePercentOfAvatar = 0.34f;
    private const float EmoteIconScaleMultiplier = 1.5f; // 放大 50%

    // ---- 定位调参（集中到这里，避免“到处都是神秘数字”）----
    private const float PanelShiftLeftPercentOfWidth = 0f;                 // 整体向左：按面板宽度百分比
    private const float PanelAnchorOffsetFromNpcY = 120f;                  // 面板锚点：NPC 位置向下多少像素（UI 坐标）
    private const float PanelExtraOffsetY = 0f;                            // 面板额外下移（像素，留给临时微调）

    private const float HeaderBottomLineBaseOffsetFromPanelTop = -32f;     // 头像/装饰底部基准线相对面板 Top 的偏移（负值=在面板上方）
    private const float HeaderShiftDownPercentOfAvatar = 0.30f;            // 头像区整体向下：按头像尺寸百分比（红框）
    private const float LayeredHeaderShiftUpPercentOfAvatar = 0.10f;       // 动态头像向上：按头像尺寸百分比

    // =============== 动画参数 ===============
    private const float FadeInDuration = 0.4f;
    private const float FadeOutDuration = 0.3f;
    private const float DialogueTextOffsetY = 5f;
    private const int DialogueStableMinLines = 3;
    private const float SlideDistance = 20f;
    private const float TypewriterCharsPerSecond = 25f;

    private const int NextStepHoverFrames = 5;          // 下一步按钮动画帧数
    private const int NextStepFrameTime = 6;            // 下一步按钮每帧时间
    private const float NextStepFadeInDuration = 0.5f;
    private const float NextStepFadeOutDuration = 0.12f;
    private const float NextStepPulseScale = 0.03f;
    private const float NextStepPulseSpeed = 10f;
    private const float ParagraphFadeOutDuration = 0.22f;
    private const float ParagraphFadeInDuration = 0.22f;
    private const float ParagraphFloatInPixels = 2f;
    private const float ParagraphFloatInDuration = 0.24f;
    // Keep the panel responsive while staying close to critical damping so width changes do not wobble.
    private const float PanelSpringStrength = 120f;
    private const float PanelSpringDamping = 24f;

    private const float OptionsFadeInDuration = 0.12f;
    private const float OptionsFadeOutDuration = 0.08f;
    private const float OptionsInteractableFadeThreshold = 0.5f;

    private const float OptionHoverTransitionDuration = 0.08f;
    private const float OptionHoverTextShiftPixels = 6f;

    // 选项悬停高亮颜色（淡亮紫）
    private static readonly Color OptionHoverColor = new(154, 149, 232);

    // 话题图标（左侧）微调：往下挪一点点，让它和文字更贴近
    private const float TopicIconNudgeDownPixels = 20f;


    // =============== UI 组件 ===============
    private LuxUIPanel _panel;
    private string _panelTexturePath = string.Empty;
    private LuxUIVerticalAlign _contentContainer;
    private LuxUISmoothHeight _dialogueTextSizer;
    private LuxUIText _dialogueText;
    private LuxUISmoothHeight _optionsSizer;
    private LuxUIVerticalAlign _optionsContainer;
    private BlinkingAvatar _legacyAvatar;
    private LayeredSpriteSheetDialogueAvatar _layeredAvatar;
    private bool _useLayeredAvatar;
    private DialogueAvatarStyle? _appliedLayeredAvatarStyle;
    private AvatarEmoteIcon _avatarEmoteIcon;
    private LuxUIText _npcNameText;
    private LuxUIFramedImage _nextStepButton;
    private Asset<Texture2D> _textureNextStepHover;
    private AvatarPopupText _avatarPopupText;
    private Asset<Texture2D> _textureExclamationMark;
    private int _lastExclamationEmoteParagraphIndex = -1;
    private string _lastExclamationEmoteScriptSourcePath = string.Empty;

    // 对话选项左侧指示图标
    private Asset<Texture2D> _textureTopicNotSelected;
    private Asset<Texture2D> _textureTopicSelected;

    private LuxUIImage _nameplateDecoration;
    private string _nameplateDecorationPath;

    private sealed class OptionUIRefs
    {
        public int Index;
        public LuxUIContainer Container;
        public LuxUIText Text;
        public DialogueTopicIcon Icon;
        public float HoverT;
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
        public DialogueOptionPanel(Asset<Texture2D> texture) : base(texture)
        {
        }

        protected override float ResolveHeight(CalculatedStyle topMostDimensions)
        {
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

    // =============== 状态变量 ===============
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

    private static readonly SoundStyle OptionPromptSound = new("Luxcinder/Assets/Sounds/UI/OptionPromptSound")
    {
        MaxInstances = 6,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest,
    };

    /// <summary>
    /// 是否已完成打字
    /// </summary>
    public bool IsTypingComplete => _typewriter.IsComplete;

    /// <summary>
    /// 获取并清除选择的选项
    /// </summary>
    public int GetAndClearSelectedOption()
    {
        int result = _selectedOption;
        _selectedOption = -1;
        return result;
    }

    public override void OnInitialize()
    {
        // 背景面板
        _panel = new LuxUIPanel(
            ModContent.Request<Texture2D>(DialogueAssetPaths.DialoguePanel, AssetRequestMode.AsyncLoad),
            PanelCornerSize, PanelCornerSize, PanelCornerSize, PanelCornerSize);
        _panelTexturePath = DialogueAssetPaths.DialoguePanel;
        _panel.Width.Set(0, PanelWidthPercent);
        _panel.Height.SetAuto(true);
        _panel.SetPadding(PanelPadding);
        _panel.OverflowHidden = true;
        _panel.OnLeftClick += OnPanelClick;

        // 内容垂直布局
        _contentContainer = new LuxUIVerticalAlign();
        _contentContainer.Width.Set(0, 1f);
        _contentContainer.Height.SetAuto(true);
        _panel.AddChild(_contentContainer);

        // 对话文本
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

        _dialogueText = new LuxUIText("");
        _dialogueText.TextLayout = TextLayout.AutoWrap;
        _dialogueText.Width.Set(0, 1f);
        _dialogueTextSizer.AddChild(_dialogueText);

        // 选项容器
        _optionsSizer = new LuxUISmoothHeight
        {
            UseSpring = true,
            SpringStrength = PanelSpringStrength,
            SpringDamping = PanelSpringDamping,
            SnapPixels = 0.5f,
            // 选项淡出/隐藏时仍占位，避免面板高度在打字阶段上下抽动
            IncludeInvisibleChildren = true,
            UpdateAutomatically = false,
        };
        _optionsSizer.Width.Set(0, 1f);
        _optionsSizer.Height.SetAuto(true);
        _optionsSizer.MarginTop = 16f;
        _contentContainer.AddChild(_optionsSizer);

        _optionsContainer = new LuxUIVerticalAlign();
        _optionsContainer.Width.Set(0, 1f);
        _optionsContainer.Height.SetAuto(true);
        _optionsSizer.AddChild(_optionsContainer);

        // 头像
        _legacyAvatar = new BlinkingAvatar();
        _legacyAvatar.BlinkFrameIndex = -1;
        _legacyAvatar.Width.Set(AvatarSize, 0);
        _legacyAvatar.Height.Set(AvatarSize, 0);

        _layeredAvatar = new LayeredSpriteSheetDialogueAvatar();
        _layeredAvatar.Width.Set(AvatarSize, 0);
        _layeredAvatar.Height.Set(AvatarSize, 0);
        _layeredAvatar.Visible = false;
        _useLayeredAvatar = false;

        // 名牌装饰（由 Portrait Profile 决定是否启用以及使用哪个贴图）
        _nameplateDecoration = new LuxUIImage(TextureAssets.MagicPixel);
        _nameplateDecoration.Visible = false;
        _nameplateDecoration.AllowResizingDimensions = true;
        _nameplateDecoration.ScaleToFit = false;
        _nameplateDecoration.ImageScale = 1f;
        _nameplateDecorationPath = string.Empty;

        // NPC 名字
        _npcNameText = new LuxUIText("");
        _npcNameText.TextColor = Color.Gold;

        // 头像旁的弹字（自言自语）
        _avatarPopupText = new AvatarPopupText();

        // 头像右上角的提示图标（感叹号等）
        // 这里用 ImmediateLoad，避免 AsyncLoad 时序导致“触发了但没画出来”。
        _textureExclamationMark = ModContent.Request<Texture2D>(
            DialogueAssetPaths.AvatarComponentsRoot + "/ExclamationMark1",
            AssetRequestMode.ImmediateLoad);
        _avatarEmoteIcon = new AvatarEmoteIcon
        {
            IgnoresMouseInteraction = true,
            Visible = false,
        };

        // 下一步提示：只使用 NextStep_Hover 动画（NextStep.png 已弃用）
        _textureNextStepHover = ModContent.Request<Texture2D>(DialogueAssetPaths.NextStepHover, AssetRequestMode.AsyncLoad);

        _nextStepButton = new LuxUIFramedImage(_textureNextStepHover, NextStepHoverFrames, NextStepFrameTime);

        // 对话选项指示图标（左侧）
        _textureTopicNotSelected = ModContent.Request<Texture2D>(DialogueAssetPaths.TopicNotSelected, AssetRequestMode.AsyncLoad);
        _textureTopicSelected = ModContent.Request<Texture2D>(DialogueAssetPaths.TopicSelected, AssetRequestMode.AsyncLoad);
        _nextStepButton.NormalizedOrigin = Vector2.One;
        _nextStepButton.Visible = false;
        _nextStepButton.OnLeftClick += OnNextStepClick;

        // 位置信息会在 UpdateLayout 里根据面板实时计算：
        // - 放到 UIState 顶层绘制，避免被 Panel 的 scissor 裁剪
        // - 轻微“外扩”到边框外，让提示更自然

        // 头像放在面板之前加入，使其绘制在对话框下层（被对话框遮挡下半身，头部露出）
        base.AddChild(_legacyAvatar);
        base.AddChild(_layeredAvatar);
        base.AddChild(_panel);
        base.AddChild(_nameplateDecoration); // 名牌装饰在头像旁边（可选）
        base.AddChild(_npcNameText);
        base.AddChild(_avatarPopupText);
        base.AddChild(_nextStepButton);
        base.AddChild(_avatarEmoteIcon); // 始终在最上层（盖过头像/按钮等）
    }

    private void OnPanelClick(LuxUIMouseEvent evt, LuxUIContainer element)
    {
        if (!IsTypingComplete)
        {
            // 点击面板只能跳过打字机效果
            _typewriter.Skip();
            if (GetLayoutStyle().AnimatePanelToTypewriterText)
            {
                _panelWidthInitialized = false;
                _dialogueTextSizer.ResetSmoothing();
            }
        }
        else if (_currentOptions.Count == 0)
        {
            // 点击面板继续下一步
            _selectedOption = 0;
        }
    }

    private void OnNextStepClick(LuxUIMouseEvent evt, LuxUIContainer element)
    {
        if (IsTypingComplete && _currentOptions.Count == 0)
        {
            // 点击下一步按钮
            _selectedOption = 0;
        }
    }

    public override void OnActivate()
    {
        _isFadingIn = true;
        _isAnimating = true;
        _animTimer = 0f;
        _alpha = 0f;
        _slideOffset = -SlideDistance;
        _avatarEmoteIcon?.Stop();
        _lastExclamationEmoteParagraphIndex = -1;
        _lastExclamationEmoteScriptSourcePath = string.Empty;
    }

    public override void OnDeactivate()
    {
        _isFadingIn = false;
        _isAnimating = true;
        _animTimer = 0f;
    }

    /// <summary>
    /// 设置对话内容
    /// </summary>
    public void SetDialogue(Core.DialogueParagraph paragraph, string language)
    {
        if (paragraph == null)
            return;

        bool paragraphChanged = !ReferenceEquals(_currentParagraphRef, paragraph);
        if (paragraphChanged)
        {
            _currentParagraphRef = paragraph;
            _customActionsFiredForCurrentParagraph = false;
        }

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

            _dialogueText.BeginQuickFadeFromCurrent(ParagraphFadeOutDuration, ParagraphFadeInDuration);
            _typewriter.Reset(newText);
            _typewriterSoundCooldown = 0f;
            _nextStepPromptVisible = false;
            _nextStepPromptProgress = 0f;
            if (_nextStepButton != null)
                _nextStepButton.Visible = false;

            // 段落切换时，选项应立即隐藏，避免与新段落的打字机并行出现
            _optionsFadeProgress = 0f;
            _optionsVisible = false;
            _optionsContainer?.SetVisibleRecursive(false);
            _hoveredOptionIndex = -1;
            _lastPromptSoundOptionIndex = -1;

            _paragraphFloatTimer = 0f;

            // 文本组件保存完整段落；实际高度按当前布局策略选择完整文本或已显示文本。
            _dialogueText.SetText(_typewriter.Text);
            _dialogueText.SetTypewriterVisibleText("");
            _customActionsFiredForCurrentParagraph = false;
        }

        // 更新头像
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
            // 触发只做一次：防止某些情况下段落引用不稳定导致每帧 Trigger，把 elapsed 永远刷回 0 而“看不见”。
            int pIndex = paragraph.Index;
            if (pIndex != _lastExclamationEmoteParagraphIndex ||
                !string.Equals(scriptSourcePath, _lastExclamationEmoteScriptSourcePath, StringComparison.Ordinal))
            {
                _avatarEmoteIcon.Trigger(_textureExclamationMark);
                _lastExclamationEmoteParagraphIndex = pIndex;
                _lastExclamationEmoteScriptSourcePath = scriptSourcePath ?? string.Empty;
            }
        }

        // 更新选项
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

        // 检查是否需要更新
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

        // UpdateOptions 可能在“选项隐藏中”重建子节点，需同步 Visible，避免子节点漏显示
        _optionsContainer.SetVisibleRecursive(_optionsVisible);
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

        // 左侧图标：默认未选中，悬停时切换为选中图标
        var topicIcon = new DialogueTopicIcon(_textureTopicNotSelected, _textureTopicSelected);
        topicIcon.IgnoresMouseInteraction = true;
        // 与文本顶边对齐（文本从 Top=0 开始绘制）
        // 图标向上移动 1 个贴图高度（按你的需求：和文字对齐）
        if (layoutStyle.UseDetachedOptionPanels)
            topicIcon.Top.Set(0f, 0f);
        else if (_textureTopicNotSelected?.Value != null)
            topicIcon.Top.Set(-_textureTopicNotSelected.Value.Height + TopicIconNudgeDownPixels, 0f);
        else
            topicIcon.Top.Set(0f, 0f);
        topicIcon.MarginRight = 8f;
        container.AddChild(topicIcon);

        var textUI = new LuxUIText(text);
        textUI.IgnoresMouseInteraction = true;
        textUI.TextLayout = TextLayout.AutoWrap;
        textUI.TextColor = Color.White;
        if (layoutStyle.UseDetachedOptionPanels)
            textUI.Top.Set(4f, 0f);
        float textOffset = (_textureTopicNotSelected?.Value?.Width ?? 0f) + 8f;
        textUI.Left.Set(textOffset, 0f);
        textUI.Width.Set(-textOffset, 1f);
        container.AddChild(textUI);

        container.OnLeftClick += (evt, elem) => _selectedOption = index;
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
        bool optionsInteractable = IsTypingComplete && _optionsVisible && _optionsFadeProgress >= OptionsInteractableFadeThreshold;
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
            if (_optionUIRefs[i].Container.Visible && _optionUIRefs[i].Container.ContainsPoint(mouse))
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
        base.Update(gameTime);

        // ESC 关闭对话
        if (PlayerInput.Triggers.JustPressed.Inventory)
        {
            Runtime.DialogueAPI.Close();
            return;
        }

        // 更新动画
        UpdateAnimation(gameTime);

        // 更新打字机效果
        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _typewriterSoundCooldown = Math.Max(0f, _typewriterSoundCooldown - dt);
        DialogueTypewriterSettings typewriterSettings = GetTypewriterSettings();
        DialogueTypewriterAdvance advance = _typewriter.Update(
            dt,
            GetEffectiveTypewriterCharsPerSecond(typewriterSettings),
            typewriterSettings);
        if (advance.ContainsNonWhitespace)
            PlayTypewriterSound(advance.StartTextIndex, advance.AddedTextLength);

        // 更新显示文本
        _dialogueText.SetTypewriterVisibleText(_typewriter.VisibleText);
        TryRunCustomActionsAfterTypewriterComplete();

        if (_useLayeredAvatar)
        {
            _layeredAvatar.SetTyping(_typewriter.IsTyping);
        }

        // 段落切换的“轻微上浮”过渡（只影响绘制，不影响布局）
        UpdateParagraphFloat(dt);

        // 选项：打字完成后渐显，并在切换段落时隐藏
        UpdateOptionsReveal(dt);
        UpdateHoveredOption();
        UpdateOptionHoverAnimation(dt);

        // 下一步按钮显示/渐显
        UpdateNextStepPrompt(dt);

        // 更新布局位置
        UpdateLayout(dt);

        // 更新 NPC 名字
        if (_targetNPC != null)
        {
            _npcNameText.SetText(_targetNPC.GivenOrTypeName);
        }

        // 鼠标交互
        bool optionHovered = false;
        for (int i = 0; i < _optionUIRefs.Count && !optionHovered; i++)
            optionHovered = _optionUIRefs[i].Container.IsMouseHovering;

        if (_panel.IsMouseHovering || optionHovered)
        {
            Main.LocalPlayer.mouseInterface = true;
        }

        // 每帧应用透明度（确保 UI 可见）
        ApplyAlpha();
    }

    private void UpdateAnimation(GameTime gameTime)
    {
        if (!_isAnimating)
            return;

        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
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
            _alpha = _isFadingIn ? 1f : 0f; // 确保动画结束时 alpha 为明确值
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
        if (_paragraphFloatTimer >= ParagraphFloatInDuration)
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
        bool shouldShow = IsTypingComplete && _currentOptions.Count > 0;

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

        bool interactable = IsTypingComplete && _optionsVisible && _optionsFadeProgress >= OptionsInteractableFadeThreshold;
        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            _optionUIRefs[i].Container.IgnoresMouseInteraction = !interactable;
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
        _panel.Alpha = a;
        _dialogueText.TextColor = Color.White * a;
        _npcNameText.TextColor = Color.Gold * a;
        if (_legacyAvatar != null)
            _legacyAvatar.Color = Color.White * a;
        if (_layeredAvatar != null)
            _layeredAvatar.Color = Color.White * a;
        if (_nameplateDecoration != null)
            _nameplateDecoration.Color = Color.White * a;
        if (_avatarPopupText != null)
            _avatarPopupText.MasterAlpha = a;
        if (_avatarEmoteIcon != null)
            _avatarEmoteIcon.MasterAlpha = a;
        if (_nextStepButton != null)
        {
            float nextAlpha = UIEasing.SmootherStep(_nextStepPromptProgress);
            _nextStepButton.Color = Color.White * (a * nextAlpha);
        }

        float optionsAlpha = _optionsVisible ? UIEasing.SmootherStep(_optionsFadeProgress) : 0f;
        float optionA = a * optionsAlpha;
        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            var option = _optionUIRefs[i];
            float hover = UIEasing.SmootherStep(option.HoverT);
            var optionColor = Color.Lerp(Color.White, OptionHoverColor, hover) * optionA;
            if (option.Container is LuxUIPanel optionPanel)
                optionPanel.Alpha = optionA;
            option.Icon.Color = Color.White * optionA;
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

        bool shouldShow = IsTypingComplete && _currentOptions.Count == 0;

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

        // 呼吸：保持右下角对齐（Origin=BottomRight），轻微提示玩家“可以继续”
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

        // NPC 屏幕位置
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
        _panel.UseCenterStretch = PortraitResolver.UseCenterStretchPanel(_targetNPC, scriptSourcePath);
        _panel.AssetScale = layoutStyle.PanelAssetScale;
        _panel.HorizontalEndCapPixels = layoutStyle.PanelHorizontalEndCapPixels;
        _panel.SetPadding(layoutStyle.PanelPadding);
        _dialogueTextSizer.MinimumTargetOuterHeight = FontAssets.MouseText.Value.LineSpacing * layoutStyle.DialogueMinimumLines;
        _dialogueText.SizeToTypewriterVisibleText = layoutStyle.AnimatePanelToTypewriterText;

        float screenWidth = Main.screenWidth / Main.UIScale;
        float targetPanelWidth = layoutStyle.UseFixedScreenComposition
            ? CalculateFixedPanelWidth(screenWidth, layoutStyle, headerStyle.ContentInsetX)
            : CalculatePanelWidth(screenWidth, headerStyle.ContentInsetX, includeOptions: true);
        float panelWidth = UpdatePanelWidth(targetPanelWidth, dt);
        if (layoutStyle.UseFixedScreenComposition && layoutStyle.AnimatePanelToTypewriterText)
        {
            float visibleTextWidth = CalculateFixedPanelWidthForText(
                screenWidth,
                layoutStyle,
                headerStyle.ContentInsetX,
                _typewriter.VisibleText);
            panelWidth = Math.Max(panelWidth, visibleTextWidth);
            (float minWidth, float maxWidth) = GetFixedPanelWidthBounds(screenWidth, layoutStyle);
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

        // 可选：Y 向下也做个软限制（用上一帧的高度，避免第一次布局时高度为 0）
        float uiScreenHeight = Main.screenHeight / Main.UIScale;
        float panelHeightForClamp = _panel.ResolvedOuterHeight;
        if (layoutStyle.UseFixedScreenComposition && panelHeightForClamp > 1f)
        {
            float maxPanelX = screenWidth - panelWidth - 10f;
            panelX = Math.Clamp(panelX, 10f, Math.Max(10f, maxPanelX));

            float optionsHeight = layoutStyle.UseDetachedOptionPanels ? _optionsSizer.ResolvedOuterHeight : 0f;
            panelY = DialogueLayoutMath.ClampPanelTop(
                panelY,
                uiScreenHeight,
                panelHeightForClamp,
                layoutStyle.OptionsOffsetFromPanelBottom,
                optionsHeight);
        }

        if (panelHeightForClamp > 1f)
            panelY = Math.Clamp(panelY, 10f, uiScreenHeight - panelHeightForClamp - 10f);

        // 确保不超出屏幕
        panelX = Math.Clamp(panelX, 10f, screenWidth - panelWidth - 10f);
        panelX = MathF.Round(panelX);
        panelY = MathF.Round(panelY);

        _panel.Left.Set(panelX, 0);
        _panel.Top.Set(panelY, 0);

        _legacyAvatar.Width.Set(layoutStyle.AvatarSize.X, 0f);
        _legacyAvatar.Height.Set(layoutStyle.AvatarSize.Y, 0f);
        _layeredAvatar.Width.Set(layoutStyle.AvatarSize.X, 0f);
        _layeredAvatar.Height.Set(layoutStyle.AvatarSize.Y, 0f);

        // 头像与装饰的底部基准线：相对面板 Top（再按需求下移 / 动态头像上移）
        float headerDownShift = AvatarSize * HeaderShiftDownPercentOfAvatar;
        float bottomLineY = panelY + HeaderBottomLineBaseOffsetFromPanelTop + headerStyle.HeaderOffsetY + headerDownShift;
        float layeredHeaderShiftUp = _useLayeredAvatar ? AvatarSize * LayeredHeaderShiftUpPercentOfAvatar : 0f;
        float headerBottomLineY = bottomLineY - layeredHeaderShiftUp;

        // 头像位置：左对齐面板（分层头像可用 Style 做微调）
        Vector2 layeredGroupOffset = (_useLayeredAvatar && _appliedLayeredAvatarStyle.HasValue)
            ? _appliedLayeredAvatarStyle.Value.GroupOffsetPixels
            : Vector2.Zero;

        float avatarX = layoutStyle.UseFixedScreenComposition
            ? Math.Clamp(fixedAvatarX, 10f, Math.Max(10f, screenWidth - layoutStyle.AvatarSize.X - 10f))
            : panelX;
        float avatarY = layoutStyle.UseFixedScreenComposition
            ? Math.Clamp(fixedAvatarY, 10f, Math.Max(10f, uiScreenHeight - layoutStyle.AvatarSize.Y - 10f))
            : headerBottomLineY - AvatarSize;
        avatarX = MathF.Round(avatarX + layeredGroupOffset.X);
        avatarY = MathF.Round(avatarY + layeredGroupOffset.Y);
        _legacyAvatar.Left.Set(avatarX, 0);
        _legacyAvatar.Top.Set(avatarY, 0);
        _layeredAvatar.Left.Set(avatarX, 0);
        _layeredAvatar.Top.Set(avatarY, 0);

        if (_avatarEmoteIcon != null)
        {
            float iconAnchorX = avatarX + layoutStyle.AvatarSize.X * 0.86f;
            float iconAnchorY = avatarY - layoutStyle.AvatarSize.Y * 0.03f;
            _avatarEmoteIcon.Left.Set(MathF.Round(iconAnchorX), 0f);
            _avatarEmoteIcon.Top.Set(MathF.Round(iconAnchorY), 0f);
            _avatarEmoteIcon.TargetSizePixels = AvatarSize * EmoteIconSizePercentOfAvatar * EmoteIconScaleMultiplier;
            _avatarEmoteIcon.DriftPixels = new Vector2(AvatarSize * 0.22f, -AvatarSize * 0.28f);
        }

        // 头像旁弹字锚点：用于“确认接取任务”后的小吐槽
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
            // 按需加载贴图
            string decoPath = headerStyle.NameplateDecorationTexturePath;
            if (!string.IsNullOrWhiteSpace(decoPath) && decoPath != _nameplateDecorationPath && ModContent.HasAsset(decoPath))
            {
                _nameplateDecoration.SetImage(ModContent.Request<Texture2D>(decoPath));
                _nameplateDecorationPath = decoPath;
            }

            _nameplateDecoration.NormalizedOrigin = new Vector2(0f, 1f); // 底部锚点
            _nameplateDecoration.Visible = true;

            var decoHeight = _nameplateDecoration.GetDimensions().Height;
            float decoX = avatarX + AvatarSize + headerStyle.DecorationOffsetFromAvatarRightX + headerStyle.NameplateOffsetX;
            float nameplateGroupShiftY = AvatarSize * headerStyle.NameplateGroupOffsetYPercentOfAvatar + headerStyle.NameplateGroupOffsetYPixels;
            float decoY = headerBottomLineY - decoHeight + nameplateGroupShiftY; // 布局位置仍需设置 Top

            _nameplateDecoration.Left.Set(decoX, 0);
            _nameplateDecoration.Top.Set(decoY, 0);

            // 名字位置：显示在名牌装饰上
            float nameX = decoX + headerStyle.NameTextOffsetFromDecorationX;
            float nameY = decoY + decoHeight / 2f + headerStyle.NameTextOffsetFromDecorationCenterY;
            _npcNameText.Left.Set(nameX, 0);
            _npcNameText.Top.Set(nameY, 0);
        }
        else
        {
            // 回退逻辑
            if (_nameplateDecoration != null)
                _nameplateDecoration.Visible = false;

            float nameX = avatarX + AvatarSize + HeaderSpacing;
            float nameplateGroupShiftY = AvatarSize * headerStyle.NameplateGroupOffsetYPercentOfAvatar + headerStyle.NameplateGroupOffsetYPixels;
            float nameY = avatarY + AvatarSize * 0.5f - 10f + nameplateGroupShiftY;
            _npcNameText.Left.Set(nameX, 0);
            _npcNameText.Top.Set(nameY, 0);
        }

        if (layoutStyle.UseDetachedOptionPanels)
        {
            float optionX = Math.Clamp(panelX, 10f, screenWidth - detachedOptionWidth - 10f);
            float optionY = panelY + _panel.ResolvedOuterHeight + layoutStyle.OptionsOffsetFromPanelBottom;
            _optionsSizer.Left.Set(MathF.Round(optionX), 0f);
            _optionsSizer.Top.Set(MathF.Round(optionY), 0f);
        }

        // 下一步按钮：顶层绘制 + 不裁剪。把它略微“外扩”到边框外，观感更舒服。
        if (_nextStepButton != null && layoutStyle.ShowNextStepPrompt)
        {
            const float nextStepOutside = 10f;
            float frameW = _textureNextStepHover.Value.Width;
            float frameH = _textureNextStepHover.Value.Height / (float)NextStepHoverFrames;
            float screenHeight = Main.screenHeight / Main.UIScale;

            float panelHeight = _panel.ResolvedOuterHeight;

            // anchor = 箭头的右下角（因为 origin=BottomRight）
            float anchorX = panelX + panelWidth + nextStepOutside;
            float anchorY = panelY + panelHeight + nextStepOutside;

            // 避免跑出屏幕
            anchorX = Math.Clamp(anchorX, frameW + 2f, screenWidth - 2f);
            anchorY = Math.Clamp(anchorY, frameH + 2f, screenHeight - 2f);

            const float nextStepExtraOffsetY = -25f; // 图标（含命中区域）整体上移
            _nextStepButton.Left.Set(MathF.Round(anchorX - frameW), 0f);
            _nextStepButton.Top.Set(MathF.Round(anchorY - frameH + nextStepExtraOffsetY), 0f);
        }
    }

    private float CalculateFixedPanelWidth(float screenWidth, DialogueLayoutStyle style, float contentInsetX)
    {
        (float minWidth, float maxWidth) = GetFixedPanelWidthBounds(screenWidth, style);
        if (!style.AnimatePanelToTypewriterText)
            return MathF.Round(Math.Clamp(screenWidth * style.PanelWidthScreenPercent, minWidth, maxWidth));

        string visibleText = _typewriter.GetVisibleTextWithLookahead(style.PanelTypewriterLookaheadTextElements);
        return CalculateFixedPanelWidthForText(screenWidth, style, contentInsetX, visibleText);
    }

    private static float CalculateFixedPanelWidthForText(
        float screenWidth,
        DialogueLayoutStyle style,
        float contentInsetX,
        string visibleText)
    {
        float contentWidth = MeasureLineWidth(visibleText);
        (float minWidth, float maxWidth) = GetFixedPanelWidthBounds(screenWidth, style);
        return DialogueLayoutMath.CalculateContentWidth(
            contentWidth,
            style.PanelPadding + contentInsetX,
            minWidth,
            maxWidth);
    }

    private static (float Min, float Max) GetFixedPanelWidthBounds(float screenWidth, DialogueLayoutStyle style) =>
        DialogueLayoutMath.GetFixedPanelWidthBounds(
            screenWidth,
            style.PanelLeftScreenPercent,
            style.PanelMinWidth,
            style.PanelMaxWidth);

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
        float iconWidth = _textureTopicNotSelected?.Value?.Width ?? 0f;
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

    private static float MeasureLineWidth(string text)
    {
        if (string.IsNullOrEmpty(text))
            return 0f;

        return ChatManager.GetStringSize(FontAssets.MouseText.Value, text, Vector2.One).X;
    }

    public override void Draw(SpriteBatchX spriteBatch)
    {
        if (_alpha <= 0.01f)
            return;

        base.Draw(spriteBatch);
    }

    /// <summary>
    /// 重置状态
    /// </summary>
    public void Reset()
    {
        _typewriter.Clear();
        _typewriterSoundCooldown = 0f;
        _dialogueText.SetText("");
        _dialogueText.DisableTypewriter();
        _selectedOption = -1;
        _hoveredOptionIndex = -1;
        _lastPromptSoundOptionIndex = -1;
        _currentOptions.Clear();
        _optionsContainer.ClearChildren();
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

        // 对话文本：整体下移一点，并左右多留白（尤其右侧）
        if (_dialogueTextSizer != null)
        {
            _dialogueTextSizer.Left.Set(insetX, 0f);
            _dialogueTextSizer.Width.Set(-insetX * 2f, 1f);
            _dialogueTextSizer.MarginTop = DialogueTextOffsetY + extraTop;
        }

        // 选项区：与文本保持一致的左右留白，且顶部稍加间距
        if (_optionsSizer != null && !_optionsDetached)
        {
            _optionsSizer.Left.Set(insetX, 0f);
            _optionsSizer.Width.Set(-insetX * 2f, 1f);
            _optionsSizer.MarginTop = 16f + extraOptionsTop;
        }
    }
}
