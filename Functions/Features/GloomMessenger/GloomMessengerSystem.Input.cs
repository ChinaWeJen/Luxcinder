using Luxcinder.Configs;
using Luxcinder.Functions.Features.GloomMessenger.UI;
using Microsoft.Xna.Framework.Input;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.GloomMessenger;

internal sealed partial class GloomMessengerSystem
{
    private static int _pressedMenuChoice = -1;
    private static int _keyboardChoice = -1;
    private static Vector2 _lastMenuMouse;
    private static GloomMessengerMenuGesture _menuGesture;

    private static bool _iconDragging;
    private static Vector2 _dragStartMouse;
    private static float _dragStartOffsetRight;
    private static float _dragStartOffsetUp;
    private static bool _dragMoved;
    private static bool _functionPanelDragging;
    private static Vector2 _functionDragStartMouse;
    private static Vector2 _functionDragStartOffset;
    private static bool _functionDragMoved;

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
        bool recordOpen = _recordPanelMode != GloomMessengerPage.None;
        bool recordHovered = recordOpen &&
            _recordPanelProgress > 0.25f && recordBounds.Contains(screenMouse.ToPoint());
        if (iconHovered && recordOpen && !Menu.IsHeld && _storySession == null)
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

        if (leftPressed && iconHovered && movingIcon && Menu.IsOpen && !Menu.IsHeld &&
            LuxcinderClientConfig.Instance.GuideEnableDrag)
        {
            Menu.Cancel();
            _pressedMenuChoice = -1;
            _keyboardChoice = -1;
        }

        if (leftPressed && iconHovered && !movingIcon && _storySession == null &&
            !_functionPanelDragging && !_scrollGrab.HasValue && (!Menu.IsOpen || recordOpen))
        {
            Menu.Begin();
            _keyboardChoice = -1;
            _pressedMenuChoice = -1;
            _menuGesture = new GloomMessengerMenuGesture(screenMouse);
        }

        if (Menu.IsOpen && !Menu.IsHeld)
        {
            int choice = Menu.HitTest(menuLayout, screenMouse);
            if (choice >= 0 || _pressedMenuChoice >= 0)
                PlayerInput.LockVanillaMouseScroll("Luxcinder: Gloom Messenger menu");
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

        if (Menu.IsHeld)
        {
            _menuGesture.Update(leftPressed || leftReleased ? 0f : dt, screenMouse, iconHovered);
            PlayerInput.LockVanillaMouseScroll("Luxcinder: Gloom Messenger menu");
            if (leftReleased)
            {
                bool clickedIcon = !_menuGesture.HasDragged && iconHovered;
                if (clickedIcon && recordOpen)
                {
                    Menu.Cancel();
                    CloseRecordPanel();
                }
                else
                {
                    int choice = iconHovered ? -1 : menuLayout.HitTest(screenMouse, 1f);
                    GloomMessengerSelection selection = Menu.Select(menuLayout, choice, clickedIcon);
                    if (selection.Page != GloomMessengerPage.None)
                        OpenRecordPanel(selection.Page, selection);
                }
            }
            else if (!_menuGesture.ShouldReveal)
                return;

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
        if (recordHovered && leftPressed && !PanelEntrance.IsActive && HandleRecordTabs(recordBounds, screenMouse))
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
        if (KeyPressed(Keys.Right) && _keyboardChoice >= 0)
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
}
