using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Configs;
using Luxcinder.Core.Renderer;
using Luxcinder.Content.MainDialogueSystem.UI;
using Luxcinder.Functions.Features.GloomMessenger.UI;
using Luxcinder.Functions.Features.GloomMessenger.Story;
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
using Terraria.UI;

namespace Luxcinder.Functions.Features.GloomMessenger;

internal sealed class GloomMessengerSystem : ModSystem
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

    private const string AssetRoot = "Luxcinder/Assets/Textures/UI/GloomMessenger";
    private const string IconPath = AssetRoot + "/FruitlessFlower";
    private const string HoverIconPath = AssetRoot + "/FruitlessFlower2";
    private const string ActivationIconPath = AssetRoot + "/FruitlessFlower3";
    private const string DialogueFrame1Path = AssetRoot + "/GloomMessengerDialogue";
    private const string DialogueFrame2Path = AssetRoot + "/GloomMessengerDialogue2";
    private const string FunctionFramePath = AssetRoot + "/GloomMessengerDialogue3";
    private const int ActivationFrameWidth = 86;
    private const int ActivationFrameHeight = 88;
    private const int ActivationFrameCount = 26;
    private const float ActivationTicksPerFrame = 4.8f;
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

    private static readonly Queue<GloomMessengerMessage> Pending = new();
    private static readonly HashSet<string> PendingIds = new(StringComparer.Ordinal);
    private static readonly SoundStyle FatePerceptionThresholdSound = new(
        "Luxcinder/Assets/Sounds/UI/GloomMessenger/QuestActivationSFX");
    private static readonly SoundStyle ConstructionThresholdSound = new(
        "Luxcinder/Assets/Sounds/UI/GloomMessenger/BlueprintActivationSFX");
    private static readonly SoundStyle GloomMessengerRevivalSound = new(
        "Luxcinder/Assets/Sounds/UI/GloomMessenger/FruitlessFlowerRevival");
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
    private static GloomMessengerMessage _active;
    private static GloomMessengerMessage _lastMessage;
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
    private static GloomMessengerStoryDialogueSession _storySession;
    private static float[] _storyOptionHoverProgress = Array.Empty<float>();
    private static float _storyOptionsProgress;
    private static int _hoveredStoryOption = -1;
    private static bool _storyPanelActive;
    private static bool _iconDragging;
    private static Vector2 _dragStartMouse;
    private static float _dragStartOffsetRight;
    private static float _dragStartOffsetUp;
    private static bool _dragMoved;
    private static bool _functionPanelDragging;
    private static Vector2 _functionDragStartMouse;
    private static Vector2 _functionDragStartOffset;
    private static bool _functionDragMoved;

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
        GloomMessengerConstructionPanel.Load();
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
        GloomMessengerConstructionPanel.Unload();
    }

    internal static void BeginActivation()
    {
        Reset();
        _activationPlaying = true;
        SoundEngine.PlaySound(GloomMessengerRevivalSound);
    }

    internal static void DebugReset() => Reset();

    internal static bool Enqueue(GloomMessengerMessage message, bool repeat)
    {
        if (message == null || Main.dedServ || Main.LocalPlayer == null)
            return false;

        GloomMessengerPlayer messengerPlayer = Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>();
        if (!messengerPlayer.IsGloomMessengerRevived)
            return false;

        if (!repeat && (messengerPlayer.HasSeen(message.Id) || PendingIds.Contains(message.Id)))
            return false;

        if (!repeat)
            messengerPlayer.MarkSeen(message.Id);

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

        if (!Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().IsGloomMessengerRevived)
        {
            if (_activationPlaying || _lastMessage != null || Pending.Count > 0 ||
                _openProgress > 0f || _recordPanelMode != RecordPanelMode.None || _recordPanelProgress > 0f)
                Reset();
            _wasMouseLeft = Main.mouseLeft;
            _iconHovered = false;
            return;
        }

        float dt = MathHelper.Clamp((float)gameTime.ElapsedGameTime.TotalSeconds, 0f, 0.25f);
        if (UpdateActivationAnimation())
            BeginStoryDialogue(GloomMessengerStoryDialogueCatalog.CreateIntroduction());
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

    // 按优先级寻找鼠标相关图层：插在它之前，保证鼠标/光标绘制在幽光行者 UI 之上。
    private static readonly string[] MouseLayerAnchors =
    {
        "Vanilla: Cursor",
        "Vanilla: Mouse Text",
        "Vanilla: Mouse Over",
    };

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text"));
        var messengerLayer = new LegacyGameInterfaceLayer("Luxcinder: Gloom Messenger Fixed Overlay", () =>
        {
            DrawFixedOverlay(Main.spriteBatch);
            return true;
        }, InterfaceScaleType.None);
        if (mouseTextIndex != -1)
            layers.Insert(mouseTextIndex, messengerLayer);
        else
            layers.Add(messengerLayer);
    }

    private void DrawFixedOverlay(SpriteBatch spriteBatch)
    {
        if (Main.gameMenu || Main.LocalPlayer == null || spriteBatch == null)
            return;
        if (!Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().IsGloomMessengerRevived)
            return;
        Texture2D stableIconTexture = _icon?.Value;
        Texture2D iconTexture = _activationPlaying ? _activationIcon?.Value : _iconHovered ? _hoverIcon?.Value : stableIconTexture;
        if (stableIconTexture == null || iconTexture == null || !AreDialogueFramesReady())
            return;
        GloomMessengerUILayout layout = CalculateLayoutFixed(stableIconTexture);
        Rectangle iconBounds = layout.IconBounds;
        Vector2 screenMouse = GetUiMousePosition();
        float pulse = _activationPlaying || _active == null && Pending.Count == 0
            ? 1f
            : UIPulseEffect.Sample((float)Main.GlobalTimeWrappedHourly, 0.96f, 1.04f, MathHelper.TwoPi / 5f);
        bool dialogueActive = _activationPlaying || _active != null || Pending.Count > 0;
        bool messengerEngaged = _iconHovered || _expanded || _recordPanelMode != RecordPanelMode.None ||
            _iconPressActive || _storyPanelActive;
        float idleOpacity = Main.playerInventory || messengerEngaged ? 1f : 0.34f;
        Color iconColor = dialogueActive
            ? Color.White
            : new Color(205, 198, 220) * idleOpacity;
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
            Matrix.CreateScale(GetUiScale()));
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
            if (_iconDragging)
            {
                Color dragColor = new Color(205, 184, 247) * 0.95f;
                Texture2D pixel = TextureAssets.MagicPixel.Value;
                spriteBatch.Draw(pixel, new Rectangle(iconBounds.X - 2, iconBounds.Y - 2, iconBounds.Width + 4, 1), dragColor);
                spriteBatch.Draw(pixel, new Rectangle(iconBounds.X - 2, iconBounds.Bottom + 1, iconBounds.Width + 4, 1), dragColor);
                spriteBatch.Draw(pixel, new Rectangle(iconBounds.X - 2, iconBounds.Y - 2, 1, iconBounds.Height + 4), dragColor);
                spriteBatch.Draw(pixel, new Rectangle(iconBounds.Right + 1, iconBounds.Y - 2, 1, iconBounds.Height + 4), dragColor);
            }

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
                if (_functionPanelDragging)
                {
                    Color dragColor = new Color(205, 184, 247) * 0.95f;
                    Texture2D pixel = TextureAssets.MagicPixel.Value;
                    spriteBatch.Draw(pixel, new Rectangle(recordBounds.X - 1, recordBounds.Y - 1, recordBounds.Width + 2, 1), dragColor);
                    spriteBatch.Draw(pixel, new Rectangle(recordBounds.X - 1, recordBounds.Bottom, recordBounds.Width + 2, 1), dragColor);
                    spriteBatch.Draw(pixel, new Rectangle(recordBounds.X - 1, recordBounds.Y - 1, 1, recordBounds.Height + 2), dragColor);
                    spriteBatch.Draw(pixel, new Rectangle(recordBounds.Right, recordBounds.Y - 1, 1, recordBounds.Height + 2), dragColor);
                }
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
            Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().AddChatEntry(
                _active.Id, GloomMessengerChatSpeaker.UnknownGloomMessenger, _active.Body);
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

        GloomMessengerUILayout layout = CalculateLayout(iconTexture);
        Rectangle iconBounds = layout.IconBounds;
        Rectangle visualPanelBounds = GetPanelVisualBounds(layout.DialogueBounds, iconBounds, out _);
        Rectangle recordBounds = GetRecordPanelVisualBounds(layout.FunctionBounds, out _);
        Vector2 screenMouse = GetUiMousePosition();
        Rectangle iconInteractionBounds = iconBounds;
        iconInteractionBounds.Inflate(6, 4);
        bool iconHovered = iconInteractionBounds.Contains(screenMouse.ToPoint());
        _iconHovered = iconHovered;
        bool panelHovered = _openProgress > 0.25f && visualPanelBounds.Contains(screenMouse.ToPoint());
        bool recordHovered = _recordPanelMode != RecordPanelMode.None &&
            _recordPanelProgress > 0.25f && recordBounds.Contains(screenMouse.ToPoint());
        _hoveredStoryOption = GetHoveredStoryOption(
            screenMouse, visualPanelBounds, _activeDialogueFrame ?? _dialogueFrame1);
        bool functionHeaderHovered = recordHovered && GetRecordHeaderBounds(recordBounds).Contains(screenMouse.ToPoint());
        if (iconHovered || panelHovered || recordHovered || _iconPressActive || _iconDragging || _functionPanelDragging || functionHeaderHovered)
            Main.LocalPlayer.mouseInterface = true;

        if (HandleIconDrag(iconHovered, leftDown, leftPressed, leftReleased, screenMouse))
            return;

        if (HandleFunctionPanelDrag(recordHovered, recordBounds, leftDown, leftPressed, leftReleased, screenMouse))
            return;

        if (_storySession != null)
        {
            ResetIconPress();
            if (leftPressed && _hoveredStoryOption >= 0)
                SelectStoryOption(_hoveredStoryOption);
            return;
        }

        if (recordHovered)
        {
            PlayerInput.LockVanillaMouseScroll("Luxcinder: Gloom Messenger function UI");
            if (_recordPanelVisualMode == RecordPanelMode.Construction)
            {
                Rectangle constructionViewport = GetRecordViewport(recordBounds);
                GloomMessengerConstructionPanel.HandleScroll(constructionViewport);
                if (leftPressed && GloomMessengerConstructionPanel.HandleLeftClick(screenMouse, constructionViewport))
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
                if (_recordPanelMode != RecordPanelMode.None)
                {
                    _recordPanelMode = RecordPanelMode.None;
                    SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.5f });
                    return;
                }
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
        bool shouldClose = _recordPanelMode != RecordPanelMode.None;
        if (shouldClose)
        {
            _recordPanelMode = RecordPanelMode.None;
            _recordScroll = 0f;
            _scrollToRecordEnd = false;
        }
        else
        {
            _recordPanelMode = mode;
            _recordPanelVisualMode = mode;
            _recordScroll = 0f;
            _scrollToRecordEnd = mode == RecordPanelMode.Memories;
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
        if (_recordPanelMode == RecordPanelMode.Construction)
        {
            _recordPanelMode = RecordPanelMode.None;
            _recordScroll = 0f;
            _scrollToRecordEnd = false;
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.5f });
            return;
        }
        _recordPanelMode = RecordPanelMode.Construction;
        _recordPanelVisualMode = RecordPanelMode.Construction;
        if (!_recordHeightInitialized)
        {
            _recordPanelHeight = Math.Min(190f, RecordPanelHeight);
            _recordPanelHeightVelocity = 0f;
            _recordHeightInitialized = true;
        }
        Collapse();
        GloomMessengerConstructionPanel.Open();
    }

    private static bool HandleIconDrag(bool iconHovered, bool leftDown, bool leftPressed, bool leftReleased, Vector2 screenMouse)
    {
        LuxcinderClientConfig config = LuxcinderClientConfig.Instance;
        if (config == null || !config.GuideEnableDrag)
        {
            if (_iconDragging)
                _iconDragging = false;
            return false;
        }

        if (leftPressed && iconHovered && !_iconPressActive && !_functionPanelDragging)
        {
            _iconDragging = true;
            _dragStartMouse = screenMouse;
            _dragStartOffsetRight = config.GuideOffsetRightPixels;
            _dragStartOffsetUp = config.GloomMessengerOffsetUpPixels;
            _dragMoved = false;
        }

        if (!_iconDragging)
            return false;

        if (leftDown)
        {
            Vector2 delta = screenMouse - _dragStartMouse;
            if (Math.Abs(delta.X) > 4f || Math.Abs(delta.Y) > 4f)
                _dragMoved = true;

            if (_dragMoved)
            {
                config.GuideOffsetRightPixels = MathHelper.Clamp(_dragStartOffsetRight + delta.X, -1000f, 1000f);
                config.GloomMessengerOffsetUpPixels = MathHelper.Clamp(_dragStartOffsetUp - delta.Y, -1000f, 1000f);
            }
            return true;
        }

        bool wasMoved = _dragMoved;
        _iconDragging = false;
        _dragMoved = false;
        if (wasMoved)
        {
            try
            {
                System.Reflection.MethodInfo save = typeof(Terraria.ModLoader.Config.ConfigManager)
                    .GetMethod("Save", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                save?.Invoke(null, new object[] { config });
            }
            catch { }
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.5f });
            ResetIconPress();
            return true;
        }
        return false;
    }

    private static Rectangle GetRecordHeaderBounds(Rectangle recordBounds) => new(
        recordBounds.X, recordBounds.Y, recordBounds.Width, (int)RecordHeaderHeight);

    private static bool HandleFunctionPanelDrag(bool recordHovered, Rectangle recordBounds, bool leftDown, bool leftPressed, bool leftReleased, Vector2 screenMouse)
    {
        LuxcinderClientConfig config = LuxcinderClientConfig.Instance;
        if (config == null || !config.GuideEnableDrag || !recordHovered || _recordPanelMode == RecordPanelMode.None)
        {
            if (_functionPanelDragging && leftReleased)
            {
                _functionPanelDragging = false;
                _functionDragMoved = false;
            }
            return false;
        }

        Rectangle headerBounds = GetRecordHeaderBounds(recordBounds);
        bool headerHovered = headerBounds.Contains(screenMouse.ToPoint());

        if (leftPressed && headerHovered && !_iconDragging)
        {
            _functionPanelDragging = true;
            _functionDragStartMouse = screenMouse;
            _functionDragStartOffset = new Vector2(config.GuideFunctionOffsetX, config.GuideFunctionOffsetY);
            _functionDragMoved = false;
        }

        if (!_functionPanelDragging)
            return false;

        if (leftDown)
        {
            Vector2 delta = screenMouse - _functionDragStartMouse;
            if (Math.Abs(delta.X) > 4f || Math.Abs(delta.Y) > 4f)
                _functionDragMoved = true;

            if (_functionDragMoved)
            {
                config.GuideFunctionOffsetX = MathHelper.Clamp(_functionDragStartOffset.X + delta.X, -1000f, 1000f);
                config.GuideFunctionOffsetY = MathHelper.Clamp(_functionDragStartOffset.Y + delta.Y, -1000f, 1000f);
            }
            return true;
        }

        bool wasMoved = _functionDragMoved;
        _functionPanelDragging = false;
        _functionDragMoved = false;
        if (wasMoved)
        {
            try
            {
                System.Reflection.MethodInfo save = typeof(Terraria.ModLoader.Config.ConfigManager)
                    .GetMethod("Save", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                save?.Invoke(null, new object[] { config });
            }
            catch { }
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.5f });
            return true;
        }
        return false;
    }

    private static void ResetIconPress()
    {
        _iconPressActive = false;
        _constructionTriggered = false;
        _fateThresholdReached = false;
        _iconPressDuration = 0f;
        _iconDragging = false;
        _dragMoved = false;
        _functionPanelDragging = false;
        _functionDragMoved = false;
    }

    private static void Collapse()
    {
        _expanded = false;
        _active = null;
        _nextMessageDelay = MessageGapSeconds;
    }

    private static void Present(GloomMessengerMessage message)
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

    internal static bool TryGetMissionPopupBounds(out Rectangle bounds)
    {
        bounds = default;
        if (Main.gameMenu || Main.LocalPlayer == null || _icon?.Value == null ||
            !Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().IsGloomMessengerRevived ||
            _lastMessage?.Id.StartsWith("mission.", StringComparison.Ordinal) != true ||
            !_expanded && _openProgress <= 0.01f || !AreDialogueFramesReady())
            return false;

        // Use the resting bounds through both transitions so another UI can yield without following the fade.
        Rectangle panel = CalculateLayoutFixed(_icon.Value).DialogueBounds;
        float scale = GetUiScale();
        bounds = new Rectangle((int)MathF.Round(panel.X * scale), (int)MathF.Round(panel.Y * scale),
            (int)MathF.Round(panel.Width * scale), (int)MathF.Round(panel.Height * scale));
        return true;
    }

    private static void SelectRandomDialogueFrame()
    {
        _activeDialogueFrame = Main.rand.NextBool() ? _dialogueFrame1 : _dialogueFrame2;
    }

    private static void BeginStoryDialogue(GloomMessengerStoryDialogue dialogue)
    {
        if (dialogue == null)
            return;

        _recordPanelMode = RecordPanelMode.None;
        _storySession = new GloomMessengerStoryDialogueSession(dialogue);
        _storyPanelActive = true;
        _storyOptionsProgress = 0f;
        _hoveredStoryOption = -1;
        _storyOptionHoverProgress = new float[dialogue.Options.Count];
        Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().AddChatEntry(
            dialogue.Id, GloomMessengerChatSpeaker.UnknownGloomMessenger, dialogue.OpeningText);
        Present(new GloomMessengerMessage(dialogue.Id + ".opening", string.Empty, dialogue.OpeningText, recordInChat: false));
    }

    private static void SelectStoryOption(int index)
    {
        if (!Main.playerInventory)
            return;

        GloomMessengerStoryOption option = _storySession?.SelectOption(index);
        if (option == null)
            return;

        GloomMessengerPlayer messengerPlayer = Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>();
        messengerPlayer.AddChatEntry(_storySession.Dialogue.Id, GloomMessengerChatSpeaker.Player, option.PlayerText);
        messengerPlayer.AddChatEntry(_storySession.Dialogue.Id, GloomMessengerChatSpeaker.UnknownGloomMessenger, option.MessengerReply);
        PlayerOptionSpeechPopupSystem.Show(Main.LocalPlayer, option.PlayerText);
        SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.55f });
        _storyOptionsProgress = 0f;
        _hoveredStoryOption = -1;
        Array.Clear(_storyOptionHoverProgress, 0, _storyOptionHoverProgress.Length);
        Present(new GloomMessengerMessage(_storySession.Dialogue.Id + ".reply", string.Empty,
            option.MessengerReply, recordInChat: false));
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
        bool optionsVisible = Main.playerInventory && _storySession?.IsAwaitingChoice == true && _active != null &&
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
        if (!Main.playerInventory || _storySession?.IsAwaitingChoice != true || _storyOptionsProgress < 0.65f ||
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

    private static GloomMessengerUILayout CalculateLayout(Texture2D iconTexture)
    {
        Texture2D hoverTexture = _hoverIcon?.Value;
        Vector2 iconSize = new(
            Math.Max(iconTexture.Width, hoverTexture?.Width ?? 0) * IconScale,
            Math.Max(iconTexture.Height, hoverTexture?.Height ?? 0) * IconScale);
        float desiredHeight = _recordHeightInitialized ? _recordPanelHeight : RecordPanelHeight;
        desiredHeight = MathHelper.Clamp(desiredHeight, 190f, RecordPanelHeight + 12f);
        LuxcinderClientConfig config = LuxcinderClientConfig.Instance;
        Vector2 functionOffset = new(config.GuideFunctionOffsetX, config.GuideFunctionOffsetY);
        return GloomMessengerUILayoutCalculator.Calculate(
            GetUiScreenWidth(),
            GetUiScreenHeight(),
            iconSize,
            _storyPanelActive,
            _recordPanelVisualMode == RecordPanelMode.Construction,
            desiredHeight,
            config.GloomMessengerOffsetUpPixels,
            config.GuideOffsetRightPixels,
            functionOffset);
    }

    private static GloomMessengerUILayout CalculateLayoutFixed(Texture2D iconTexture)
    {
        Texture2D hoverTexture = _hoverIcon?.Value;
        Vector2 iconSize = new(
            Math.Max(iconTexture.Width, hoverTexture?.Width ?? 0) * IconScale,
            Math.Max(iconTexture.Height, hoverTexture?.Height ?? 0) * IconScale);
        float desiredHeight = _recordHeightInitialized ? _recordPanelHeight : RecordPanelHeight;
        desiredHeight = MathHelper.Clamp(desiredHeight, 190f, RecordPanelHeight + 12f);
        LuxcinderClientConfig config = LuxcinderClientConfig.Instance;
        Vector2 functionOffset = new(config.GuideFunctionOffsetX, config.GuideFunctionOffsetY);
        return GloomMessengerUILayoutCalculator.Calculate(
            GetUiScreenWidth(),
            GetUiScreenHeight(),
            iconSize,
            _storyPanelActive,
            _recordPanelVisualMode == RecordPanelMode.Construction,
            desiredHeight,
            config.GloomMessengerOffsetUpPixels,
            config.GuideOffsetRightPixels,
            functionOffset);
    }

    private static float GetUiScale()
    {
        // GloomMessenger uses a 1920x1080 logical canvas. Scale it with the
        // actual render target so its physical size remains stable on 2K/4K.
        float resolutionScale = Main.screenWidth / 1920f;
        return Math.Max(0.01f, resolutionScale * LuxcinderClientConfig.Instance.LuxUiScale);
    }

    private static int GetUiScreenWidth() => Math.Max(1, (int)MathF.Round(Main.screenWidth / GetUiScale()));

    private static int GetUiScreenHeight() => Math.Max(1, (int)MathF.Round(Main.screenHeight / GetUiScale()));

    private static Vector2 GetUiMousePosition() => new(Main.mouseX / GetUiScale(), Main.mouseY / GetUiScale());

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

    private static void DrawPanel(SpriteBatch spriteBatch, Rectangle bounds, GloomMessengerMessage message, float opacity)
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
        string speaker = Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Name");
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
            RecordPanelMode.Construction => GloomMessengerConstructionPanel.Count,
            RecordPanelMode.FatePerception => GetRecordedMissions().Count,
            _ => Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().ChatHistory.Count,
        };
        string titleKey = _recordPanelVisualMode switch
        {
            RecordPanelMode.Construction => "Mods.Luxcinder.GloomMessenger.Construction.Title",
            RecordPanelMode.FatePerception => "Mods.Luxcinder.GloomMessenger.Records.FatePerceptionTitle",
            _ => "Mods.Luxcinder.GloomMessenger.Records.MemoriesTitle",
        };
        string title = Language.GetTextValue(titleKey);
        string countText = Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Records.Count", count);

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
            GloomMessengerConstructionPanel.Draw(spriteBatch, viewport, font, opacity, mouse);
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
        IReadOnlyList<GloomMessengerChatEntry> entries = Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().ChatHistory;
        if (entries.Count == 0)
        {
            DrawRecordEmpty(spriteBatch, viewport, font, opacity,
                "Mods.Luxcinder.GloomMessenger.Records.MemoriesEmpty");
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
            GloomMessengerChatEntry entry = entries[entryIndex];
            IReadOnlyList<string> lines = ChatLayoutLines[entryIndex];
            float entryHeight = lines.Count * ChatLineHeight + ChatEntrySpacing;
            if (y + entryHeight >= viewport.Top && y <= viewport.Bottom)
            {
                float reveal = UIStaggerAnimation.GetItemProgress(
                    _recordPanelProgress, Math.Min(visibleIndex, 6), 7, 0.045f);
                float entryOpacity = opacity * reveal;
                float x = viewport.X + 4f + (1f - reveal) * 10f;
                Color textColor = entry.Speaker == GloomMessengerChatSpeaker.Player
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
                "Mods.Luxcinder.GloomMessenger.Records.FatePerceptionEmpty");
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
                Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().ChatHistory, viewport.Width);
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
        IReadOnlyList<GloomMessengerChatEntry> entries, float width)
    {
        int layoutWidth = Math.Max(1, (int)MathF.Round(width));
        string culture = Language.ActiveCulture.Name;
        int signature = ComputeChatLayoutSignature(entries);
        if (_chatLayoutSignature == signature && _chatLayoutWidth == layoutWidth &&
            string.Equals(_chatLayoutCulture, culture, StringComparison.Ordinal))
            return _chatLayoutContentHeight;

        ChatLayoutLines.Clear();
        _chatLayoutContentHeight = 0f;
        string separator = Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Chat.SpeakerSeparator");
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

    private static int ComputeChatLayoutSignature(IReadOnlyList<GloomMessengerChatEntry> entries)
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
        "Mods.Luxcinder.GloomMessenger.Records.Status." + status);

    private static Color GetMissionStatusColor(MissionStatus status) => status switch
    {
        MissionStatus.CanComplete => new Color(173, 226, 174),
        MissionStatus.Completed => new Color(157, 153, 168),
        _ => new Color(217, 205, 236),
    };

    private static void DrawDialogueFrame(SpriteBatch spriteBatch, Rectangle bounds, Color color,
        DialogueFrameStyle style)
    {
        UIStretchBoxEffect.Draw(spriteBatch, style.Texture.Value, bounds, color, 2, style.AssetScale);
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
        _iconDragging = false;
        _dragMoved = false;
        _dragStartMouse = default;
        _functionPanelDragging = false;
        _functionDragMoved = false;
        _functionDragStartMouse = default;
        _functionDragStartOffset = default;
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
        GloomMessengerConstructionPanel.Reset();
        IconInteraction.Reset();
    }
}
