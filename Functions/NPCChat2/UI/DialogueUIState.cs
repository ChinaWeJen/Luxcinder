using System;
using System.Collections.Generic;
using Luxcinder.Core.Renderer;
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
    private const float TypewriterSoundInterval = 0.04f;
    private const int TypewriterSoundMaxInstances = 32;
    private const int NextStepHoverFrames = 5;          // 下一步按钮动画帧数
    private const int NextStepFrameTime = 6;            // 下一步按钮每帧时间
    private const float NextStepFadeInDuration = 0.5f;

    // =============== UI 组件 ===============
    private LuxUIPanel _panel;
    private LuxUIVertialAlign _contentContainer;
    private LuxUIText _dialogueText;
    private LuxUIVertialAlign _optionsContainer;
    private AnimatedAvatar _avatar;
    private LuxUIText _npcNameText;
    private LuxUIFramedImage _nextStepButton;
    private Asset<Texture2D> _textureNextStepHover;
    private LuxUIImage _dhkDecoration;

    // =============== 状态变量 ===============
    private string _fullText = "";
    private int _displayedChars = 0;
    private bool _isTyping = false;
    private float _typewriterRemainder = 0f;
    private float _typewriterSoundCooldown = 0f;
    private int _selectedOption = -1;
    private float _alpha = 0f;
    private float _slideOffset = 0f;
    private float _animTimer = 0f;
    private bool _isAnimating = false;
    private bool _isFadingIn = false;
    private NPC _targetNPC;
    private List<Core.DialogueOption> _currentOptions = new();
    private bool _nextStepPromptVisible = false;
    private float _nextStepPromptAlpha = 0f;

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
        _panel.OnLeftClick += OnPanelClick;

        // 内容垂直布局
        _contentContainer = new LuxUIVertialAlign();
        _contentContainer.Width.Set(0, 1f);
        _contentContainer.Height.SetAuto(true);
        _panel.AddChild(_contentContainer);

        // 对话文本
        _dialogueText = new LuxUIText("");
        _dialogueText.TextLayout = TextLayout.AutoWrap;
        _dialogueText.Width.Set(0, 1f);
        _dialogueText.MarginTop = DialogueTextOffsetY;
        _contentContainer.AddChild(_dialogueText);

        // 选项容器
        _optionsContainer = new LuxUIVertialAlign();
        _optionsContainer.Width.Set(0, 1f);
        _optionsContainer.Height.SetAuto(true);
        _optionsContainer.MarginTop = 16f;
        _contentContainer.AddChild(_optionsContainer);

        // 头像
        _avatar = new BlinkingAvatar();
        _avatar.Width.Set(AvatarSize, 0);
        _avatar.Height.Set(AvatarSize, 0);

        // DHK 装饰
        _dhkDecoration = new LuxUIImage(ModContent.Request<Texture2D>("Luxcinder/Content/NPCs/Siay/DHK"));

        // NPC 名字
        _npcNameText = new LuxUIText("");
        _npcNameText.TextColor = Color.Gold;

        // 下一步按钮
        _textureNextStepHover = this.RequestModRelativeTexture("Assets/NextStep_Hover");
        _nextStepButton = new LuxUIFramedImage(_textureNextStepHover, NextStepHoverFrames, NextStepFrameTime);
        _nextStepButton.NormalizedOrigin = Vector2.Zero;
        _nextStepButton.Visible = false;
        _nextStepButton.OnLeftClick += OnNextStepClick;

        base.AddChild(_panel);
        base.AddChild(_dhkDecoration); // DHK 在头像旁边
        base.AddChild(_avatar);
        base.AddChild(_npcNameText);
        _panel.AddChild(_nextStepButton);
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
        _isFadingIn = true;
        _isAnimating = true;
        _animTimer = 0f;
        _alpha = 0f;
        _slideOffset = -SlideDistance;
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

        string newText = paragraph.SayText?.Get(language) ?? "";

        if (newText != _fullText)
        {
            _fullText = newText;
            _displayedChars = 0;
            _isTyping = true;
            _typewriterRemainder = 0f;
            _typewriterSoundCooldown = 0f;
            _nextStepPromptVisible = false;
            _nextStepPromptAlpha = 0f;
            if (_nextStepButton != null)
                _nextStepButton.Visible = false;
        }

        // 更新头像
        string avatarId = paragraph.AvatarId ?? Runtime.DialogueAPI.State?.Script?.DefaultAvatarId;
        _avatar.SetAvatar(avatarId);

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

        for (int i = 0; i < _currentOptions.Count; i++)
        {
            var option = _currentOptions[i];
            string optionText = option.Text?.Get(language) ?? "";
            int capturedIndex = i;

            var optionUI = CreateOptionUI(optionText, capturedIndex);
            _optionsContainer.AddChild(optionUI);
        }
    }

    private LuxUIContainer CreateOptionUI(string text, int index)
    {
        var container = new LuxUIHorizontalAlign();
        container.Width.Set(0, 1f);
        container.Height.Set(OptionHeight, 0);
        container.MarginTop = index > 0 ? OptionSpacing : 0;

        var textUI = new LuxUIText("▸ " + text);
        textUI.TextLayout = TextLayout.Inline;
        textUI.TextColor = Color.White;
        container.AddChild(textUI);

        container.OnLeftClick += (evt, elem) => _selectedOption = index;
        container.OnMouseOver += (evt, elem) => textUI.TextColor = Color.Yellow;
        container.OnMouseOut += (evt, elem) => textUI.TextColor = Color.White;

        return container;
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
            _typewriterRemainder += dt * TypewriterCharsPerSecond;
            int charsToAdd = (int)_typewriterRemainder;
            if (charsToAdd > 0)
            {
                _typewriterRemainder -= charsToAdd;
                _displayedChars = Math.Min(_displayedChars + charsToAdd, _fullText.Length);
            }

            int added = _displayedChars - previousDisplayedChars;
            if (added > 0)
                PlayTypewriterSound(previousDisplayedChars, added);

            if (_displayedChars >= _fullText.Length)
            {
                _displayedChars = _fullText.Length;
                _isTyping = false;
                _typewriterRemainder = 0f;
            }
        }

        // 更新显示文本
        string displayText = _fullText.Substring(0, Math.Min(_displayedChars, _fullText.Length));
        _dialogueText.SetText(displayText);

        // 只有打字完成后才显示选项
        _optionsContainer.SetVisibleRecursive(IsTypingComplete);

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
        float progress = Math.Min(_animTimer / duration, 1f);
        float eased = 1f - MathF.Pow(1f - progress, 3f); // EaseOutCubic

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

    private void ApplyAlpha()
    {
        _panel.Alpha = _alpha;
        _dialogueText.TextColor = Color.White * _alpha;
        _npcNameText.TextColor = Color.Gold * _alpha;
        if (_dhkDecoration != null)
        {
            _dhkDecoration.Color = Color.White * _alpha;
        }
        if (_nextStepButton != null)
        {
            _nextStepButton.Color = Color.White * (_alpha * _nextStepPromptAlpha);
        }
    }

    private void UpdateNextStepPrompt(float dt)
    {
        if (_nextStepButton == null)
            return;

        bool shouldShow = IsTypingComplete && _currentOptions.Count == 0;
        if (shouldShow != _nextStepPromptVisible)
        {
            _nextStepPromptVisible = shouldShow;
            _nextStepButton.Visible = shouldShow;
            _nextStepPromptAlpha = 0f;
            if (shouldShow)
                _nextStepButton.ResetAnimation();
        }

        if (shouldShow)
        {
            _nextStepPromptAlpha = NextStepFadeInDuration <= 0f
                ? 1f
                : Math.Min(1f, _nextStepPromptAlpha + dt / NextStepFadeInDuration);
        }
        else
        {
            _nextStepPromptAlpha = 0f;
        }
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
        if (Main.LocalPlayer.talkNPC == -1)
            return;

        _targetNPC = Main.npc[Main.LocalPlayer.talkNPC];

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

        _panel.Left.Set(panelX, 0);
        _panel.Top.Set(panelY, 0);

        // 头像与装饰的底部基准线：面板顶部上方 32px
        float bottomLineY = panelY - 32f + _slideOffset;

        // 头像位置：左对齐面板
        float avatarX = panelX;
        float avatarY = bottomLineY - AvatarSize;
        _avatar.Left.Set(avatarX, 0);
        _avatar.Top.Set(avatarY, 0);

        // DHK 装饰位置：底部对齐基准线，位于头像右侧
        if (_dhkDecoration != null)
        {
            _dhkDecoration.NormalizedOrigin = new Vector2(0f, 1f); // 底部锚点

            var dhkHeight = _dhkDecoration.GetDimensions().Height;
            float dhkX = avatarX + AvatarSize - 20f;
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
            float nameX = avatarX + AvatarSize + HeaderSpacing;
            float nameY = avatarY + AvatarSize * 0.5f - 10f;
            _npcNameText.Left.Set(nameX, 0);
            _npcNameText.Top.Set(nameY, 0);
        }

        // 下一步按钮位置：面板右下角（留出边距）
        if (_nextStepButton != null)
        {
            var buttonDims = _nextStepButton.GetDimensions();
            float buttonMargin = 8f; // 按钮与面板边缘的边距
            _nextStepButton.Left.Set(panelWidth - PanelPadding - buttonDims.Width - buttonMargin, 0);
            _nextStepButton.Top.Set(panelDims.Height - PanelPadding - buttonDims.Height - buttonMargin, 0);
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
        _selectedOption = -1;
        _currentOptions.Clear();
        _optionsContainer.ClearChildren();
        _nextStepPromptVisible = false;
        _nextStepPromptAlpha = 0f;
        if (_nextStepButton != null)
            _nextStepButton.Visible = false;
    }
}
