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
using Microsoft.Xna.Framework.Input;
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
    private const float RecordPanelHeight = 384f;
    private const int RecordHeaderHeight = 84;
    private const float ChatLineHeight = 19f;
    private const float ChatEntrySpacing = 8f;
    private const float TaskRowHeight = 72f;
    private const int TaskGroupHeight = 26;
    private const float RecordScrollStep = 48f;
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
    private static GloomMessengerPage _recordPanelMode;
    private static GloomMessengerPage _recordPanelVisualMode;
    private static float _recordScroll;
    private static readonly float[] PageScroll = new float[GloomMessengerMenuLayout.Count + 1];
    private static GloomMessengerPage _lastPage;
    private static bool _visitedMemories;
    private static float _tabFade = 1f;
    private static float _tabMarker;
    private static int _pressedMenuChoice = -1;
    private static int _keyboardChoice = -1;
    private static Vector2 _lastMenuMouse;
    private static float? _scrollGrab;
    private static bool _completedExpanded;
    private static string _expandedMission;
    private static string _trackedMissionId;
    private static Mission _trackedMission;
    private static bool _iconHovered;
    private static bool _wasMouseLeft;
    private static bool _menuLeftIcon;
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

    private static void HandleInput(float dt)
    {
        bool leftDown = Main.mouseLeft;
        bool leftPressed = leftDown && !_wasMouseLeft;
        bool leftReleased = !leftDown && _wasMouseLeft;
        bool escapePressed = Main.keyState.IsKeyDown(Keys.Escape) && Main.oldKeyState.IsKeyUp(Keys.Escape);
        _wasMouseLeft = leftDown;

        if (_activationPlaying || !Main.hasFocus || Main.mapFullscreen || Main.blockInput)
        {
            _iconHovered = false;
            Menu.Reset();
            PanelEntrance.Reset();
            _iconDragging = false;
            _functionPanelDragging = false;
            _pressedMenuChoice = -1;
            _keyboardChoice = -1;
            _scrollGrab = null;
            Tracker.Reset();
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
        bool recordHovered = _recordPanelMode != GloomMessengerPage.None &&
            _recordPanelProgress > 0.25f && recordBounds.Contains(screenMouse.ToPoint());
        if (recordHovered && !PanelEntrance.IsActive && GetCloseBounds(recordBounds).Contains(screenMouse.ToPoint()))
            Main.instance.MouseText(Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Records.Close"));
        _hoveredStoryOption = GetHoveredStoryOption(screenMouse, visualPanelBounds);
        if (iconHovered || panelHovered || recordHovered || Menu.IsOpen || _iconDragging || _functionPanelDragging || _scrollGrab.HasValue)
            Main.LocalPlayer.mouseInterface = true;

        GloomMessengerMenuLayout menuLayout = CalculateMenuLayout(iconBounds);
        if (HandleTracker(iconBounds, screenMouse, dt, leftPressed, leftReleased))
            return;

        if (HandleMenuKeyboard(menuLayout, screenMouse))
        {
            Menu.Update(dt, menuLayout, screenMouse, _keyboardChoice);
            return;
        }

        bool movingIcon = Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift);
        if (escapePressed && Menu.IsOpen)
        {
            Menu.Cancel();
            _pressedMenuChoice = -1;
            _keyboardChoice = -1;
            Menu.Update(dt, menuLayout, screenMouse);
            return;
        }

        if (iconHovered && Main.mouseRight && Main.mouseRightRelease && _storySession == null &&
            _lastPage != GloomMessengerPage.None && !Menu.IsHeld)
        {
            Menu.Cancel();
            if (_recordPanelMode == _lastPage)
                CloseRecordPanel();
            else
                OpenRecordPanel(_lastPage);
            return;
        }

        if (Menu.IsOpen && !Menu.IsHeld)
        {
            int choice = Menu.HitTest(menuLayout, screenMouse);
            if (leftPressed || Vector2.DistanceSquared(_lastMenuMouse, screenMouse) >= 4f)
            {
                _keyboardChoice = -1;
                _lastMenuMouse = screenMouse;
            }
            if (leftPressed)
            {
                _pressedMenuChoice = choice;
                if (iconHovered || choice < 0)
                    Menu.Cancel();
            }
            else if (leftReleased)
            {
                if (choice >= 0 && choice == _pressedMenuChoice)
                {
                    GloomMessengerSelection selection = Menu.Release(menuLayout, screenMouse);
                    OpenRecordPanel(selection.Page, selection);
                }
                _pressedMenuChoice = -1;
            }
            int previousHover = Menu.HoveredOption;
            Menu.Update(dt, menuLayout, screenMouse, _keyboardChoice);
            if (Menu.HoveredOption >= 0 && Menu.HoveredOption != previousHover)
                PlayFocusSound();
            return;
        }

        if (leftPressed && iconHovered && !movingIcon && _storySession == null && !_functionPanelDragging && !_scrollGrab.HasValue)
        {
            Menu.Begin();
            _keyboardChoice = -1;
            _menuLeftIcon = false;
        }

        if (Menu.IsHeld)
        {
            _menuLeftIcon |= !iconHovered;
            PlayerInput.LockVanillaMouseScroll("Luxcinder: Gloom Messenger menu");
            if (leftReleased)
            {
                GloomMessengerSelection selection = Menu.Release(menuLayout, screenMouse, !_menuLeftIcon && iconHovered);
                if (selection.Page != GloomMessengerPage.None)
                    OpenRecordPanel(selection.Page, selection);
            }

            int previousHover = Menu.HoveredOption;
            Menu.Update(dt, menuLayout, screenMouse);
            if (Menu.IsHeld && Menu.HoveredOption >= 0 && Menu.HoveredOption != previousHover)
                PlayFocusSound();
            return;
        }

        Menu.Update(dt, menuLayout, screenMouse);
        if (escapePressed && _recordPanelMode != GloomMessengerPage.None && _storySession == null)
        {
            CloseRecordPanel();
            return;
        }
        if (recordHovered && leftPressed && !PanelEntrance.IsActive && HandleRecordHeader(recordBounds, screenMouse))
            return;

        if (HandleIconDrag(iconHovered, movingIcon, leftDown, leftPressed, leftReleased, screenMouse))
            return;

        if (HandleFunctionPanelDrag(recordHovered && !PanelEntrance.IsActive, recordBounds, leftDown, leftPressed, screenMouse))
            return;

        if (_storySession != null)
        {
            if (leftPressed && _hoveredStoryOption >= 0)
                SelectStoryOption(_hoveredStoryOption);
            return;
        }

        if (!PanelEntrance.IsActive && _recordPanelMode is GloomMessengerPage.Memories or GloomMessengerPage.FatePerception &&
            HandleRecordNavigation(recordBounds, screenMouse, leftDown, leftPressed))
            return;

        if (recordHovered)
        {
            PlayerInput.LockVanillaMouseScroll("Luxcinder: Gloom Messenger function UI");
            if (PanelEntrance.IsActive)
                return;

            if (_recordPanelVisualMode == GloomMessengerPage.Construction)
            {
                Rectangle constructionViewport = GetRecordViewport(recordBounds);
                float uiScale = GetUiScale();
                GloomMessengerConstructionPanel.HandleScroll(constructionViewport, screenMouse, uiScale);
                if (leftPressed && GloomMessengerConstructionPanel.HandleLeftClick(screenMouse, constructionViewport, uiScale))
                    return;
            }
            else
            {
                HandleRecordScroll(recordBounds);
            }
        }

        if (leftPressed && panelHovered)
            Collapse();
    }

    private static bool HandleMenuKeyboard(GloomMessengerMenuLayout layout, Vector2 mouse)
    {
        if (_storySession != null || Menu.IsHeld || _iconDragging || _functionPanelDragging ||
            Main.drawingPlayerChat || Main.editChest || Main.editSign)
            return false;

        if (_menuKeybind?.JustPressed == true)
        {
            if (Menu.IsOpen)
            {
                Menu.Cancel();
                _keyboardChoice = -1;
            }
            else if (_recordPanelMode != GloomMessengerPage.None)
                CloseRecordPanel();
            else
            {
                Menu.Begin(held: false);
                _keyboardChoice = _lastPage == GloomMessengerPage.None ? 0 : (int)_lastPage - 1;
                _lastMenuMouse = mouse;
            }
            return true;
        }
        if (!Menu.IsOpen)
            return false;

        int step = KeyPressed(Keys.Up) ? -1 : KeyPressed(Keys.Down) ? 1 : 0;
        if (step != 0)
        {
            int current = _keyboardChoice >= 0 ? _keyboardChoice : Menu.HoveredOption;
            _keyboardChoice = current < 0 ? 0 : layout.NextVertical(current, step);
            _lastMenuMouse = mouse;
            PlayFocusSound();
            return true;
        }
        if (KeyPressed(Keys.Right) && _keyboardChoice >= 0 && Menu.IsVisible)
        {
            GloomMessengerSelection selection = Menu.Select(layout, _keyboardChoice);
            _keyboardChoice = -1;
            OpenRecordPanel(selection.Page, selection);
            return true;
        }
        return false;
    }

    private static bool KeyPressed(Keys key) => Main.keyState.IsKeyDown(key) && Main.oldKeyState.IsKeyUp(key);

    private static void PlayFocusSound() => SoundEngine.PlaySound(SoundID.MenuTick with { Volume = .23f, Pitch = -.12f });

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

    internal static void CloseRecordPanel()
    {
        if (_recordPanelMode == GloomMessengerPage.None)
            return;

        PageScroll[(int)_recordPanelMode] = _recordScroll;
        _recordPanelMode = GloomMessengerPage.None;
        PanelEntrance.Reset();
        _scrollGrab = null;
        _functionPanelDragging = false;
        _scrollToRecordEnd = false;
        SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.5f });
    }

    private static void OpenRecordPanel(GloomMessengerPage page, GloomMessengerSelection selection = default)
    {
        if (_recordPanelMode == page)
            return;

        bool switching = _recordPanelMode != GloomMessengerPage.None;
        if (switching)
            PageScroll[(int)_recordPanelMode] = _recordScroll;
        PanelEntrance.Reset();
        _recordPanelMode = page;
        _recordPanelVisualMode = page;
        _lastPage = page;
        if (!switching)
            _tabMarker = (int)page - 1;
        _recordScroll = PageScroll[(int)page];
        _scrollGrab = null;
        _scrollToRecordEnd = page == GloomMessengerPage.Memories && !_visitedMemories;
        _tabFade = switching && selection.Page == GloomMessengerPage.None ? 0f : 1f;
        if (selection.Page != GloomMessengerPage.None && Menu.Shader != null)
        {
            _recordPanelProgress = 1f;
            PanelEntrance.Start(selection);
        }
        Collapse();
        if (page == GloomMessengerPage.Construction)
            GloomMessengerConstructionPanel.Open();

        SoundEngine.PlaySound(page switch
        {
            GloomMessengerPage.FatePerception => FatePerceptionSound,
            GloomMessengerPage.Construction => ConstructionSound,
            _ => SoundID.MenuTick with { Volume = 0.5f },
        });
    }

    private static bool HandleIconDrag(bool iconHovered, bool movingIcon, bool leftDown, bool leftPressed,
        bool leftReleased, Vector2 screenMouse)
    {
        LuxcinderClientConfig config = LuxcinderClientConfig.Instance;
        if (config == null || !config.GuideEnableDrag)
        {
            if (_iconDragging)
                _iconDragging = false;
            return false;
        }

        if (leftPressed && iconHovered && movingIcon && !_functionPanelDragging)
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
            return true;
        }
        return leftReleased;
    }

    private static Rectangle GetRecordHeaderBounds(Rectangle recordBounds) => new(
        recordBounds.X, recordBounds.Y, recordBounds.Width, 44);

    private static Rectangle GetCloseBounds(Rectangle panel) => new(panel.Right - 51, panel.Y + 14, 28, 26);

    private static Rectangle GetTabBounds(Rectangle panel, int index)
    {
        Rectangle viewport = GetRecordViewport(panel);
        int left = viewport.Left + viewport.Width * index / GloomMessengerMenuLayout.Count;
        int right = viewport.Left + viewport.Width * (index + 1) / GloomMessengerMenuLayout.Count;
        return new Rectangle(left, panel.Y + 48, Math.Max(1, right - left - 5), 28);
    }

    private static bool HandleRecordHeader(Rectangle panel, Vector2 mouse)
    {
        Point point = mouse.ToPoint();
        if (GetCloseBounds(panel).Contains(point))
        {
            CloseRecordPanel();
            return true;
        }
        for (int i = 0; i < GloomMessengerMenuLayout.Count; i++)
        {
            if (!GetTabBounds(panel, i).Contains(point))
                continue;
            OpenRecordPanel(GloomMessengerMenu.PageAt(i));
            return true;
        }
        return false;
    }

    private static bool HandleFunctionPanelDrag(bool recordHovered, Rectangle recordBounds, bool leftDown,
        bool leftPressed, Vector2 screenMouse)
    {
        LuxcinderClientConfig config = LuxcinderClientConfig.Instance;
        if (config == null || !config.GuideEnableDrag || _recordPanelMode == GloomMessengerPage.None)
        {
            _functionPanelDragging = false;
            _functionDragMoved = false;
            return false;
        }

        Rectangle headerBounds = GetRecordHeaderBounds(recordBounds);
        bool headerHovered = headerBounds.Contains(screenMouse.ToPoint());

        if (leftPressed && recordHovered && headerHovered && !_iconDragging)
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

    private static Rectangle GetRecordPanelVisualBounds(Rectangle bounds, out float opacity)
    {
        if (PanelEntrance.IsActive)
        {
            opacity = 1f;
            return bounds;
        }

        float hiddenX = bounds.X - PanelSlidePixels;
        UISlideFadeSample sample = _recordPanelMode != GloomMessengerPage.None
            ? UISlideFadeTransition.Enter(hiddenX, bounds.X, _recordPanelProgress)
            : UISlideFadeTransition.Exit(bounds.X, hiddenX, 1f - _recordPanelProgress);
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

    private static void DrawRecordPanel(SpriteBatch spriteBatch, Rectangle bounds, float opacity, Vector2 mouse,
        float titleReveal = 1f, float contentReveal = 1f)
    {
        DrawPanelFrame(spriteBatch, _panelFrame.Value, bounds, Color.White * opacity);
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Rectangle viewport = GetRecordViewport(bounds);
        int count = _recordPanelVisualMode switch
        {
            GloomMessengerPage.Construction => GloomMessengerConstructionPanel.Count,
            GloomMessengerPage.FatePerception => GetRecordedMissions().Count,
            _ => Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().ChatHistory.Count,
        };
        string countText = Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Records.Count", count);
        float titleOpacity = titleReveal * opacity;
        Vector2 countSize = font.MeasureString(countText) * 0.66f;
        float countX = Math.Min(viewport.Right, GetCloseBounds(bounds).Left - 8) - countSize.X;
        string title = FitSingleLine(font, GloomMessengerMenu.PageLabel(_recordPanelVisualMode), countX - viewport.X - 10, .9f);
        Utils.DrawBorderStringFourWay(spriteBatch, font, title,
            viewport.X, bounds.Y + PanelContentTop,
            new Color(226, 217, 255) * titleOpacity, Color.Black * (0.7f * titleOpacity), Vector2.Zero, 0.9f);
        Utils.DrawBorderStringFourWay(spriteBatch, font, countText,
            countX,
            bounds.Y + PanelContentTop + 4f,
            new Color(164, 157, 184) * titleOpacity, Color.Black * (0.65f * titleOpacity), Vector2.Zero, 0.66f);
        DrawRecordTabs(spriteBatch, font, bounds, mouse, titleOpacity);
        opacity *= contentReveal;
        if (opacity <= .002f)
            return;

        spriteBatch.Draw(TextureAssets.MagicPixel.Value,
            new Rectangle(viewport.X, viewport.Y - 8, viewport.Width, 1),
            new Color(116, 101, 137) * (0.5f * opacity));

        if (_recordPanelVisualMode == GloomMessengerPage.Construction)
        {
            GloomMessengerConstructionPanel.Draw(spriteBatch, viewport, font, opacity, mouse, GetUiScale());
            return;
        }

        Rectangle scrollViewport = GetReadingViewport(bounds);
        float maxScroll = _recordPanelVisualMode == GloomMessengerPage.FatePerception
            ? DrawTaskRecords(spriteBatch, scrollViewport, font, opacity, mouse)
            : DrawChatRecords(spriteBatch, scrollViewport, font, opacity);
        DrawRecordScrollbar(spriteBatch, scrollViewport, maxScroll, opacity);
        if (_recordPanelVisualMode == GloomMessengerPage.Memories && maxScroll - _recordScroll > .5f)
            DrawRecordButton(spriteBatch, font, GetLatestBounds(bounds),
                Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Records.Latest"), mouse, opacity, false);
        UIEdgeFadeEffect.DrawVertical(spriteBatch, scrollViewport, new Color(65, 49, 76), 12f, 0.27f * opacity);
    }

    private static void DrawRecordTabs(SpriteBatch batch, DynamicSpriteFont font, Rectangle panel, Vector2 mouse, float opacity)
    {
        DrawRecordButton(batch, font, GetCloseBounds(panel), "\u00D7", mouse, opacity, false);
        for (int i = 0; i < GloomMessengerMenuLayout.Count; i++)
        {
            GloomMessengerPage page = GloomMessengerMenu.PageAt(i);
            Rectangle bounds = GetTabBounds(panel, i);
            bool selected = _recordPanelVisualMode == page;
            DrawRecordButton(batch, font, bounds, GloomMessengerMenu.PageLabel(page), mouse, opacity, selected);
        }
        int from = Math.Clamp((int)MathF.Floor(_tabMarker), 0, GloomMessengerMenuLayout.Count - 1);
        int to = Math.Min(from + 1, GloomMessengerMenuLayout.Count - 1);
        Rectangle a = GetTabBounds(panel, from);
        Rectangle b = GetTabBounds(panel, to);
        float t = Math.Clamp(_tabMarker - from, 0f, 1f);
        int x = (int)MathF.Round(MathHelper.Lerp(a.X, b.X, t));
        int width = (int)MathF.Round(MathHelper.Lerp(a.Width, b.Width, t));
        Color accent = Color.Lerp(GloomMessengerMenu.Accent(GloomMessengerMenu.PageAt(from)),
            GloomMessengerMenu.Accent(GloomMessengerMenu.PageAt(to)), t);
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, a.Bottom - 2, width, 2), accent * opacity);
    }

    private static void DrawRecordButton(SpriteBatch batch, DynamicSpriteFont font, Rectangle bounds,
        string label, Vector2 mouse, float opacity, bool selected)
    {
        bool hovered = bounds.Contains(mouse.ToPoint());
        Color fill = hovered ? new Color(81, 66, 94) : selected ? new Color(65, 52, 78) : new Color(43, 37, 53);
        batch.Draw(TextureAssets.MagicPixel.Value, bounds, fill * (.84f * opacity));
        Vector2 size = font.MeasureString(label);
        float scale = Math.Min(.76f, Math.Max(1, bounds.Width - 8) / Math.Max(1f, size.X));
        Color text = hovered || selected ? Color.White : new Color(204, 198, 216);
        Utils.DrawBorderStringFourWay(batch, font, label, bounds.Center.X, bounds.Center.Y + 6f * scale,
            text * opacity, Color.Black * opacity, size * .5f, scale);
    }

    private static Rectangle GetReadingViewport(Rectangle panel)
    {
        Rectangle bounds = GetRecordViewport(panel);
        if (_recordPanelVisualMode == GloomMessengerPage.Memories)
            bounds.Height = Math.Max(1, bounds.Height - 30);
        return bounds;
    }

    private static Rectangle GetLatestBounds(Rectangle panel)
    {
        Rectangle bounds = GetRecordViewport(panel);
        int width = Math.Min(bounds.Width, 132);
        return new Rectangle(bounds.Right - width, bounds.Bottom - 25, width, 24);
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
            _visitedMemories = true;
        }
        _recordScroll = MathHelper.Clamp(_recordScroll, 0f, maxScroll);

        float y = viewport.Y - _recordScroll;
        int visibleIndex = 0;
        for (int entryIndex = 0; entryIndex < entries.Count; entryIndex++)
        {
            GloomMessengerChatEntry entry = entries[entryIndex];
            IReadOnlyList<string> lines = ChatLayoutLines[entryIndex];
            float groupGap = GetChatGroupGap(entries, entryIndex);
            float entryHeight = lines.Count * ChatLineHeight + ChatEntrySpacing + groupGap;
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
                    float lineY = y + groupGap + lineIndex * ChatLineHeight;
                    if (lineY < viewport.Top || lineY + ChatLineHeight > viewport.Bottom)
                        continue;
                    Utils.DrawBorderStringFourWay(spriteBatch, font, lines[lineIndex], x + (lineIndex == 0 ? 0f : 8f), lineY,
                        (lineIndex == 0 ? textColor : new Color(231, 227, 238)) * entryOpacity,
                        Color.Black * (0.62f * entryOpacity), Vector2.Zero, lineIndex == 0 ? 0.67f : 0.72f);
                }
                visibleIndex++;
            }
            y += entryHeight;
        }

        return maxScroll;
    }

    private readonly record struct TaskRow(MissionStatus Status, Mission Mission, int Top, int Height);

    private static List<TaskRow> GetTaskRows(int width, out int height)
    {
        var rows = new List<TaskRow>();
        height = 0;
        MissionStatus previous = MissionStatus.NotAccepted;
        foreach (Mission mission in GetRecordedMissions())
        {
            if (mission.Status != previous)
            {
                previous = mission.Status;
                rows.Add(new(previous, null, height, TaskGroupHeight));
                height += TaskGroupHeight;
            }
            if (mission.Status == MissionStatus.Completed && !_completedExpanded)
                continue;

            int rowHeight = (int)TaskRowHeight;
            if (_expandedMission == mission.Id)
            {
                int lines = GetTaskDescriptionLines(FontAssets.MouseText.Value, mission, width, true).Count;
                rowHeight = Math.Max(rowHeight, 44 + lines * 16);
            }
            rows.Add(new(mission.Status, mission, height, rowHeight));
            height += rowHeight;
        }
        return rows;
    }

    private static float DrawTaskRecords(SpriteBatch spriteBatch, Rectangle viewport,
        DynamicSpriteFont font, float opacity, Vector2 mouse)
    {
        List<TaskRow> rows = GetTaskRows(viewport.Width, out int height);
        if (rows.Count == 0)
            DrawRecordEmpty(spriteBatch, viewport, font, opacity, "Mods.Luxcinder.GloomMessenger.Records.FatePerceptionEmpty");

        float maxScroll = Math.Max(0f, height - viewport.Height);
        _recordScroll = MathHelper.Clamp(_recordScroll, 0f, maxScroll);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        foreach (TaskRow row in rows)
        {
            Rectangle bounds = GetTaskRowBounds(viewport, row);
            Rectangle clipped = Rectangle.Intersect(bounds, viewport);
            if (clipped.Height <= 0)
                continue;

            Mission mission = row.Mission;
            Color statusColor = GetMissionStatusColor(row.Status);
            bool hovered = clipped.Contains(mouse.ToPoint());
            if (mission == null)
            {
                string label = row.Status == MissionStatus.CanComplete
                    ? Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Records.ReadyToTurnIn")
                    : GetMissionStatusText(row.Status);
                if (row.Status == MissionStatus.Completed)
                {
                    label = (_completedExpanded ? "\u25BE " : "\u25B8 ") + label;
                    spriteBatch.Draw(pixel, clipped, new Color(69, 55, 83) * ((hovered ? .65f : .35f) * opacity));
                }
                DrawLine(label, bounds.Y + 2, statusColor, .72f);
                continue;
            }

            bool expanded = mission.Id == _expandedMission;
            bool tracked = mission.Id == _trackedMissionId;
            bool showPin = (expanded || tracked) && GloomMessengerTracker.CanTrack(mission);
            spriteBatch.Draw(pixel, clipped, new Color(82, 66, 100) * ((hovered || expanded ? .54f : .24f) * opacity));
            spriteBatch.Draw(pixel, new Rectangle(clipped.X, clipped.Y, 2, clipped.Height), statusColor * (.63f * opacity));
            DrawLine(FitSingleLine(font, (expanded ? "\u25BE " : "\u25B8 ") + (mission.Name?.Value ?? mission.Id),
                viewport.Width - (showPin ? 56 : 18), .78f), bounds.Y + 3, new Color(231, 227, 238), .78f);
            if (mission.Conditions.Count > 0 && mission.Status != MissionStatus.Completed)
                DrawLine(GloomMessengerTracker.PersonalProgressText(mission),
                    bounds.Y + 22, statusColor, .64f);

            Rectangle pin = GetTaskPinBounds(bounds);
            if (showPin && viewport.Contains(pin))
            {
                DrawRecordButton(spriteBatch, font, pin, tracked ? "\u25C6" : "\u25C7", mouse, opacity, tracked);
                if (pin.Contains(mouse.ToPoint()))
                    Main.instance.MouseText(Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Records." +
                        (tracked ? "Untrack" : "Track")));
            }
            IReadOnlyList<string> lines = GetTaskDescriptionLines(font, mission, viewport.Width, expanded);
            for (int i = 0; i < lines.Count; i++)
                DrawLine(lines[i], bounds.Y + 40 + i * 16, new Color(191, 184, 202), .67f);

            void DrawLine(string line, int top, Color color, float scale)
            {
                if (top >= viewport.Top && top + 18 <= viewport.Bottom)
                    Utils.DrawBorderStringFourWay(spriteBatch, font, line, bounds.X + 8, top,
                        color * opacity, Color.Black * (.62f * opacity), Vector2.Zero, scale);
            }
        }

        return maxScroll;
    }

    private static Rectangle GetTaskRowBounds(Rectangle viewport, TaskRow row) =>
        new(viewport.X, viewport.Y + row.Top - (int)MathF.Round(_recordScroll), viewport.Width, row.Height);

    private static Rectangle GetTaskPinBounds(Rectangle row) => new(row.Right - 34, row.Y + 3, 30, 23);

    private static IReadOnlyList<string> GetTaskDescriptionLines(DynamicSpriteFont font, Mission mission, int width, bool expanded) =>
        WrapText(font, mission.Description?.Value ?? string.Empty, width - 18, .67f, expanded ? int.MaxValue : 2);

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

        Rectangle track = GetScrollbarTrack(viewport);
        Rectangle thumb = GetScrollbarThumb(track, maxScroll);
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, track,
            new Color(72, 62, 84) * (0.55f * opacity));
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, thumb,
            new Color(184, 164, 218) * (0.82f * opacity));
    }

    private static Rectangle GetScrollbarTrack(Rectangle viewport) => new(viewport.Right + 5, viewport.Y, 6, viewport.Height);

    private static Rectangle GetScrollbarThumb(Rectangle track, float maxScroll)
    {
        int height = Math.Clamp((int)(track.Height * track.Height / (track.Height + maxScroll)), Math.Min(22, track.Height), track.Height);
        int y = track.Y + (int)((track.Height - height) * Math.Clamp(_recordScroll / maxScroll, 0f, 1f));
        return new Rectangle(track.X, y, track.Width, height);
    }

    private static bool HandleRecordNavigation(Rectangle panel, Vector2 mouse, bool leftDown, bool leftPressed)
    {
        if (!leftDown)
        {
            _scrollGrab = null;
            return false;
        }
        if (!leftPressed && !_scrollGrab.HasValue)
            return false;

        Rectangle viewport = GetReadingViewport(panel);
        Point point = mouse.ToPoint();
        Rectangle track = GetScrollbarTrack(viewport);
        Rectangle hit = track;
        hit.Inflate(4, 0);
        bool memories = _recordPanelMode == GloomMessengerPage.Memories;
        if (_scrollGrab.HasValue || hit.Contains(point) || memories && GetLatestBounds(panel).Contains(point))
        {
            float maxScroll = GetRecordMaxScroll(viewport);
            if (maxScroll <= .5f)
            {
                _scrollGrab = null;
                return false;
            }
            if (!_scrollGrab.HasValue && !hit.Contains(point))
            {
                if (maxScroll - _recordScroll <= .5f)
                    return false;
                _recordScroll = maxScroll;
                _scrollToRecordEnd = false;
                return true;
            }
            Rectangle thumb = GetScrollbarThumb(track, maxScroll);
            _scrollGrab ??= point.Y >= thumb.Top && point.Y < thumb.Bottom ? mouse.Y - thumb.Y : thumb.Height * .5f;
            _recordScroll = maxScroll * MathHelper.Clamp((mouse.Y - track.Y - _scrollGrab.Value) /
                Math.Max(1, track.Height - thumb.Height), 0f, 1f);
            _scrollToRecordEnd = false;
            return true;
        }

        if (!memories && viewport.Contains(point))
        {
            foreach (TaskRow row in GetTaskRows(viewport.Width, out _))
            {
                Rectangle bounds = GetTaskRowBounds(viewport, row);
                if (!bounds.Contains(point))
                    continue;
                if (row.Mission != null)
                {
                    string id = row.Mission.Id;
                    Rectangle pin = GetTaskPinBounds(bounds);
                    if (GloomMessengerTracker.CanTrack(row.Mission) && (_expandedMission == id || _trackedMissionId == id) &&
                        viewport.Contains(pin) && pin.Contains(point))
                    {
                        _trackedMissionId = _trackedMissionId == id ? null : id;
                        Tracker.Reset();
                        PlayFocusSound();
                    }
                    else
                        _expandedMission = _expandedMission == id ? null : id;
                }
                else if (row.Status == MissionStatus.Completed)
                    _completedExpanded = !_completedExpanded;
                return true;
            }
        }
        return false;
    }

    private static float GetRecordMaxScroll(Rectangle viewport)
    {
        float height;
        if (_recordPanelVisualMode == GloomMessengerPage.FatePerception)
        {
            GetTaskRows(viewport.Width, out int taskHeight);
            height = taskHeight;
        }
        else
        {
            height = GetChatContentHeight(FontAssets.MouseText.Value,
                Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().ChatHistory, viewport.Width);
        }
        return Math.Max(0f, height - viewport.Height);
    }

    private static void HandleRecordScroll(Rectangle bounds)
    {
        int wheel = PlayerInput.ScrollWheelDeltaForUI;
        if (wheel == 0)
            return;

        Rectangle viewport = GetReadingViewport(bounds);
        float maxScroll = GetRecordMaxScroll(viewport);
        _recordScroll = MathHelper.Clamp(
            _recordScroll + (wheel < 0 ? RecordScrollStep : -RecordScrollStep), 0f, maxScroll);
        _scrollToRecordEnd = false;
        PlayerInput.ScrollWheelDeltaForUI = 0;
    }

    private static Rectangle GetRecordViewport(Rectangle bounds)
    {
        int inset = GetPanelContentInset(bounds);
        return new Rectangle(bounds.X + inset, bounds.Y + RecordHeaderHeight,
            Math.Max(1, bounds.Width - inset * 2 - 12),
            Math.Max(1, bounds.Height - RecordHeaderHeight - PanelContentBottom));
    }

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
        for (int i = 0; i < entries.Count; i++)
        {
            var lines = new List<string> { entries[i].GetSpeakerName() };
            lines.AddRange(WrapText(font, entries[i].Text, width - 16f, 0.72f, int.MaxValue));
            ChatLayoutLines.Add(lines);
            _chatLayoutContentHeight += lines.Count * ChatLineHeight + ChatEntrySpacing + GetChatGroupGap(entries, i);
        }

        _chatLayoutSignature = signature;
        _chatLayoutWidth = layoutWidth;
        _chatLayoutCulture = culture;
        return _chatLayoutContentHeight;
    }

    private static float GetChatGroupGap(IReadOnlyList<GloomMessengerChatEntry> entries, int index) =>
        index > 0 && entries[index].DialogueId != entries[index - 1].DialogueId ? 10f : 0f;

    private static int ComputeChatLayoutSignature(IReadOnlyList<GloomMessengerChatEntry> entries)
    {
        HashCode hash = new();
        hash.Add(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            hash.Add(entries[i].Speaker);
            hash.Add(entries[i].DialogueId, StringComparer.Ordinal);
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
        _menuLeftIcon = false;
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
