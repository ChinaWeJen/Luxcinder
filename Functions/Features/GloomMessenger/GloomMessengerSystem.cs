using Luxcinder.Configs;
using Luxcinder.Content.MainDialogueSystem.UI;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.Features.GloomMessenger.Story;
using Luxcinder.Functions.Features.GloomMessenger.UI;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Runtime;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Functions.Features.GloomMessenger;

internal sealed partial class GloomMessengerSystem : ModSystem
{
    private const string AssetRoot = "Luxcinder/Assets/Textures/UI/GloomMessenger";
    private const string IconPath = AssetRoot + "/FruitlessFlower";
    private const string HoverIconPath = AssetRoot + "/FruitlessFlower2";
    private const string ActivationIconPath = AssetRoot + "/FruitlessFlower3";
    private const int PanelContentInset = 54;
    private const int PanelContentTop = 20;
    private const int PanelContentBottom = 26;
    private const int ActivationFrameWidth = 86;
    private const int ActivationFrameHeight = 88;
    private const int ActivationFrameCount = 26;
    private const float ActivationTicksPerFrame = 4.8f;
    private const float IconScale = 1.2f;
    private const float StoryReplyHoldSeconds = 2f;
    private const float StoryOptionTop = 88f;
    private const float StoryOptionHeight = 28f;
    private const float StoryOptionSpacing = 6f;

    private const float PanelSlidePixels = 18f;
    private const float PanelOpenResponse = 12f;
    private const float PanelCloseResponse = 20f;
    private const float HighlightDuration = 0.8f;
    private const float HoldSeconds = 9f;
    private const float MessageGapSeconds = 0.3f;
    private const float TypeCharactersPerSecond = 34f;

    private static readonly Queue<GloomMessengerMessage> Pending = new();
    private static readonly HashSet<string> PendingIds = new(StringComparer.Ordinal);
    private static readonly GloomMessengerMenu Menu = new();
    private static readonly GloomMessengerPanelEntrance PanelEntrance = new();
    private static readonly GloomMessengerTracker Tracker = new();
    private static ModKeybind _menuKeybind;
    private static readonly SoundStyle FatePerceptionSound = new(
        "Luxcinder/Assets/Sounds/UI/GloomMessenger/QuestActivationSFX");
    private static readonly SoundStyle ConstructionSound = new(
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
    private static Asset<Texture2D> _panelFrame;
    private static GloomMessengerMessage _active;
    private static GloomMessengerMessage _lastMessage;
    private static float _holdTime;
    private static float _revealCharacters;
    private static float _openProgress;
    private static float _recordPanelProgress;
    private static float _nextMessageDelay;
    private static bool _expanded;

    private static bool _iconHovered;
    private static bool _wasMouseLeft;

    private static bool _activationPlaying;
    private static int _activationFrame;
    private static float _activationFrameTick;
    private static GloomMessengerStoryDialogueSession _storySession;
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
        _panelFrame = ModContent.Request<Texture2D>(DialogueAssetPaths.DialoguePanel, AssetRequestMode.AsyncLoad);
        Menu.Load();
        _menuKeybind = KeybindLoader.RegisterKeybind(Mod, "GloomMessengerMenu", "J");
        Main.OnPreDraw += PrepareMenuGlyphs;
        GloomMessengerConstructionPanel.Load();
    }

    public override void OnWorldUnload() => Reset();

    public override void OnModUnload()
    {
        Main.OnPreDraw -= PrepareMenuGlyphs;
        Reset();
        _icon = null;
        _hoverIcon = null;
        _activationIcon = null;
        _panelFrame = null;
        Menu.Unload();
        _menuKeybind = null;
        GloomMessengerConstructionPanel.Unload();
    }

    private static void PrepareMenuGlyphs(GameTime gameTime)
    {
        if (!Main.gameMenu && (Menu.IsVisible || PanelEntrance.IsActive) &&
            Main.spriteBatch != null && FontAssets.MouseText?.IsLoaded == true)
            Menu.PrepareGlyphMask(Main.spriteBatch, FontAssets.MouseText.Value);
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
            Menu.Reset();
            PanelEntrance.Reset();
            _wasMouseLeft = false;
            _iconHovered = false;
            return;
        }

        if (!Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().IsGloomMessengerRevived)
        {
            if (_activationPlaying || _lastMessage != null || Pending.Count > 0 ||
                _openProgress > 0f || _recordPanelMode != GloomMessengerPage.None || _recordPanelProgress > 0f || Menu.IsHeld)
                Reset();
            _wasMouseLeft = Main.mouseLeft;
            _iconHovered = false;
            return;
        }

        float dt = MathHelper.Clamp((float)gameTime.ElapsedGameTime.TotalSeconds, 0f, 0.25f);
        PanelEntrance.Update(dt);
        if (UpdateActivationAnimation())
            BeginStoryDialogue(GloomMessengerStoryDialogueCatalog.CreateIntroduction());
        _nextMessageDelay = Math.Max(0f, _nextMessageDelay - dt);
        if (!_storyPanelActive && !Menu.IsOpen && _recordPanelMode == GloomMessengerPage.None && _active == null && Pending.Count > 0 &&
            _nextMessageDelay <= 0f && _openProgress <= 0.05f)
            ActivateNext();

        HandleInput(dt);
        _tabFade = Math.Min(1f, _tabFade + dt * 11f);
        if (_recordPanelMode != GloomMessengerPage.None)
            _tabMarker = MathHelper.Lerp(_tabMarker, (int)_recordPanelMode - 1, 1f - MathF.Exp(-dt * 19f));
        _openProgress = UpdateVisibilityProgress(_openProgress, _expanded, dt);
        _recordPanelProgress = UpdateVisibilityProgress(
            _recordPanelProgress, _recordPanelMode != GloomMessengerPage.None, dt);
        UpdateStoryOptionAnimations(dt);
        IconInteraction.Update(_iconHovered || Menu.IsHeld, Menu.IsHeld || _iconDragging, dt);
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
        Texture2D iconTexture = _activationPlaying ? _activationIcon?.Value :
            _iconHovered || Menu.IsHeld ? _hoverIcon?.Value ?? stableIconTexture : stableIconTexture;
        if (stableIconTexture == null || iconTexture == null || _panelFrame?.IsLoaded != true)
            return;
        GloomMessengerUILayout layout = CalculateLayout(stableIconTexture);
        Rectangle iconBounds = layout.IconBounds;
        Vector2 screenMouse = GetUiMousePosition();
        float pulse = _activationPlaying || _active == null && Pending.Count == 0
            ? 1f
            : UIPulseEffect.Sample((float)Main.GlobalTimeWrappedHourly, 0.96f, 1.04f, MathHelper.TwoPi / 5f);
        bool dialogueActive = _activationPlaying || _active != null || Pending.Count > 0;
        bool messengerEngaged = _iconHovered || _expanded || _recordPanelMode != GloomMessengerPage.None ||
            Menu.IsVisible || _storyPanelActive;
        float idleOpacity = Main.playerInventory || messengerEngaged ? 1f : 0.34f;
        Color iconColor = dialogueActive
            ? Color.White
            : new Color(205, 198, 220) * idleOpacity;
        Rectangle? iconSource = _activationPlaying
            ? new Rectangle(_activationFrame * ActivationFrameWidth, 0, ActivationFrameWidth, ActivationFrameHeight)
            : null;
        float uiScale = GetUiScale();
        SpriteBatchX crispBatch = new(spriteBatch);
        crispBatch.Push(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullCounterClockwise,
            null,
            Matrix.CreateScale(uiScale));
        try
        {
            float interactionOffsetY = _activationPlaying ? 0f : IconInteraction.GetOffsetY();
            float interactionScale = _activationPlaying ? 1f : IconInteraction.GetScale();
            Vector2 iconPosition = new(iconBounds.Left, iconBounds.Center.Y + interactionOffsetY);
            float iconScale = IconScale * pulse * interactionScale;
            float sourceHeight = iconSource?.Height ?? iconTexture.Height;
            spriteBatch.Draw(iconTexture, iconPosition, iconSource, iconColor, 0f,
                new Vector2(0f, sourceHeight * 0.5f), iconScale, SpriteEffects.None, 0f);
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

            if (_trackedMission != null && !Menu.IsOpen && _recordPanelMode == GloomMessengerPage.None &&
                _openProgress < .08f && !Main.mapFullscreen)
                Tracker.Draw(spriteBatch, FontAssets.MouseText.Value, _panelFrame.Value, GetTrackerBounds(iconBounds), _trackedMission);

            if (_recordPanelProgress > 0.01f)
            {
                Rectangle recordBounds = GetRecordPanelVisualBounds(layout.FunctionBounds, out float recordOpacity);
                Effect shader = Menu.Shader;
                if (PanelEntrance.IsActive && shader != null)
                {
                    float time = (float)Main.GlobalTimeWrappedHourly;
                    PanelEntrance.PushPanel(crispBatch, shader, recordBounds, uiScale, time);
                    try
                    {
                        DrawRecordPanel(spriteBatch, recordBounds, recordOpacity, new Vector2(-1f),
                            PanelEntrance.TitleOpacity, PanelEntrance.ContentOpacity);
                    }
                    finally
                    {
                        crispBatch.Pop();
                    }
                    PanelEntrance.DrawFog(crispBatch, Menu, shader, recordBounds, uiScale, time);
                }
                else
                {
                    DrawRecordPanel(spriteBatch, recordBounds, recordOpacity, screenMouse, contentReveal: _tabFade);
                }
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

            if (Menu.IsVisible)
                Menu.Draw(crispBatch, CalculateMenuLayout(iconBounds), uiScale, (float)Main.GlobalTimeWrappedHourly);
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

    private static Rectangle GetTrackerBounds(Rectangle icon) =>
        GloomMessengerTracker.GetBounds(icon, GetUiScreenWidth(), GetUiScreenHeight());

    private static bool HandleTracker(Rectangle icon, Vector2 mouse, float dt, bool leftPressed, bool leftReleased)
    {
        Mission mission = _trackedMissionId == null ? null : Main.LocalPlayer.GetModPlayer<MissionPlayer>().GetMission(_trackedMissionId);
        if (mission != null && !GloomMessengerTracker.CanTrack(mission))
        {
            _trackedMissionId = null;
            mission = null;
        }
        if (mission != null)
            _trackedMission = mission;
        bool visible = mission != null && !Menu.IsOpen && _recordPanelMode == GloomMessengerPage.None &&
            _recordPanelProgress < .25f && _openProgress < .08f && !_storyPanelActive && !Main.drawingPlayerChat;
        Rectangle bounds = GetTrackerBounds(icon);
        Tracker.Update(dt, visible ? mission : null, visible, visible && bounds.Contains(mouse.ToPoint()));
        if (!visible)
        {
            Tracker.CancelPointer();
            if (mission == null && !Tracker.IsVisible)
                _trackedMission = null;
            return false;
        }
        if (!Tracker.HandlePointer(bounds, mouse, leftPressed, leftReleased, out bool open))
            return false;

        Main.LocalPlayer.mouseInterface = true;
        if (open)
        {
            OpenRecordPanel(GloomMessengerPage.FatePerception);
            _expandedMission = mission.Id;
            Rectangle viewport = GetReadingViewport(CalculateLayout(_icon.Value).FunctionBounds);
            foreach (TaskRow row in GetTaskRows(viewport.Width, out _))
            {
                if (row.Mission?.Id != mission.Id)
                    continue;
                _recordScroll = row.Top;
                break;
            }
            return true;
        }
        return leftPressed || leftReleased;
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
        SoundEngine.PlaySound(SoundID.MenuOpen with { Volume = 0.55f, Pitch = -0.08f });
    }

    internal static bool TryGetMissionPopupBounds(out Rectangle bounds)
    {
        bounds = default;
        if (Main.gameMenu || Main.LocalPlayer == null || _icon?.Value == null ||
            !Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().IsGloomMessengerRevived ||
            _lastMessage?.Id.StartsWith("mission.", StringComparison.Ordinal) != true ||
            !_expanded && _openProgress <= 0.01f || _panelFrame?.IsLoaded != true)
            return false;

        // Use the resting bounds through both transitions so another UI can yield without following the fade.
        Rectangle panel = CalculateLayout(_icon.Value).DialogueBounds;
        float scale = GetUiScale();
        bounds = new Rectangle((int)MathF.Round(panel.X * scale), (int)MathF.Round(panel.Y * scale),
            (int)MathF.Round(panel.Width * scale), (int)MathF.Round(panel.Height * scale));
        return true;
    }

    private static void BeginStoryDialogue(GloomMessengerStoryDialogue dialogue)
    {
        if (dialogue == null)
            return;

        _recordPanelMode = GloomMessengerPage.None;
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

    private static int GetHoveredStoryOption(Vector2 mouse, Rectangle panelBounds)
    {
        if (!Main.playerInventory || _storySession?.IsAwaitingChoice != true || _storyOptionsProgress < 0.65f ||
            _active == null || _revealCharacters < _active.Body.Length)
            return -1;

        for (int i = 0; i < _storySession.Dialogue.Options.Count; i++)
        {
            if (GetStoryOptionBounds(panelBounds, i).Contains(mouse.ToPoint()))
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

    private static GloomMessengerUILayout CalculateLayout(Texture2D iconTexture)
    {
        Texture2D hoverTexture = _hoverIcon?.Value;
        Vector2 iconSize = new(
            Math.Max(iconTexture.Width, hoverTexture?.Width ?? 0) * IconScale,
            Math.Max(iconTexture.Height, hoverTexture?.Height ?? 0) * IconScale);
        LuxcinderClientConfig config = LuxcinderClientConfig.Instance;
        Vector2 functionOffset = new(config.GuideFunctionOffsetX, config.GuideFunctionOffsetY);
        return GloomMessengerUILayoutCalculator.Calculate(
            GetUiScreenWidth(),
            GetUiScreenHeight(),
            iconSize,
            _storyPanelActive,
            RecordPanelHeight,
            config.GloomMessengerOffsetUpPixels,
            config.GuideOffsetRightPixels,
            functionOffset);
    }

    private static GloomMessengerMenuLayout CalculateMenuLayout(Rectangle iconBounds) =>
        new(iconBounds, GetUiScreenWidth(), GetUiScreenHeight(), Main.screenWidth < 900);

    private static float GetUiScale()
    {
        // GloomMessenger uses a 1920x1080 logical canvas. Scale it with the
        // actual render target so its physical size remains stable on 2K/4K.
        float resolutionScale = Math.Max(.68f, Main.screenWidth / 1920f);
        float verticalLimit = Main.screenHeight / 420f;
        return Math.Max(.01f, Math.Min(verticalLimit, resolutionScale * LuxcinderClientConfig.Instance.LuxUiScale));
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

    private static void DrawPanel(SpriteBatch spriteBatch, Rectangle bounds, GloomMessengerMessage message, float opacity)
    {
        DrawPanelFrame(spriteBatch, _panelFrame.Value, bounds, Color.White * opacity);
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
        int inset = GetPanelContentInset(bounds);
        float left = bounds.X + inset;
        float top = bounds.Y + PanelContentTop;
        float textWidth = bounds.Width - inset * 2;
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

        DrawStoryOptions(spriteBatch, bounds, font, textAlpha);
    }

    private static void DrawStoryOptions(SpriteBatch spriteBatch, Rectangle panelBounds,
        DynamicSpriteFont font, float opacity)
    {
        if (_storySession?.IsAwaitingChoice != true || _storyOptionsProgress <= 0.01f)
            return;

        float optionsOpacity = opacity * UIEasing.SmootherStep(_storyOptionsProgress);
        for (int i = 0; i < _storySession.Dialogue.Options.Count; i++)
        {
            Rectangle bounds = GetStoryOptionBounds(panelBounds, i);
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

    private static Rectangle GetStoryOptionBounds(Rectangle panelBounds, int index)
    {
        int inset = GetPanelContentInset(panelBounds);
        int left = panelBounds.X + inset;
        int top = (int)(panelBounds.Y + StoryOptionTop + index * (StoryOptionHeight + StoryOptionSpacing));
        int width = panelBounds.Width - inset * 2;
        return new Rectangle(left, top, width, (int)StoryOptionHeight);
    }

    private static int GetPanelContentInset(Rectangle bounds) => Math.Min(PanelContentInset, bounds.Width / 8);

    private static void DrawPanelFrame(SpriteBatch batch, Texture2D frame, Rectangle bounds, Color color) =>
        UIStretchBoxEffect.Draw(batch, frame, bounds, color, assetScale: GloomMessengerUILayoutCalculator.FrameScale);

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
                ? remaining.Substring(take).TrimStart(' ', '\t')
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
        _lastMessage = null;
        _holdTime = 0f;
        _revealCharacters = 0f;
        _openProgress = 0f;
        _recordPanelProgress = 0f;
        _nextMessageDelay = 0f;
        _expanded = false;
        _recordPanelMode = GloomMessengerPage.None;
        _recordPanelVisualMode = GloomMessengerPage.None;
        _recordScroll = 0f;
        Array.Clear(PageScroll);
        _lastPage = GloomMessengerPage.None;
        _visitedMemories = false;
        _tabFade = 1f;
        _tabMarker = 0f;
        _pressedMenuChoice = -1;
        _keyboardChoice = -1;
        _scrollGrab = null;
        _completedExpanded = false;
        _expandedMission = null;
        _trackedMissionId = null;
        _trackedMission = null;
        Tracker.Reset();
        _iconHovered = false;
        _wasMouseLeft = false;
        Menu.Reset();
        PanelEntrance.Reset();
        _menuGesture = default;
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
