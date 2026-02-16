using System;
using System.Collections.Generic;
using Luxcinder.Content.NPCs.Siay;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.MissionSystem.UI;
using Luxcinder.Functions.NPCChat2.UI.Portraits;
using Luxcinder.Functions.UISystem.UICore;
using Luxcinder.Functions.UISystem.UINodes;
using Luxcinder.Functions.UISystem.UINodes.Layout;
using Luxcinder.Functions.UISystem.Utils;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.GameInput;
using Terraria.UI.Chat;

namespace Luxcinder.Functions.NPCChat2.UI;

/// <summary>
/// 对话 UI 状态（NPCChat2 弹性布局版本）
/// </summary>
public class DialogueUIState : LuxUIState
{
    // =============== 布局参数（百分比为主） ===============
    private const float PanelWidthPercent = 0.5f;      // 面板宽度：屏幕 50%
    private const float PanelMaxWidth = 600f;          // 最大宽度
    private const float PanelMinWidth = 300f;          // 最小宽度
    private const float PanelPadding = 24f;            // 内边距
    private const float OptionHeight = 36f;            // 选项高度
    private const float OptionSpacing = 8f;            // 选项间距
    private const float AvatarSize = 96f;              // 头像大小
    private const float HeaderSpacing = 12f;           // 头像与面板间距

    // =============== 动画参数 ===============
    private const float FadeInDuration = 0.4f;
    private const float FadeOutDuration = 0.3f;
    private const float DialogueTextOffsetY = 5f;
    private const float SlideDistance = 20f;
    private const float TypewriterCharsPerSecond = 25f;

    // 希娅（女主）发言：文字播放速度降低 30%（= 0.7 倍速度）。
    private const float SiayTypewriterSpeedMultiplier = 0.6f;

    // 标点停顿：只在“与希娅对话”时启用（避免影响其他 NPC 的节奏）。
    private const float TypewriterCommaPauseSeconds = 0.14f;     // 逗号停顿（更明显）
    private const float TypewriterEllipsisPauseSeconds = 0.26f;  // 省略号停顿（更明显）

    // 希娅对话：布局留白（避免文字贴边，尤其右侧看起来“快出 UI”）
    private const float SiayContentInsetX = 18f;
    private const float SiayDialogueExtraTop = 8f;
    private const float SiayOptionsExtraTop = 4f;

    private const float TypewriterSoundInterval = 0.04f;
    private const int TypewriterSoundMaxInstances = 32;
    private const int NextStepHoverFrames = 5;          // 下一步按钮动画帧数
    private const int NextStepFrameTime = 6;            // 下一步按钮每帧时间
    private const float NextStepFadeInDuration = 0.5f;
    private const float NextStepFadeOutDuration = 0.12f;
    private const float NextStepPulseScale = 0.03f;
    private const float NextStepPulseSpeed = 10f;
    private const float ParagraphFadeOutDuration = 0.06f;
    private const float ParagraphFadeInDuration = 0.10f;
    private const float ParagraphFloatInPixels = 4f;
    private const float ParagraphFloatInDuration = 0.12f;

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
    private LuxUIVertialAlign _contentContainer;
    private LuxUISmoothHeight _dialogueTextSizer;
    private LuxUIText _dialogueText;
    private LuxUISmoothHeight _optionsSizer;
    private LuxUIVertialAlign _optionsContainer;
    private BlinkingAvatar _avatar;
    private LuxUIText _npcNameText;
    private LuxUIFramedImage _nextStepButton;
    private Asset<Texture2D> _textureNextStepHover;
    private AvatarPopupText _avatarPopupText;

    // 对话选项左侧指示图标
    private Asset<Texture2D> _textureTopicNotSelected;
    private Asset<Texture2D> _textureTopicSelected;

    private LuxUIImage _dhkDecoration;

    private sealed class OptionUIRefs
    {
        public int Index;
        public LuxUIContainer Container;
        public LuxUIText Text;
        public DialogueTopicIcon Icon;
        public float HoverT;
    }

    private readonly List<OptionUIRefs> _optionUIRefs = new();

    // =============== 状态变量 ===============
    private string _fullText = "";
    private int _displayedChars = 0;
    private bool _isTyping = false;
    private float _typewriterRemainder = 0f;
    private float _typewriterSoundCooldown = 0f;
    private float _typewriterPauseRemaining = 0f;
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
    private bool _layoutIsSiay = false;

    private static readonly SoundStyle[] TypewriterSoundPool =
    [
        new SoundStyle("Luxcinder/Assets/Sounds/AboutNPC/SiayTalk")
        {
            MaxInstances = TypewriterSoundMaxInstances,
            SoundLimitBehavior = SoundLimitBehavior.IgnoreNew,
        },
        new SoundStyle("Luxcinder/Assets/Sounds/AboutNPC/SiayTalk2")
        {
            MaxInstances = TypewriterSoundMaxInstances,
            SoundLimitBehavior = SoundLimitBehavior.IgnoreNew,
        },

    ];

    private static readonly SoundStyle OptionPromptSound = new("Luxcinder/Assets/Sounds/AboutNPC/OptionPromptSound")
    {
        MaxInstances = 6,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest,
    };

    /// <summary>
    /// 是否已完成打字
    /// </summary>
    public bool IsTypingComplete => _displayedChars >= _fullText.Length;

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
            this.RequestModRelativeTexture("Assets/DialoguePanel"),
            (int)PanelPadding, (int)PanelPadding, (int)PanelPadding, (int)PanelPadding
        );
        _panel.Width.Set(0, PanelWidthPercent);
        _panel.Height.SetAuto(true);
        _panel.SetPadding(PanelPadding);
        _panel.OverflowHidden = true;
        _panel.OnLeftClick += OnPanelClick;

        // 内容垂直布局
        _contentContainer = new LuxUIVertialAlign();
        _contentContainer.Width.Set(0, 1f);
        _contentContainer.Height.SetAuto(true);
        _panel.AddChild(_contentContainer);

        // 对话文本
        _dialogueTextSizer = new LuxUISmoothHeight
        {
            SmoothDurationSeconds = 0.10f,
            SnapPixels = 0.5f,
            IncludeInvisibleChildren = true,
            OverflowHidden = true,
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
            SmoothDurationSeconds = 0.10f,
            SnapPixels = 0.5f,
            // 选项淡出/隐藏时仍占位，避免面板高度在打字阶段上下抽动
            IncludeInvisibleChildren = true,
        };
        _optionsSizer.Width.Set(0, 1f);
        _optionsSizer.Height.SetAuto(true);
        _optionsSizer.MarginTop = 16f;
        _contentContainer.AddChild(_optionsSizer);

        _optionsContainer = new LuxUIVertialAlign();
        _optionsContainer.Width.Set(0, 1f);
        _optionsContainer.Height.SetAuto(true);
        _optionsSizer.AddChild(_optionsContainer);

        // 头像
        _avatar = new BlinkingAvatar();
        _avatar.BlinkFrameIndex = -1;
        _avatar.Width.Set(AvatarSize, 0);
        _avatar.Height.Set(AvatarSize, 0);

        // DHK 装饰
        _dhkDecoration = new LuxUIImage(ModContent.Request<Texture2D>(PortraitResolver.SiayDhkTexturePath));

        // NPC 名字
        _npcNameText = new LuxUIText("");
        _npcNameText.TextColor = Color.Gold;

        // 头像旁的弹字（自言自语）
        _avatarPopupText = new AvatarPopupText();

        // 下一步提示：只使用 NextStep_Hover 动画（NextStep.png 已弃用）
        _textureNextStepHover = this.RequestModRelativeTexture("Assets/NextStep_Hover");

        _nextStepButton = new LuxUIFramedImage(_textureNextStepHover, NextStepHoverFrames, NextStepFrameTime);

        // 对话选项指示图标（左侧）
        _textureTopicNotSelected = this.RequestModRelativeTexture("Assets/TopicNotSelected");
        _textureTopicSelected = this.RequestModRelativeTexture("Assets/TopicSelected");
        _nextStepButton.NormalizedOrigin = Vector2.One;
        _nextStepButton.Visible = false;
        _nextStepButton.OnLeftClick += OnNextStepClick;

        // 位置信息会在 UpdateLayout 里根据面板实时计算：
        // - 放到 UIState 顶层绘制，避免被 Panel 的 scissor 裁剪
        // - 轻微“外扩”到边框外，让提示更自然

        base.AddChild(_panel);
        base.AddChild(_avatar);
        base.AddChild(_dhkDecoration); // DHK 在头像旁边
        base.AddChild(_npcNameText);
        base.AddChild(_avatarPopupText);
        base.AddChild(_nextStepButton);
    }

    private void OnPanelClick(LuxUIMouseEvent evt, LuxUIContainer element)
    {
        if (!IsTypingComplete)
        {
            // 点击面板只能跳过打字机效果
            _displayedChars = _fullText.Length;
            _isTyping = false;
            _typewriterRemainder = 0f;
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
        MissionAcceptanceEvents.OnConfirmed -= OnMissionAcceptanceConfirmed;
        MissionAcceptanceEvents.OnConfirmed += OnMissionAcceptanceConfirmed;

        _isFadingIn = true;
        _isAnimating = true;
        _animTimer = 0f;
        _alpha = 0f;
        _slideOffset = -SlideDistance;
    }

    public override void OnDeactivate()
    {
        MissionAcceptanceEvents.OnConfirmed -= OnMissionAcceptanceConfirmed;

        _isFadingIn = false;
        _isAnimating = true;
        _animTimer = 0f;
    }

    private void OnMissionAcceptanceConfirmed(Mission mission)
    {
        if (mission == null || mission.Id != SiayMissions.Help)
            return;

        NPC npc = GetCurrentDialogueNpc();
        string scriptSourcePath = GetCurrentScriptSourcePath();
        if (!PortraitResolver.IsSiayDialogue(npc, scriptSourcePath))
            return;

        _avatarPopupText?.Trigger("那我该做些什么呢（自言自语）", new Color(201, 184, 232));
    }

    /// <summary>
    /// 设置对话内容
    /// </summary>
    public void SetDialogue(Core.DialogueParagraph paragraph, string language)
    {
        if (paragraph == null)
            return;

        if (!ReferenceEquals(_currentParagraphRef, paragraph))
        {
            _currentParagraphRef = paragraph;
            _customActionsFiredForCurrentParagraph = false;
        }

        string newText = paragraph.SayText?.Get(language) ?? "";

        if (newText != _fullText)
        {
            _dialogueText.BeginQuickFadeFromCurrent(ParagraphFadeOutDuration, ParagraphFadeInDuration);
            _fullText = newText;
            _displayedChars = 0;
            _isTyping = true;
            _typewriterRemainder = 0f;
            _typewriterSoundCooldown = 0f;
            _typewriterPauseRemaining = 0f;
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

            // 布局始终按“完整文本”计算，避免打字/换行导致面板高度抖动。
            _dialogueText.SetText(_fullText);
            _customActionsFiredForCurrentParagraph = false;
        }

        // 更新头像
        string defaultAvatarId = Runtime.DialogueAPI.State?.Script?.DefaultAvatarId;
        string avatarId = paragraph.AvatarId ?? defaultAvatarId;
        string scriptSourcePath = GetCurrentScriptSourcePath();
        _avatar.SetAvatar(PortraitResolver.ResolveAvatarId(GetCurrentDialogueNpc(), scriptSourcePath, avatarId, defaultAvatarId));

        // 更新选项
        UpdateOptions(paragraph, language);
    }

    private void UpdateOptions(Core.DialogueParagraph paragraph, string language)
    {
        var availableOptions = Runtime.DialogueAPI.GetAvailableOptions();

        // 检查是否需要更新
        bool needsUpdate = availableOptions.Count != _currentOptions.Count;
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
            int capturedIndex = i;

            var optionUI = CreateOptionUI(optionText, capturedIndex);
            _optionsContainer.AddChild(optionUI);
        }

        // UpdateOptions 可能在“选项隐藏中”重建子节点，需同步 Visible，避免子节点漏显示
        _optionsContainer.SetVisibleRecursive(_optionsVisible);
    }

    private LuxUIContainer CreateOptionUI(string text, int index)
    {
        var container = new LuxUIHorizontalAlign();
        container.Width.Set(0, 1f);
        container.Height.Set(OptionHeight, 0);
        container.MarginTop = index > 0 ? OptionSpacing : 0;

        // 左侧图标：默认未选中，悬停时切换为选中图标
        var topicIcon = new DialogueTopicIcon(_textureTopicNotSelected, _textureTopicSelected);
        topicIcon.IgnoresMouseInteraction = true;
        // 与文本顶边对齐（文本从 Top=0 开始绘制）
        // 图标向上移动 1 个贴图高度（按你的需求：和文字对齐）
        if (_textureTopicNotSelected?.Value != null)
            topicIcon.Top.Set(-_textureTopicNotSelected.Value.Height + TopicIconNudgeDownPixels, 0f);
        else
            topicIcon.Top.Set(0f, 0f);
        topicIcon.MarginRight = 8f;
        container.AddChild(topicIcon);

        var textUI = new LuxUIText(text);
        textUI.IgnoresMouseInteraction = true;
        textUI.TextLayout = TextLayout.Inline;
        textUI.TextColor = Color.White;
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

    private NPC GetCurrentDialogueNpc()
    {
        var npc = Runtime.DialogueAPI.TargetNPC;
        if (npc != null)
            return npc;

        if (Main.LocalPlayer == null || Main.LocalPlayer.talkNPC < 0)
            return null;

        npc = Main.npc[Main.LocalPlayer.talkNPC];
        return npc;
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
        return PortraitResolver.IsSiayDialogue(npc, scriptSourcePath);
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
        int previousDisplayedChars = _displayedChars;
        if (_isTyping && _displayedChars < _fullText.Length)
        {
            // 标点停顿：逗号/省略号触发的短暂停顿（只对希娅对话启用）
            if (_typewriterPauseRemaining > 0f)
            {
                _typewriterPauseRemaining = Math.Max(0f, _typewriterPauseRemaining - dt);
            }
            else
            {
                _typewriterRemainder += dt * GetEffectiveTypewriterCharsPerSecond();

                int startIndex = _displayedChars;
                while (_typewriterRemainder >= 1f && _displayedChars < _fullText.Length)
                {
                    _typewriterRemainder -= 1f;
                    _displayedChars++;

                    if (IsSiayDialogue() && TryGetPunctuationPauseSeconds(_fullText, _displayedChars - 1, out float pauseSeconds))
                    {
                        _typewriterPauseRemaining = pauseSeconds;
                        _typewriterRemainder = 0f; // 不“追帧”，停顿期间的时间不积累为字符数
                        break;
                    }
                }

                int added = _displayedChars - startIndex;
                if (added > 0)
                    PlayTypewriterSound(startIndex, added);
            }

            if (_displayedChars >= _fullText.Length)
            {
                _displayedChars = _fullText.Length;
                _isTyping = false;
                _typewriterRemainder = 0f;
                _typewriterPauseRemaining = 0f;
            }
        }

        // 更新显示文本
        _dialogueText.SetTypewriterVisibleCharacters(_displayedChars);
        TryRunCustomActionsAfterTypewriterComplete();

        // 段落切换的“轻微上浮”过渡（只影响绘制，不影响布局）
        UpdateParagraphFloat(dt);

        // 选项：打字完成后渐显，并在切换段落时隐藏
        UpdateOptionsReveal(dt);
        UpdateHoveredOption();
        UpdateOptionHoverAnimation(dt);

        // 下一步按钮显示/渐显
        UpdateNextStepPrompt(dt);

        // 更新布局位置
        UpdateLayout();

        // 更新 NPC 名字
        if (_targetNPC != null)
        {
            _npcNameText.SetText(_targetNPC.GivenOrTypeName);
        }

        // 鼠标交互
        if (_panel.IsMouseHovering)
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
        float eased = SmootherStep01(progress);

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
        float eased = SmootherStep01(t);
        float offsetY = MathF.Round(MathHelper.Lerp(ParagraphFloatInPixels, 0f, eased));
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

            float eased = SmootherStep01(option.HoverT);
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
        if (_avatar != null)
            _avatar.Color = Color.White * a;
        if (_dhkDecoration != null)
            _dhkDecoration.Color = Color.White * a;
        if (_avatarPopupText != null)
            _avatarPopupText.MasterAlpha = a;
        if (_nextStepButton != null)
        {
            float nextAlpha = SmootherStep01(_nextStepPromptProgress);
            _nextStepButton.Color = Color.White * (a * nextAlpha);
        }

        float optionsAlpha = _optionsVisible ? SmootherStep01(_optionsFadeProgress) : 0f;
        float optionA = a * optionsAlpha;
        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            var option = _optionUIRefs[i];
            float hover = SmootherStep01(option.HoverT);
            var optionColor = Color.Lerp(Color.White, OptionHoverColor, hover) * optionA;
            option.Icon.Color = Color.White * optionA;
            option.Text.TextColor = optionColor;
        }
    }

    private void UpdateNextStepPrompt(float dt)
    {
        if (_nextStepButton == null)
            return;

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
            float a = SmootherStep01(_nextStepPromptProgress);
            float pulse = 1f + NextStepPulseScale * MathF.Sin(Main.GameUpdateCount / NextStepPulseSpeed);
            _nextStepButton.ImageScale = 1f + (pulse - 1f) * a;
        }
        else
        {
            _nextStepButton.ImageScale = 1f;
        }
    }

    private static float SmootherStep01(float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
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
        if (_typewriterSoundCooldown > 0f)
            return;

        if (addedCount <= 0 || string.IsNullOrEmpty(_fullText))
            return;

        int end = Math.Min(_fullText.Length, startIndex + addedCount);
        for (int i = Math.Max(0, startIndex); i < end; i++)
        {
            if (!char.IsWhiteSpace(_fullText[i]))
            {
                var baseSound = TypewriterSoundPool[Main.rand.Next(TypewriterSoundPool.Length)];
                SoundEngine.PlaySound(baseSound with
                {
                    Volume = 0.45f,
                    Pitch = Main.rand.NextFloat(-0.05f, 0.05f),
                });
                _typewriterSoundCooldown = TypewriterSoundInterval;
                break;
            }
        }
    }

    private void UpdateLayout()
    {
        _targetNPC = GetCurrentDialogueNpc();
        if (_targetNPC == null)
            return;

        // NPC 屏幕位置
        Vector2 npcScreenPos = _targetNPC.Center - Main.screenPosition;
        Vector2 npcUIPos = Vector2.Transform(npcScreenPos, Main.GameViewMatrix.ZoomMatrix);
        npcUIPos = Vector2.Transform(npcUIPos, Matrix.Invert(Main.UIScaleMatrix));

        // 计算面板实际宽度
        float screenWidth = Main.screenWidth / Main.UIScale;
        float panelWidth = Math.Clamp(screenWidth * PanelWidthPercent, PanelMinWidth, PanelMaxWidth);
        _panel.Width.Set(panelWidth, 0);

        // 面板位置：NPC 下方居中
        var panelDims = _panel.GetDimensions();
        float panelX = npcUIPos.X - panelWidth / 2f;
        float panelY = npcUIPos.Y + 50f + _slideOffset;

        // 确保不超出屏幕
        panelX = Math.Clamp(panelX, 10f, screenWidth - panelWidth - 10f);
        panelX = MathF.Round(panelX);
        panelY = MathF.Round(panelY);

        _panel.Left.Set(panelX, 0);
        _panel.Top.Set(panelY, 0);

        string scriptSourcePath = GetCurrentScriptSourcePath();
        bool isSiayDialogue = PortraitResolver.IsSiayDialogue(_targetNPC, scriptSourcePath);
        float headerOffsetY = PortraitResolver.GetHeaderOffsetY(_targetNPC, scriptSourcePath);
        float nameplateOffsetX = PortraitResolver.GetNameplateOffsetX(_targetNPC, scriptSourcePath);

        ApplyDialogueInsets(isSiayDialogue);

        // 头像与装饰的底部基准线：面板顶部上方 32px
        float bottomLineY = panelY - 32f + headerOffsetY;

        // 头像位置：左对齐面板
        float avatarX = MathF.Round(panelX);
        float avatarY = MathF.Round(bottomLineY - AvatarSize);
        _avatar.Left.Set(avatarX, 0);
        _avatar.Top.Set(avatarY, 0);

        // 头像旁弹字锚点：用于“确认接取任务”后的小吐槽
        if (_avatarPopupText != null)
        {
            float popupX = avatarX + AvatarSize * 0.78f;
            float popupY = avatarY + 10f;
            _avatarPopupText.Left.Set(MathF.Round(popupX), 0f);
            _avatarPopupText.Top.Set(MathF.Round(popupY), 0f);
        }

        // DHK 装饰位置：底部对齐基准线，位于头像右侧
        if (_dhkDecoration != null && isSiayDialogue)
        {
            _dhkDecoration.NormalizedOrigin = new Vector2(0f, 1f); // 底部锚点

            _dhkDecoration.Visible = true;
            var dhkHeight = _dhkDecoration.GetDimensions().Height;
            float dhkX = avatarX + AvatarSize - 20f + nameplateOffsetX;
            float dhkY = bottomLineY - dhkHeight; // 布局位置仍需设置 Top

            _dhkDecoration.Left.Set(dhkX, 0);
            _dhkDecoration.Top.Set(dhkY, 0);

            // 名字位置：显示在 DHK 装饰上
            float nameX = dhkX + 40f;
            // 名字垂直位置：基于装饰的高度的一半，略微上移
            float nameY = dhkY + dhkHeight / 2f - 10f;
            _npcNameText.Left.Set(nameX, 0);
            _npcNameText.Top.Set(nameY, 0);
        }
        else
        {
            // 回退逻辑
            if (_dhkDecoration != null)
                _dhkDecoration.Visible = false;

            float nameX = avatarX + AvatarSize + HeaderSpacing;
            float nameY = avatarY + AvatarSize * 0.5f - 10f;
            _npcNameText.Left.Set(nameX, 0);
            _npcNameText.Top.Set(nameY, 0);
        }

        // 下一步按钮：顶层绘制 + 不裁剪。把它略微“外扩”到边框外，观感更舒服。
        if (_nextStepButton != null)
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
        _fullText = "";
        _displayedChars = 0;
        _isTyping = false;
        _typewriterRemainder = 0f;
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
        _dialogueText.GfxOffset = Vector2.Zero;
        _avatarPopupText?.Clear();
        if (_nextStepButton != null)
        {
            _nextStepButton.Visible = false;
            _nextStepButton.ImageScale = 1f;
        }
    }

    private float GetEffectiveTypewriterCharsPerSecond()
    {
        float cps = TypewriterCharsPerSecond;
        return IsSiayDialogue() ? cps * SiayTypewriterSpeedMultiplier : cps;
    }

    private bool IsSiayDialogue()
    {
        var npc = GetCurrentDialogueNpc();
        if (npc == null)
            return false;

        string scriptSourcePath = GetCurrentScriptSourcePath();
        return PortraitResolver.IsSiayDialogue(npc, scriptSourcePath);
    }

    private static bool TryGetPunctuationPauseSeconds(string text, int indexJustRevealed, out float pauseSeconds)
    {
        pauseSeconds = 0f;

        if (string.IsNullOrEmpty(text))
            return false;

        if ((uint)indexJustRevealed >= (uint)text.Length)
            return false;

        char c = text[indexJustRevealed];

        // 逗号：中文/英文
        if (c == '，' || c == ',')
        {
            pauseSeconds = TypewriterCommaPauseSeconds;
            return pauseSeconds > 0f;
        }

        // 省略号：支持 “…” / “……” / “...”
        if (c == '…')
        {
            bool isEnd = indexJustRevealed == text.Length - 1 || text[indexJustRevealed + 1] != '…';
            if (isEnd)
            {
                pauseSeconds = TypewriterEllipsisPauseSeconds;
                return pauseSeconds > 0f;
            }
        }

        if (c == '.')
        {
            // 触发点：一段连续 '.' 的“末尾”且长度 >= 3
            int run = 1;
            for (int i = indexJustRevealed - 1; i >= 0 && text[i] == '.'; i--)
                run++;

            bool isEnd = indexJustRevealed == text.Length - 1 || text[indexJustRevealed + 1] != '.';
            if (isEnd && run >= 3)
            {
                pauseSeconds = TypewriterEllipsisPauseSeconds;
                return pauseSeconds > 0f;
            }
        }

        return false;
    }

    private void ApplyDialogueInsets(bool isSiayDialogue)
    {
        if (_layoutIsSiay == isSiayDialogue)
            return;

        _layoutIsSiay = isSiayDialogue;

        float insetX = isSiayDialogue ? SiayContentInsetX : 0f;
        float extraTop = isSiayDialogue ? SiayDialogueExtraTop : 0f;
        float extraOptionsTop = isSiayDialogue ? SiayOptionsExtraTop : 0f;

        // 对话文本：整体下移一点，并左右多留白（尤其右侧）
        if (_dialogueTextSizer != null)
        {
            _dialogueTextSizer.Left.Set(insetX, 0f);
            _dialogueTextSizer.Width.Set(-insetX * 2f, 1f);
            _dialogueTextSizer.MarginTop = DialogueTextOffsetY + extraTop;
        }

        // 选项区：与文本保持一致的左右留白，且顶部稍加间距
        if (_optionsSizer != null)
        {
            _optionsSizer.Left.Set(insetX, 0f);
            _optionsSizer.Width.Set(-insetX * 2f, 1f);
            _optionsSizer.MarginTop = 16f + extraOptionsTop;
        }
    }
}
