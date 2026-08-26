using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Configs;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.Features.Dialogue.UI;
using Luxcinder.Functions.Features.Guidance.UI;
using Luxcinder.Functions.Features.Guidance.Story;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Runtime;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Guidance;

internal sealed class GuideSystem : ModSystem
{
    private enum RecordPanelMode
    {
        None,
        Memories,
        FatePerception,
        Construction,
    }

    private sealed class DialogueFrameStyle
    {
        public DialogueFrameStyle(Asset<Texture2D> texture, float assetScale,
            float contentLeft, float contentRight, float contentTop, float contentBottom)
        {
            Texture = texture;
            AssetScale = assetScale;
            ContentLeft = contentLeft;
            ContentRight = contentRight;
            ContentTop = contentTop;
            ContentBottom = contentBottom;
        }

        public Asset<Texture2D> Texture { get; }
        public float AssetScale { get; }
        public float ContentLeft { get; }
        public float ContentRight { get; }
        public float ContentTop { get; }
        public float ContentBottom { get; }
    }

    private const string AssetRoot = "Luxcinder/Assets/Textures/UI/LuxGuide";
    private const string IconPath = AssetRoot + "/FruitlessFlower";
    private const string HoverIconPath = AssetRoot + "/FruitlessFlower2";
    private const string ActivationIconPath = AssetRoot + "/FruitlessFlower3";
    private const string DialogueFrame1Path = AssetRoot + "/GuideDialogue";
    private const string DialogueFrame2Path = AssetRoot + "/GuideDialogue2";
    private const string FunctionFramePath = AssetRoot + "/GuideDialogue3";
    private const int ActivationFrameWidth = 86;
    private const int ActivationFrameHeight = 88;
    private const int ActivationFrameCount = 26;
    private const float ActivationTicksPerFrame = 4.8f;
    private const int DialogueStretchPixels = 2;
    private const float IconScale = 1.2f;
    private const float StoryReplyHoldSeconds = 2f;
    private const float StoryOptionTop = 88f;
    private const float StoryOptionHeight = 28f;
    private const float StoryOptionSpacing = 6f;
    private const float RecordPanelHeight = 340f;
    private const float RecordHeaderHeight = 58f;
    private const float ChatLineHeight = 19f;
    private const float ChatEntrySpacing = 8f;
    private const float TaskRowHeight = 72f;
    private const float RecordScrollStep = 48f;
    private const float FatePerceptionHoldSeconds = 0.4f;
    private const float ConstructionHoldSeconds = 0.8f;
    private const float PanelSlidePixels = 18f;
    private const float PanelOpenResponse = 12f;
    private const float PanelCloseResponse = 20f;
    private const float RecordSpringStrength = 170f;
    private const float RecordSpringDamping = 20f;
    private const float HighlightDuration = 0.8f;
    private const float HoldSeconds = 9f;
    private const float MessageGapSeconds = 0.3f;
    private const float TypeCharactersPerSecond = 34f;

    private static readonly Queue<GuideMessage> Pending = new();
    private static readonly HashSet<string> PendingIds = new(StringComparer.Ordinal);
    private static readonly SoundStyle FatePerceptionThresholdSound = new(
        "Luxcinder/Assets/Sounds/UISound/GuideUI/QuestActivationSFX");
    private static readonly SoundStyle ConstructionThresholdSound = new(
        "Luxcinder/Assets/Sounds/UISound/GuideUI/BlueprintActivationSFX");
    private static readonly SoundStyle GuideRevivalSound = new(
        "Luxcinder/Assets/Sounds/UISound/GuideUI/FruitlessFlowerRevival");
    private static readonly UIHoverPressAnimation IconInteraction = new()
    {
        HoverScale = 1.015f,
        PressScale = 0.97f,
        HoverResponse = 12f,
        PressResponse = 24f,
        HoverLiftPixels = 1f
    };
    private static readonly UIHighlightSweepSettings HighlightSettings = new()
    {
        WidthFraction = 0.14f,
        Opacity = 0.12f,
        GradientSteps = 7
    };
    private static Asset<Texture2D> _icon;
    private static Asset<Texture2D> _hoverIcon;
    private static Asset<Texture2D> _activationIcon;
    private static DialogueFrameStyle _dialogueFrame1;
    private static DialogueFrameStyle _dialogueFrame2;
    private static DialogueFrameStyle _functionFrame;
    private static DialogueFrameStyle _activeDialogueFrame;
    private static GuideMessage _active;
    private static GuideMessage _lastMessage;
    private static float _holdTime;
    private static float _revealCharacters;
    private static float _openProgress;
    private static float _recordPanelProgress;
    private static float _recordPanelHeight;
    private static float _recordPanelHeightVelocity;
    private static float _nextMessageDelay;
    private static bool _expanded;
    private static RecordPanelMode _recordPanelMode;
    private static RecordPanelMode _recordPanelVisualMode;
    private static float _recordScroll;
    private static bool _iconHovered;
    private static bool _wasMouseLeft;
    private static bool _recordHeightInitialized;
    private static bool _iconPressActive;
    private static bool _constructionTriggered;
    private static bool _fateThresholdReached;
    private static float _iconPressDuration;
    private static bool _scrollToRecordEnd;
    private static readonly List<IReadOnlyList<string>> ChatLayoutLines = new();
    private static int _chatLayoutSignature;
    private static int _chatLayoutWidth;
    private static string _chatLayoutCulture = string.Empty;
    private static float _chatLayoutContentHeight;
    private static bool _activationPlaying;
    private static int _activationFrame;
    private static float _activationFrameTick;
    private static GuideStoryDialogueSession _storySession;
    private static float[] _storyOptionHoverProgress = Array.Empty<float>();
    private static float _storyOptionsProgress;
    private static int _hoveredStoryOption = -1;
    private static bool _storyPanelActive;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void OnModLoad()
    {
        _icon = ModContent.Request<Texture2D>(IconPath, AssetRequestMode.AsyncLoad);
        _hoverIcon = ModContent.Request<Texture2D>(HoverIconPath, AssetRequestMode.AsyncLoad);
        _activationIcon = ModContent.Request<Texture2D>(ActivationIconPath, AssetRequestMode.AsyncLoad);
        Asset<Texture2D> dialogueFrame1 = ModContent.Request<Texture2D>(DialogueFrame1Path, AssetRequestMode.AsyncLoad);
        Asset<Texture2D> dialogueFrame2 = ModContent.Request<Texture2D>(DialogueFrame2Path, AssetRequestMode.AsyncLoad);
        Asset<Texture2D> functionFrame = ModContent.Request<Texture2D>(FunctionFramePath, AssetRequestMode.AsyncLoad);
        _dialogueFrame1 = new DialogueFrameStyle(dialogueFrame1, 0.5f, 54f, 54f, 20f, 24f);
        _dialogueFrame2 = new DialogueFrameStyle(dialogueFrame2, 1f, 28f, 28f, 14f, 18f);
        _functionFrame = new DialogueFrameStyle(functionFrame, 1f, 54f, 54f, 21f, 26f);
        GuideConstructionPanel.Load();
    }

    public override void OnWorldUnload() => Reset();

    public override void OnModUnload()
    {
        Reset();
        _icon = null;
        _hoverIcon = null;
        _activationIcon = null;
        _dialogueFrame1 = null;
        _dialogueFrame2 = null;
        _functionFrame = null;
        _activeDialogueFrame = null;
        GuideConstructionPanel.Unload();
    }

    internal static void BeginActivation()
    {
        Reset();
        _activationPlaying = true;
        Main.playerInventory = true;
        SoundEngine.PlaySound(GuideRevivalSound);
    }

    internal static void DebugReset() => Reset();

    internal static bool Enqueue(GuideMessage message, bool repeat)
    {
        if (message == null || Main.dedServ || Main.LocalPlayer == null)
            return false;

        GuidePlayer guidePlayer = Main.LocalPlayer.GetModPlayer<GuidePlayer>();
        if (!guidePlayer.IsGuideRevived)
            return false;

        if (!repeat && (guidePlayer.HasSeen(message.Id) || PendingIds.Contains(message.Id)))
            return false;

        if (!repeat)
            guidePlayer.MarkSeen(message.Id);

        Pending.Enqueue(message);
        PendingIds.Add(message.Id);
        return true;
    }

    internal static bool ReplayLast()
    {
        if (_lastMessage == null)
            return false;

        return Enqueue(_lastMessage.AsReplay(), repeat: true);
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.gameMenu || Main.LocalPlayer == null)
        {
            _wasMouseLeft = false;
            _iconHovered = false;
            return;
        }

        if (!Main.LocalPlayer.GetModPlayer<GuidePlayer>().IsGuideRevived)
        {
            if (_activationPlaying || _lastMessage != null || Pending.Count > 0 ||
                _openProgress > 0f || _recordPanelMode != RecordPanelMode.None || _recordPanelProgress > 0f)
                Reset();
            _wasMouseLeft = Main.mouseLeft;
            _iconHovered = false;
            return;
        }

        if (_activationPlaying)
            Main.playerInventory = true;

        if (!Main.playerInventory)
        {
            _wasMouseLeft = Main.mouseLeft;
            _iconHovered = false;
            return;
        }

        float dt = MathHelper.Clamp((float)gameTime.ElapsedGameTime.TotalSeconds, 0f, 0.25f);
        if (UpdateActivationAnimation())
            BeginStoryDialogue(GuideStoryDialogueCatalog.CreateIntroduction());
        _nextMessageDelay = Math.Max(0f, _nextMessageDelay - dt);
        if (!_storyPanelActive && _recordPanelMode == RecordPanelMode.None && _active == null && Pending.Count > 0 &&
            _nextMessageDelay <= 0f && _openProgress <= 0.05f)
            ActivateNext();

        HandleInput(dt);
        _openProgress = UpdateVisibilityProgress(_openProgress, _expanded, dt);
        _recordPanelProgress = UpdateVisibilityProgress(
            _recordPanelProgress, _recordPanelMode != RecordPanelMode.None, dt);
        UpdateRecordPanelHeight(dt);
        UpdateStoryOptionAnimations(dt);
        IconInteraction.Update(_iconHovered, _iconHovered && Main.mouseLeft, dt);
        if (_storyPanelActive && _storySession == null && _openProgress <= 0.002f)
            _storyPanelActive = false;
        if (_active == null || !_expanded)
            return;

        _holdTime += dt;
        _revealCharacters = Math.Min(_active.Body.Length, _revealCharacters + TypeCharactersPerSecond * dt);
        if (_storySession != null)
        {
            if (_storySession.IsAwaitingChoice)
                return;

            if (_holdTime >= StoryReplyHoldSeconds && _revealCharacters >= _active.Body.Length)
                EndStoryDialogue();
            return;
        }

        if (_holdTime >= HoldSeconds && _revealCharacters >= _active.Body.Length)
            Collapse();
    }

    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        if (Main.gameMenu || !Main.playerInventory || Main.LocalPlayer == null || spriteBatch == null)
            return;

        if (!Main.LocalPlayer.GetModPlayer<GuidePlayer>().IsGuideRevived)
            return;

        Texture2D stableIconTexture = _icon?.Value;
        Texture2D iconTexture = _activationPlaying
            ? _activationIcon?.Value
            : _iconHovered ? _hoverIcon?.Value : stableIconTexture;
        if (stableIconTexture == null || iconTexture == null || !AreDialogueFramesReady())
            return;

        GuideUILayout layout = CalculateLayout(stableIconTexture);
        Rectangle iconBounds = layout.IconBounds;
        Vector2 screenMouse = Main.MouseScreen;
        float pulse = _activationPlaying || _active == null && Pending.Count == 0
            ? 1f
            : UIPulseEffect.Sample((float)Main.GlobalTimeWrappedHourly, 0.96f, 1.04f, MathHelper.TwoPi / 5f);
        Color iconColor = _activationPlaying || _active != null || Pending.Count > 0
            ? Color.White
            : new Color(205, 198, 220);
        Rectangle? iconSource = _activationPlaying
            ? new Rectangle(_activationFrame * ActivationFrameWidth, 0, ActivationFrameWidth, ActivationFrameHeight)
            : null;
        SpriteBatchX crispBatch = new(spriteBatch);
        crispBatch.Push(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullCounterClockwise,
            null,
            Matrix.Identity);
        try
        {
            float interactionOffsetY = _activationPlaying ? 0f : IconInteraction.GetOffsetY();
            float interactionScale = _activationPlaying ? 1f : IconInteraction.GetScale();
            Vector2 iconPosition = new(iconBounds.Left, iconBounds.Center.Y + interactionOffsetY);
            float iconScale = IconScale * pulse * interactionScale;
            float sourceHeight = iconSource?.Height ?? iconTexture.Height;
            spriteBatch.Draw(iconTexture, iconPosition, iconSource, iconColor, 0f,
                new Vector2(0f, sourceHeight * 0.5f), iconScale, SpriteEffects.None, 0f);
            DrawHoldFeedback(spriteBatch, iconBounds);

            if (_lastMessage != null && _openProgress > 0.01f)
            {
                Rectangle visualPanelBounds = GetPanelVisualBounds(
                    layout.DialogueBounds, iconBounds, out float panelOpacity);
                DrawPanel(spriteBatch, visualPanelBounds, _lastMessage, panelOpacity);
            }

            if (_recordPanelProgress > 0.01f)
            {
                Rectangle recordBounds = GetRecordPanelVisualBounds(
                    layout.FunctionBounds, out float recordOpacity);
                DrawRecordPanel(spriteBatch, recordBounds, recordOpacity, screenMouse);
            }
        }
        finally
        {
            crispBatch.Pop();
        }
    }

    private static void ActivateNext()
    {
        _active = Pending.Dequeue();
        PendingIds.Remove(_active.Id);
        _lastMessage = _active;
        if (_active.RecordInChat)
            Main.LocalPlayer.GetModPlayer<GuidePlayer>().AddChatEntry(
                _active.Id, GuideChatSpeaker.UnknownGuide, _active.Body);
        _holdTime = 0f;
        _revealCharacters = 0f;
        _expanded = true;
        SelectRandomDialogueFrame();
        SoundEngine.PlaySound(SoundID.MenuOpen with { Volume = 0.55f, Pitch = -0.08f });
    }

    private static bool UpdateActivationAnimation()
    {
        if (!_activationPlaying)
            return false;

        _activationFrameTick += 1f;
        if (_activationFrameTick < ActivationTicksPerFrame)
            return false;

        _activationFrameTick -= ActivationTicksPerFrame;
        _activationFrame++;
        if (_activationFrame < ActivationFrameCount)
            return false;

        _activationFrame = ActivationFrameCount - 1;
        _activationPlaying = false;
        return true;
    }

    private static void HandleInput(float dt)
    {
        bool leftDown = Main.mouseLeft;
        bool leftPressed = leftDown && !_wasMouseLeft;
        bool leftReleased = !leftDown && _wasMouseLeft;
        _wasMouseLeft = leftDown;

        if (_activationPlaying)
        {
            _iconHovered = false;
            ResetIconPress();
            return;
        }

        Texture2D iconTexture = _icon?.Value;
        if (iconTexture == null)
            return;

        GuideUILayout layout = CalculateLayout(iconTexture);
        Rectangle iconBounds = layout.IconBounds;
        Rectangle visualPanelBounds = GetPanelVisualBounds(layout.DialogueBounds, iconBounds, out _);
        Rectangle recordBounds = GetRecordPanelVisualBounds(layout.FunctionBounds, out _);
        Vector2 screenMouse = Main.MouseScreen;
        Rectangle iconInteractionBounds = iconBounds;
        iconInteractionBounds.Inflate(6, 4);
        bool iconHovered = iconInteractionBounds.Contains(screenMouse.ToPoint());
        _iconHovered = iconHovered;
        bool panelHovered = _openProgress > 0.25f && visualPanelBounds.Contains(screenMouse.ToPoint());
        bool recordHovered = _recordPanelMode != RecordPanelMode.None &&
            _recordPanelProgress > 0.25f && recordBounds.Contains(screenMouse.ToPoint());
        _hoveredStoryOption = GetHoveredStoryOption(
            screenMouse, visualPanelBounds, _activeDialogueFrame ?? _dialogueFrame1);
        if (iconHovered || panelHovered || recordHovered || _iconPressActive)
            Main.LocalPlayer.mouseInterface = true;

        if (_storySession != null)
        {
            ResetIconPress();
            if (leftPressed && _hoveredStoryOption >= 0)
                SelectStoryOption(_hoveredStoryOption);
            return;
        }

        if (recordHovered)
        {
            PlayerInput.LockVanillaMouseScroll("Luxcinder: Guide function UI");
            if (_recordPanelVisualMode == RecordPanelMode.Construction)
            {
                Rectangle constructionViewport = GetRecordViewport(recordBounds);
                GuideConstructionPanel.HandleScroll(constructionViewport);
                if (leftPressed && GuideConstructionPanel.HandleLeftClick(screenMouse, constructionViewport))
                    return;
            }
            else
            {
                HandleRecordScroll(recordBounds);
            }
        }

        HandleIconGesture(iconHovered, leftDown, leftPressed, leftReleased, dt);
        if (_iconPressActive || _constructionTriggered || leftReleased)
            return;

        if (!leftPressed)
            return;

        if (panelHovered)
            Collapse();
    }

    private static void HandleIconGesture(bool iconHovered, bool leftDown, bool leftPressed,
        bool leftReleased, float dt)
    {
        if (leftPressed && iconHovered)
        {
            _iconPressActive = true;
            _constructionTriggered = false;
            _fateThresholdReached = false;
            _iconPressDuration = 0f;
        }

        if (!_iconPressActive)
            return;

        if (!leftDown || !iconHovered)
        {
            float pressDuration = _iconPressDuration;
            bool shouldResolveGesture = leftReleased && iconHovered && !_constructionTriggered;
            ResetIconPress();
            if (shouldResolveGesture)
            {
                RecordPanelMode mode = pressDuration >= FatePerceptionHoldSeconds
                    ? RecordPanelMode.FatePerception
                    : RecordPanelMode.Memories;
                ToggleRecordPanel(mode, playFeedbackSound: mode == RecordPanelMode.Memories);
            }
            return;
        }

        _iconPressDuration = Math.Min(ConstructionHoldSeconds, _iconPressDuration + dt);
        if (!_fateThresholdReached && _iconPressDuration >= FatePerceptionHoldSeconds)
        {
            _fateThresholdReached = true;
            SoundEngine.PlaySound(FatePerceptionThresholdSound);
        }
        if (_constructionTriggered || _iconPressDuration < ConstructionHoldSeconds)
            return;

        _constructionTriggered = true;
        SoundEngine.PlaySound(ConstructionThresholdSound);
        OpenStrangeConstruction();
    }

    private static void ToggleRecordPanel(RecordPanelMode mode, bool playFeedbackSound = true)
    {
        bool shouldClose = _recordPanelMode == mode;
        _recordPanelMode = shouldClose ? RecordPanelMode.None : mode;
        if (!shouldClose)
            _recordPanelVisualMode = mode;
        _recordScroll = 0f;
        _scrollToRecordEnd = !shouldClose && mode == RecordPanelMode.Memories;

        if (!shouldClose)
        {
            if (!_recordHeightInitialized)
            {
                _recordPanelHeight = Math.Min(190f, RecordPanelHeight);
                _recordPanelHeightVelocity = 0f;
                _recordHeightInitialized = true;
            }

            Collapse();
        }

        if (playFeedbackSound)
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.5f });
    }

    private static void OpenStrangeConstruction()
    {
        _recordPanelMode = RecordPanelMode.Construction;
        _recordPanelVisualMode = RecordPanelMode.Construction;
        if (!_recordHeightInitialized)
        {
            _recordPanelHeight = Math.Min(190f, RecordPanelHeight);
            _recordPanelHeightVelocity = 0f;
            _recordHeightInitialized = true;
        }
        Collapse();
        Main.playerInventory = true;
        GuideConstructionPanel.Open();
    }

    private static void ResetIconPress()
    {
        _iconPressActive = false;
        _constructionTriggered = false;
        _fateThresholdReached = false;
        _iconPressDuration = 0f;
    }

    private static void Collapse()
    {
        _expanded = false;
        _active = null;
        _nextMessageDelay = MessageGapSeconds;
    }

    private static void Present(GuideMessage message)
    {
        _active = message;
        _lastMessage = message;
        _expanded = true;
        _holdTime = 0f;
        _revealCharacters = 0f;
        SelectRandomDialogueFrame();
        SoundEngine.PlaySound(SoundID.MenuOpen with { Volume = 0.55f, Pitch = -0.08f });
    }

    private static bool AreDialogueFramesReady() =>
        _dialogueFrame1?.Texture?.Value != null &&
        _dialogueFrame2?.Texture?.Value != null &&
        _functionFrame?.Texture?.Value != null;

    private static void SelectRandomDialogueFrame()
    {
        _activeDialogueFrame = Main.rand.NextBool() ? _dialogueFrame1 : _dialogueFrame2;
    }

    private static void BeginStoryDialogue(GuideStoryDialogue dialogue)
    {
        if (dialogue == null)
            return;

        _recordPanelMode = RecordPanelMode.None;
        _storySession = new GuideStoryDialogueSession(dialogue);
        _storyPanelActive = true;
        _storyOptionsProgress = 0f;
        _hoveredStoryOption = -1;
        _storyOptionHoverProgress = new float[dialogue.Options.Count];
        Main.LocalPlayer.GetModPlayer<GuidePlayer>().AddChatEntry(
            dialogue.Id, GuideChatSpeaker.UnknownGuide, dialogue.OpeningText);
        Present(new GuideMessage(dialogue.Id + ".opening", string.Empty, dialogue.OpeningText, recordInChat: false));
    }

    private static void SelectStoryOption(int index)
    {
        GuideStoryOption option = _storySession?.SelectOption(index);
        if (option == null)
            return;

        GuidePlayer guidePlayer = Main.LocalPlayer.GetModPlayer<GuidePlayer>();
        guidePlayer.AddChatEntry(_storySession.Dialogue.Id, GuideChatSpeaker.Player, option.PlayerText);
        guidePlayer.AddChatEntry(_storySession.Dialogue.Id, GuideChatSpeaker.UnknownGuide, option.GuideReply);
        PlayerOptionSpeechPopupSystem.Show(Main.LocalPlayer, option.PlayerText);
        SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.55f });
        _storyOptionsProgress = 0f;
        _hoveredStoryOption = -1;
        Array.Clear(_storyOptionHoverProgress, 0, _storyOptionHoverProgress.Length);
        Present(new GuideMessage(_storySession.Dialogue.Id + ".reply", string.Empty,
            option.GuideReply, recordInChat: false));
    }

    private static void EndStoryDialogue()
    {
        _storySession = null;
        _storyOptionsProgress = 0f;
        _hoveredStoryOption = -1;
        _storyOptionHoverProgress = Array.Empty<float>();
        Collapse();
    }

    private static void UpdateStoryOptionAnimations(float dt)
    {
        bool optionsVisible = _storySession?.IsAwaitingChoice == true && _active != null &&
            _revealCharacters >= _active.Body.Length;
        _storyOptionsProgress = UIExponentialApproach.Update(
            _storyOptionsProgress, optionsVisible ? 1f : 0f, optionsVisible ? 14f : 24f, dt);

        for (int i = 0; i < _storyOptionHoverProgress.Length; i++)
        {
            float target = optionsVisible && i == _hoveredStoryOption ? 1f : 0f;
            _storyOptionHoverProgress[i] = UIExponentialApproach.Update(
                _storyOptionHoverProgress[i], target, target > 0f ? 18f : 24f, dt);
        }
    }

    private static int GetHoveredStoryOption(Vector2 mouse, Rectangle panelBounds, DialogueFrameStyle style)
    {
        if (_storySession?.IsAwaitingChoice != true || _storyOptionsProgress < 0.65f ||
            _active == null || _revealCharacters < _active.Body.Length)
            return -1;

        for (int i = 0; i < _storySession.Dialogue.Options.Count; i++)
        {
            if (GetStoryOptionBounds(panelBounds, style, i).Contains(mouse.ToPoint()))
                return i;
        }

        return -1;
    }

    private static float UpdateVisibilityProgress(float current, bool visible, float dt)
    {
        float target = visible ? 1f : 0f;
        float response = visible ? PanelOpenResponse : PanelCloseResponse;
        float result = UIExponentialApproach.Update(current, target, response, dt);
        return MathF.Abs(result - target) <= 0.002f ? target : result;
    }

    private static void UpdateRecordPanelHeight(float dt)
    {
        if (!_recordHeightInitialized)
            return;

        float target = _recordPanelMode == RecordPanelMode.None ? 190f : RecordPanelHeight;
        UISpringAnimation.Update(ref _recordPanelHeight, ref _recordPanelHeightVelocity, target, dt,
            RecordSpringStrength, RecordSpringDamping);
        if (MathF.Abs(_recordPanelHeight - target) <= 0.25f && MathF.Abs(_recordPanelHeightVelocity) <= 1f)
        {
            _recordPanelHeight = target;
            _recordPanelHeightVelocity = 0f;
        }
    }

    private static GuideUILayout CalculateLayout(Texture2D iconTexture)
    {
        Texture2D hoverTexture = _hoverIcon?.Value;
        Vector2 iconSize = new(
            Math.Max(iconTexture.Width, hoverTexture?.Width ?? 0) * IconScale,
            Math.Max(iconTexture.Height, hoverTexture?.Height ?? 0) * IconScale);
        float desiredHeight = _recordHeightInitialized ? _recordPanelHeight : RecordPanelHeight;
        desiredHeight = MathHelper.Clamp(desiredHeight, 190f, RecordPanelHeight + 12f);
        return GuideUILayoutCalculator.Calculate(
            Main.screenWidth,
            Main.screenHeight,
            iconSize,
            _storyPanelActive,
            _recordPanelVisualMode == RecordPanelMode.Construction,
            desiredHeight,
            LuxcinderClientConfig.Instance.GuideOffsetUpPixels);
    }

    private static Rectangle GetPanelVisualBounds(Rectangle bounds, Rectangle iconBounds, out float opacity)
    {
        float slideDirection = bounds.Center.X >= iconBounds.Center.X ? -1f : 1f;
        float hiddenX = bounds.X + slideDirection * PanelSlidePixels;
        UISlideFadeSample sample = _expanded
            ? UISlideFadeTransition.Enter(hiddenX, bounds.X, _openProgress)
            : UISlideFadeTransition.Exit(bounds.X, hiddenX, 1f - _openProgress);
        opacity = sample.Opacity;
        return new Rectangle((int)MathF.Round(sample.Position), bounds.Y, bounds.Width, bounds.Height);
    }

    private static Rectangle GetRecordPanelVisualBounds(Rectangle bounds, out float opacity)
    {
        float hiddenX = bounds.X - PanelSlidePixels;
        UISlideFadeSample sample = _recordPanelMode != RecordPanelMode.None
            ? UISlideFadeTransition.Enter(hiddenX, bounds.X, _recordPanelProgress)
            : UISlideFadeTransition.Exit(bounds.X, hiddenX, 1f - _recordPanelProgress);
        opacity = sample.Opacity;
        return new Rectangle((int)MathF.Round(sample.Position), bounds.Y, bounds.Width, bounds.Height);
    }

    private static void DrawPanel(SpriteBatch spriteBatch, Rectangle bounds, GuideMessage message, float opacity)
    {
        DialogueFrameStyle style = _activeDialogueFrame ?? _dialogueFrame1;
        DrawDialogueFrame(spriteBatch, bounds, Color.White * opacity, style);
        if (message.RecordInChat && _holdTime < HighlightDuration)
        {
            Rectangle highlightBounds = new(bounds.X + 20, bounds.Y + 12, bounds.Width - 40, bounds.Height - 24);
            UIHighlightSweepEffect.Draw(spriteBatch, highlightBounds, new Color(196, 174, 255) * opacity,
                _holdTime / HighlightDuration, HighlightSettings);
        }

        if (opacity <= 0.02f)
            return;

        float textAlpha = opacity * UIEasing.SmootherStep(MathHelper.Clamp((_openProgress - 0.16f) / 0.84f, 0f, 1f));
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float left = bounds.X + style.ContentLeft;
        float top = bounds.Y + style.ContentTop;
        float textWidth = bounds.Width - style.ContentLeft - style.ContentRight;
        string speaker = Language.GetTextValue("Mods.Luxcinder.Guidance.Name");
        Utils.DrawBorderStringFourWay(spriteBatch, font, speaker, left, top,
            new Color(180, 160, 245) * textAlpha, Color.Black * (0.7f * textAlpha), Vector2.Zero, 0.72f);

        string title = FitSingleLine(font, message.Title, textWidth, 0.82f);
        Utils.DrawBorderStringFourWay(spriteBatch, font, title, left, top + 20f,
            Color.White * textAlpha, Color.Black * (0.7f * textAlpha), Vector2.Zero, 0.82f);

        int revealCount = Math.Clamp((int)_revealCharacters, 0, message.Body.Length);
        IReadOnlyList<string> lines = WrapText(font, message.Body.Substring(0, revealCount),
            textWidth, 0.72f, 3);
        for (int i = 0; i < lines.Count; i++)
        {
            Utils.DrawBorderStringFourWay(spriteBatch, font, lines[i], left, top + 46f + i * 18f,
                new Color(218, 221, 232) * textAlpha, Color.Black * (0.65f * textAlpha), Vector2.Zero, 0.72f);
        }

        DrawStoryOptions(spriteBatch, bounds, style, font, textAlpha);
    }

    private static void DrawStoryOptions(SpriteBatch spriteBatch, Rectangle panelBounds,
        DialogueFrameStyle style, DynamicSpriteFont font, float opacity)
    {
        if (_storySession?.IsAwaitingChoice != true || _storyOptionsProgress <= 0.01f)
            return;

        float optionsOpacity = opacity * UIEasing.SmootherStep(_storyOptionsProgress);
        for (int i = 0; i < _storySession.Dialogue.Options.Count; i++)
        {
            Rectangle bounds = GetStoryOptionBounds(panelBounds, style, i);
            float hover = i < _storyOptionHoverProgress.Length
                ? UIEasing.SmootherStep(_storyOptionHoverProgress[i])
                : 0f;
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, bounds,
                Color.Lerp(new Color(53, 43, 67), new Color(104, 80, 139), hover) * (0.58f * optionsOpacity));
            spriteBatch.Draw(TextureAssets.MagicPixel.Value,
                new Rectangle(bounds.X, bounds.Y, 2, bounds.Height),
                Color.Lerp(new Color(126, 108, 157), new Color(211, 194, 255), hover) * optionsOpacity);

            string text = FitSingleLine(font, _storySession.Dialogue.Options[i].PlayerText,
                bounds.Width - 22f, 0.72f);
            Utils.DrawBorderStringFourWay(spriteBatch, font, text,
                bounds.X + 12f + 4f * hover, bounds.Y + 5f,
                Color.Lerp(new Color(220, 216, 230), Color.White, hover) * optionsOpacity,
                Color.Black * (0.65f * optionsOpacity), Vector2.Zero, 0.72f);
        }
    }

    private static Rectangle GetStoryOptionBounds(Rectangle panelBounds, DialogueFrameStyle style, int index)
    {
        int left = panelBounds.X + (int)style.ContentLeft;
        int top = (int)(panelBounds.Y + StoryOptionTop + index * (StoryOptionHeight + StoryOptionSpacing));
        int width = panelBounds.Width - (int)style.ContentLeft - (int)style.ContentRight;
        return new Rectangle(left, top, width, (int)StoryOptionHeight);
    }

    private static void DrawHoldFeedback(SpriteBatch spriteBatch, Rectangle iconBounds)
    {
        if (!_iconPressActive)
            return;

        float progress = MathHelper.Clamp(_iconPressDuration / ConstructionHoldSeconds, 0f, 1f);
        float eased = UIEasing.SmootherStep(progress);
        Rectangle track = new(iconBounds.X + 5, iconBounds.Bottom + 4,
            Math.Max(12, iconBounds.Width - 10), 2);
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, track, new Color(59, 48, 72) * 0.72f);
        spriteBatch.Draw(TextureAssets.MagicPixel.Value,
            new Rectangle(track.X, track.Y, Math.Max(1, (int)(track.Width * eased)), track.Height),
            new Color(205, 184, 247) * 0.95f);
        int fateMarkerX = track.X + (int)MathF.Round(track.Width *
            FatePerceptionHoldSeconds / ConstructionHoldSeconds);
        spriteBatch.Draw(TextureAssets.MagicPixel.Value,
            new Rectangle(fateMarkerX, track.Y - 1, 1, track.Height + 2),
            new Color(235, 222, 255) * 0.8f);
        if (_constructionTriggered)
        {
            UIFocusRingEffect.Draw(spriteBatch, iconBounds, new Color(190, 164, 238),
                (float)Main.GlobalTimeWrappedHourly);
        }
    }

    private static void DrawRecordPanel(SpriteBatch spriteBatch, Rectangle bounds, float opacity, Vector2 mouse)
    {
        DrawDialogueFrame(spriteBatch, bounds, Color.White * opacity, _functionFrame);
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Rectangle viewport = GetRecordViewport(bounds);
        int count = _recordPanelVisualMode switch
        {
            RecordPanelMode.Construction => GuideConstructionPanel.Count,
            RecordPanelMode.FatePerception => GetRecordedMissions().Count,
            _ => Main.LocalPlayer.GetModPlayer<GuidePlayer>().ChatHistory.Count,
        };
        string titleKey = _recordPanelVisualMode switch
        {
            RecordPanelMode.Construction => "Mods.Luxcinder.Guidance.Construction.Title",
            RecordPanelMode.FatePerception => "Mods.Luxcinder.Guidance.Records.FatePerceptionTitle",
            _ => "Mods.Luxcinder.Guidance.Records.MemoriesTitle",
        };
        string title = Language.GetTextValue(titleKey);
        string countText = Language.GetTextValue("Mods.Luxcinder.Guidance.Records.Count", count);

        Utils.DrawBorderStringFourWay(spriteBatch, font, title,
            bounds.X + _functionFrame.ContentLeft, bounds.Y + _functionFrame.ContentTop,
            new Color(226, 217, 255) * opacity, Color.Black * (0.7f * opacity), Vector2.Zero, 0.9f);
        Vector2 countSize = font.MeasureString(countText) * 0.66f;
        Utils.DrawBorderStringFourWay(spriteBatch, font, countText,
            bounds.Right - _functionFrame.ContentRight - countSize.X,
            bounds.Y + _functionFrame.ContentTop + 4f,
            new Color(164, 157, 184) * opacity, Color.Black * (0.65f * opacity), Vector2.Zero, 0.66f);
        spriteBatch.Draw(TextureAssets.MagicPixel.Value,
            new Rectangle(viewport.X, viewport.Y - 8, viewport.Width, 1),
            new Color(116, 101, 137) * (0.5f * opacity));

        if (_recordPanelVisualMode == RecordPanelMode.Construction)
        {
            GuideConstructionPanel.Draw(spriteBatch, viewport, font, opacity, mouse);
            return;
        }

        float maxScroll = _recordPanelVisualMode == RecordPanelMode.FatePerception
            ? DrawTaskRecords(spriteBatch, viewport, font, opacity)
            : DrawChatRecords(spriteBatch, viewport, font, opacity);
        DrawRecordScrollbar(spriteBatch, viewport, maxScroll, opacity);
        UIEdgeFadeEffect.DrawVertical(spriteBatch, viewport, new Color(65, 49, 76), 18f, 0.42f * opacity);
    }

    private static float DrawChatRecords(SpriteBatch spriteBatch, Rectangle viewport,
        DynamicSpriteFont font, float opacity)
    {
        IReadOnlyList<GuideChatEntry> entries = Main.LocalPlayer.GetModPlayer<GuidePlayer>().ChatHistory;
        if (entries.Count == 0)
        {
            DrawRecordEmpty(spriteBatch, viewport, font, opacity,
                "Mods.Luxcinder.Guidance.Records.MemoriesEmpty");
            _recordScroll = 0f;
            return 0f;
        }

        float contentHeight = GetChatContentHeight(font, entries, viewport.Width);
        float maxScroll = Math.Max(0f, contentHeight - viewport.Height);
        if (_scrollToRecordEnd)
        {
            _recordScroll = maxScroll;
            _scrollToRecordEnd = false;
        }
        _recordScroll = MathHelper.Clamp(_recordScroll, 0f, maxScroll);

        float y = viewport.Y - _recordScroll;
        int visibleIndex = 0;
        for (int entryIndex = 0; entryIndex < entries.Count; entryIndex++)
        {
            GuideChatEntry entry = entries[entryIndex];
            IReadOnlyList<string> lines = ChatLayoutLines[entryIndex];
            float entryHeight = lines.Count * ChatLineHeight + ChatEntrySpacing;
            if (y + entryHeight >= viewport.Top && y <= viewport.Bottom)
            {
                float reveal = UIStaggerAnimation.GetItemProgress(
                    _recordPanelProgress, Math.Min(visibleIndex, 6), 7, 0.045f);
                float entryOpacity = opacity * reveal;
                float x = viewport.X + 4f + (1f - reveal) * 10f;
                Color textColor = entry.Speaker == GuideChatSpeaker.Player
                    ? new Color(224, 225, 235)
                    : new Color(205, 185, 246);
                for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
                {
                    float lineY = y + lineIndex * ChatLineHeight;
                    if (lineY < viewport.Top || lineY + ChatLineHeight > viewport.Bottom)
                        continue;
                    Utils.DrawBorderStringFourWay(spriteBatch, font, lines[lineIndex], x, lineY,
                        textColor * entryOpacity, Color.Black * (0.62f * entryOpacity), Vector2.Zero, 0.72f);
                }
                visibleIndex++;
            }
            y += entryHeight;
        }

        return maxScroll;
    }

    private static float DrawTaskRecords(SpriteBatch spriteBatch, Rectangle viewport,
        DynamicSpriteFont font, float opacity)
    {
        List<Mission> missions = GetRecordedMissions();
        if (missions.Count == 0)
        {
            DrawRecordEmpty(spriteBatch, viewport, font, opacity,
                "Mods.Luxcinder.Guidance.Records.FatePerceptionEmpty");
            _recordScroll = 0f;
            return 0f;
        }

        float contentHeight = missions.Count * TaskRowHeight;
        float maxScroll = Math.Max(0f, contentHeight - viewport.Height);
        _recordScroll = MathHelper.Clamp(_recordScroll, 0f, maxScroll);
        float y = viewport.Y - _recordScroll;
        int visibleIndex = 0;
        for (int index = 0; index < missions.Count; index++)
        {
            Mission mission = missions[index];
            if (y + TaskRowHeight >= viewport.Top && y <= viewport.Bottom)
            {
                float reveal = UIStaggerAnimation.GetItemProgress(
                    _recordPanelProgress, Math.Min(visibleIndex, 6), 7, 0.045f);
                float rowOpacity = opacity * reveal;
                float x = viewport.X + (1f - reveal) * 10f;
                string name = FitSingleLine(font, mission.Name?.Value ?? mission.Id,
                    viewport.Width - 128f, 0.78f);
                string status = GetMissionStatusText(mission.Status);
                Color statusColor = GetMissionStatusColor(mission.Status);
                Utils.DrawBorderStringFourWay(spriteBatch, font, name, x + 4f, y + 5f,
                    new Color(231, 227, 238) * rowOpacity,
                    Color.Black * (0.65f * rowOpacity), Vector2.Zero, 0.78f);
                Vector2 statusSize = font.MeasureString(status) * 0.66f;
                Utils.DrawBorderStringFourWay(spriteBatch, font, status,
                    viewport.Right - statusSize.X - 5f, y + 7f,
                    statusColor * rowOpacity, Color.Black * (0.65f * rowOpacity), Vector2.Zero, 0.66f);

                string description = mission.Description?.Value ?? string.Empty;
                IReadOnlyList<string> lines = WrapText(font, description, viewport.Width - 14f, 0.63f, 2);
                for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
                {
                    Utils.DrawBorderStringFourWay(spriteBatch, font, lines[lineIndex], x + 6f,
                        y + 30f + lineIndex * 17f, new Color(168, 164, 180) * rowOpacity,
                        Color.Black * (0.58f * rowOpacity), Vector2.Zero, 0.63f);
                }
                spriteBatch.Draw(TextureAssets.MagicPixel.Value,
                    new Rectangle(viewport.X + 2, (int)(y + TaskRowHeight - 1), viewport.Width - 4, 1),
                    new Color(112, 99, 130) * (0.42f * rowOpacity));
                visibleIndex++;
            }
            y += TaskRowHeight;
        }

        return maxScroll;
    }

    private static void DrawRecordEmpty(SpriteBatch spriteBatch, Rectangle viewport,
        DynamicSpriteFont font, float opacity, string localizationKey)
    {
        string empty = Language.GetTextValue(localizationKey);
        Utils.DrawBorderStringFourWay(spriteBatch, font, empty, viewport.X + 4f, viewport.Y + 16f,
            new Color(174, 169, 188) * opacity,
            Color.Black * (0.62f * opacity), Vector2.Zero, 0.74f);
    }

    private static void DrawRecordScrollbar(SpriteBatch spriteBatch, Rectangle viewport,
        float maxScroll, float opacity)
    {
        if (maxScroll <= 0.5f)
            return;

        Rectangle track = new(viewport.Right + 9, viewport.Y, 2, viewport.Height);
        float contentHeight = viewport.Height + maxScroll;
        int thumbHeight = Math.Max(22, (int)(viewport.Height * viewport.Height / contentHeight));
        int thumbY = viewport.Y + (int)((viewport.Height - thumbHeight) * (_recordScroll / maxScroll));
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, track,
            new Color(72, 62, 84) * (0.55f * opacity));
        spriteBatch.Draw(TextureAssets.MagicPixel.Value,
            new Rectangle(track.X, thumbY, track.Width, thumbHeight),
            new Color(184, 164, 218) * (0.82f * opacity));
    }

    private static void HandleRecordScroll(Rectangle bounds)
    {
        int wheel = PlayerInput.ScrollWheelDeltaForUI;
        if (wheel == 0)
            return;

        Rectangle viewport = GetRecordViewport(bounds);
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float contentHeight = _recordPanelVisualMode == RecordPanelMode.FatePerception
            ? GetRecordedMissions().Count * TaskRowHeight
            : GetChatContentHeight(font,
                Main.LocalPlayer.GetModPlayer<GuidePlayer>().ChatHistory, viewport.Width);
        float maxScroll = Math.Max(0f, contentHeight - viewport.Height);
        _recordScroll = MathHelper.Clamp(
            _recordScroll + (wheel < 0 ? RecordScrollStep : -RecordScrollStep), 0f, maxScroll);
        _scrollToRecordEnd = false;
        PlayerInput.ScrollWheelDeltaForUI = 0;
    }

    private static Rectangle GetRecordViewport(Rectangle bounds) => new(
        bounds.X + (int)_functionFrame.ContentLeft,
        bounds.Y + (int)RecordHeaderHeight,
        bounds.Width - (int)_functionFrame.ContentLeft - (int)_functionFrame.ContentRight - 12,
        Math.Max(1, bounds.Height - (int)RecordHeaderHeight - (int)_functionFrame.ContentBottom));

    private static float GetChatContentHeight(DynamicSpriteFont font,
        IReadOnlyList<GuideChatEntry> entries, float width)
    {
        int layoutWidth = Math.Max(1, (int)MathF.Round(width));
        string culture = Language.ActiveCulture.Name;
        int signature = ComputeChatLayoutSignature(entries);
        if (_chatLayoutSignature == signature && _chatLayoutWidth == layoutWidth &&
            string.Equals(_chatLayoutCulture, culture, StringComparison.Ordinal))
            return _chatLayoutContentHeight;

        ChatLayoutLines.Clear();
        _chatLayoutContentHeight = 0f;
        string separator = Language.GetTextValue("Mods.Luxcinder.Guidance.Chat.SpeakerSeparator");
        for (int i = 0; i < entries.Count; i++)
        {
            string paragraph = entries[i].GetSpeakerName() + separator + entries[i].Text;
            IReadOnlyList<string> lines = WrapText(font, paragraph, width - 8f, 0.72f, 12);
            ChatLayoutLines.Add(lines);
            _chatLayoutContentHeight += lines.Count * ChatLineHeight + ChatEntrySpacing;
        }

        _chatLayoutSignature = signature;
        _chatLayoutWidth = layoutWidth;
        _chatLayoutCulture = culture;
        return _chatLayoutContentHeight;
    }

    private static int ComputeChatLayoutSignature(IReadOnlyList<GuideChatEntry> entries)
    {
        HashCode hash = new();
        hash.Add(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            hash.Add(entries[i].Speaker);
            hash.Add(entries[i].Text, StringComparer.Ordinal);
        }
        return hash.ToHashCode();
    }

    private static List<Mission> GetRecordedMissions()
    {
        List<Mission> missions = Main.LocalPlayer.GetModPlayer<MissionPlayer>().GetAllMissions()
            .Where(mission => mission != null && mission.Status != MissionStatus.NotAccepted &&
                mission.Status != MissionStatus.Rejected)
            .ToList();
        missions.Sort((left, right) =>
        {
            int status = GetMissionStatusWeight(left.Status).CompareTo(GetMissionStatusWeight(right.Status));
            return status != 0 ? status : string.CompareOrdinal(left.Id, right.Id);
        });
        return missions;
    }

    private static int GetMissionStatusWeight(MissionStatus status) => status switch
    {
        MissionStatus.CanComplete => 0,
        MissionStatus.InProgress => 1,
        MissionStatus.Completed => 2,
        _ => 3,
    };

    private static string GetMissionStatusText(MissionStatus status) => Language.GetTextValue(
        "Mods.Luxcinder.Guidance.Records.Status." + status);

    private static Color GetMissionStatusColor(MissionStatus status) => status switch
    {
        MissionStatus.CanComplete => new Color(173, 226, 174),
        MissionStatus.Completed => new Color(157, 153, 168),
        _ => new Color(217, 205, 236),
    };

    private static void DrawDialogueFrame(SpriteBatch spriteBatch, Rectangle bounds, Color color,
        DialogueFrameStyle style)
    {
        Texture2D texture = style.Texture.Value;
        int sourceLeftWidth = (texture.Width - DialogueStretchPixels) / 2;
        int sourceRightWidth = texture.Width - sourceLeftWidth - DialogueStretchPixels;
        int sourceTopHeight = (texture.Height - DialogueStretchPixels) / 2;
        int sourceBottomHeight = texture.Height - sourceTopHeight - DialogueStretchPixels;
        int naturalWidth = (int)MathF.Round(texture.Width * style.AssetScale);
        int naturalHeight = (int)MathF.Round(texture.Height * style.AssetScale);
        int naturalMiddleWidth = Math.Max(1, (int)MathF.Round(DialogueStretchPixels * style.AssetScale));
        int naturalMiddleHeight = Math.Max(1, (int)MathF.Round(DialogueStretchPixels * style.AssetScale));
        int leftWidth = (naturalWidth - naturalMiddleWidth) / 2;
        int rightWidth = naturalWidth - naturalMiddleWidth - leftWidth;
        int topHeight = (naturalHeight - naturalMiddleHeight) / 2;
        int bottomHeight = naturalHeight - naturalMiddleHeight - topHeight;
        int middleWidth = Math.Max(naturalMiddleWidth, bounds.Width - leftWidth - rightWidth);
        int middleHeight = Math.Max(naturalMiddleHeight, bounds.Height - topHeight - bottomHeight);

        int sourceRightX = sourceLeftWidth + DialogueStretchPixels;
        int sourceBottomY = sourceTopHeight + DialogueStretchPixels;
        int destinationMiddleX = bounds.X + leftWidth;
        int destinationRightX = bounds.Right - rightWidth;
        int destinationMiddleY = bounds.Y + topHeight;
        int destinationBottomY = bounds.Bottom - bottomHeight;

        spriteBatch.Draw(texture, new Rectangle(bounds.X, bounds.Y, leftWidth, topHeight),
            new Rectangle(0, 0, sourceLeftWidth, sourceTopHeight), color);
        spriteBatch.Draw(texture, new Rectangle(destinationMiddleX, bounds.Y, middleWidth, topHeight),
            new Rectangle(sourceLeftWidth, 0, DialogueStretchPixels, sourceTopHeight), color);
        spriteBatch.Draw(texture, new Rectangle(destinationRightX, bounds.Y, rightWidth, topHeight),
            new Rectangle(sourceRightX, 0, sourceRightWidth, sourceTopHeight), color);
        spriteBatch.Draw(texture, new Rectangle(bounds.X, destinationMiddleY, leftWidth, middleHeight),
            new Rectangle(0, sourceTopHeight, sourceLeftWidth, DialogueStretchPixels), color);
        spriteBatch.Draw(texture, new Rectangle(destinationMiddleX, destinationMiddleY, middleWidth, middleHeight),
            new Rectangle(sourceLeftWidth, sourceTopHeight, DialogueStretchPixels, DialogueStretchPixels), color);
        spriteBatch.Draw(texture, new Rectangle(destinationRightX, destinationMiddleY, rightWidth, middleHeight),
            new Rectangle(sourceRightX, sourceTopHeight, sourceRightWidth, DialogueStretchPixels), color);
        spriteBatch.Draw(texture, new Rectangle(bounds.X, destinationBottomY, leftWidth, bottomHeight),
            new Rectangle(0, sourceBottomY, sourceLeftWidth, sourceBottomHeight), color);
        spriteBatch.Draw(texture, new Rectangle(destinationMiddleX, destinationBottomY, middleWidth, bottomHeight),
            new Rectangle(sourceLeftWidth, sourceBottomY, DialogueStretchPixels, sourceBottomHeight), color);
        spriteBatch.Draw(texture, new Rectangle(destinationRightX, destinationBottomY, rightWidth, bottomHeight),
            new Rectangle(sourceRightX, sourceBottomY, sourceRightWidth, sourceBottomHeight), color);
    }

    private static IReadOnlyList<string> WrapText(DynamicSpriteFont font, string text, float maxWidth, float scale, int maxLines)
    {
        List<string> lines = new();
        string remaining = text?.Replace("\r", string.Empty) ?? string.Empty;
        while (remaining.Length > 0 && lines.Count < maxLines)
        {
            int newline = remaining.IndexOf('\n');
            string paragraph = newline >= 0 ? remaining.Substring(0, newline) : remaining;
            int take = FindFittingLength(font, paragraph, maxWidth, scale);
            if (take == 0 && paragraph.Length > 0)
                take = 1;

            if (take < paragraph.Length)
            {
                int space = paragraph.LastIndexOf(' ', Math.Max(0, take - 1), take);
                if (space > 0)
                    take = space;
            }

            lines.Add(paragraph.Substring(0, take).Trim());
            remaining = take < paragraph.Length
                ? paragraph.Substring(take).TrimStart()
                : newline >= 0 ? remaining.Substring(newline + 1) : string.Empty;
        }

        if (remaining.Length > 0 && lines.Count > 0)
            lines[^1] = FitSingleLine(font, lines[^1] + "...", maxWidth, scale);
        return lines;
    }

    private static int FindFittingLength(DynamicSpriteFont font, string text, float maxWidth, float scale)
    {
        int low = 0;
        int high = text.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (font.MeasureString(text.Substring(0, mid)).X * scale <= maxWidth)
                low = mid;
            else
                high = mid - 1;
        }
        return low;
    }

    private static string FitSingleLine(DynamicSpriteFont font, string text, float maxWidth, float scale)
    {
        text ??= string.Empty;
        if (font.MeasureString(text).X * scale <= maxWidth)
            return text;

        const string suffix = "...";
        int length = FindFittingLength(font, text, maxWidth - font.MeasureString(suffix).X * scale, scale);
        return text.Substring(0, length).TrimEnd() + suffix;
    }

    private static void Reset()
    {
        Pending.Clear();
        PendingIds.Clear();
        _active = null;
        _activeDialogueFrame = null;
        _lastMessage = null;
        _holdTime = 0f;
        _revealCharacters = 0f;
        _openProgress = 0f;
        _recordPanelProgress = 0f;
        _recordPanelHeight = 0f;
        _recordPanelHeightVelocity = 0f;
        _nextMessageDelay = 0f;
        _expanded = false;
        _recordPanelMode = RecordPanelMode.None;
        _recordPanelVisualMode = RecordPanelMode.None;
        _recordScroll = 0f;
        _iconHovered = false;
        _wasMouseLeft = false;
        _recordHeightInitialized = false;
        _iconPressActive = false;
        _constructionTriggered = false;
        _fateThresholdReached = false;
        _iconPressDuration = 0f;
        _scrollToRecordEnd = false;
        ChatLayoutLines.Clear();
        _chatLayoutSignature = 0;
        _chatLayoutWidth = 0;
        _chatLayoutCulture = string.Empty;
        _chatLayoutContentHeight = 0f;
        _activationPlaying = false;
        _activationFrame = 0;
        _activationFrameTick = 0;
        _storySession = null;
        _storyOptionHoverProgress = Array.Empty<float>();
        _storyOptionsProgress = 0f;
        _hoveredStoryOption = -1;
        _storyPanelActive = false;
        GuideConstructionPanel.Reset();
        IconInteraction.Reset();
    }
}
