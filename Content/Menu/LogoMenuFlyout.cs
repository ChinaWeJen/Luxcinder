#nullable enable
using System;
using Luxcinder.Common.Systems;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI.Gamepad;

namespace Luxcinder.Content.Menu;

internal readonly record struct MenuInput(Point Mouse, bool Click, bool Confirm, bool Back, int Vertical, int Horizontal, int Tab, bool MouseHeld)
{
    public static MenuInput Read(ref MenuButtons previous)
    {
        var keys = Main.keyState;
        var pad = PlayerInput.Triggers.Current;
        bool gamepad = PlayerInput.UsingGamepad;
        Vector2 directions = gamepad ? pad.GetNavigatorDirections() : Vector2.Zero;
        MenuButtons held = default;
        if (!gamepad && Main.mouseLeft) held |= MenuButtons.Click;
        if (keys.IsKeyDown(Keys.Enter) || (gamepad && pad.MouseLeft)) held |= MenuButtons.Confirm;
        if (keys.IsKeyDown(Keys.Escape) || (gamepad && pad.Inventory)) held |= MenuButtons.Back;
        if (keys.IsKeyDown(Keys.Up) || directions.Y < 0) held |= MenuButtons.Up;
        if (keys.IsKeyDown(Keys.Down) || directions.Y > 0) held |= MenuButtons.Down;
        if (keys.IsKeyDown(Keys.Left) || directions.X < 0) held |= MenuButtons.Left;
        if (keys.IsKeyDown(Keys.Right) || directions.X > 0) held |= MenuButtons.Right;
        if (keys.IsKeyDown(Keys.Tab)) held |= MenuButtons.Tab;
        MenuButtons pressed = Main.hasFocus ? held & ~previous : default;
        previous = held;

        return new MenuInput(new Point(Main.mouseX, Main.mouseY),
            (pressed & MenuButtons.Click) != 0, (pressed & MenuButtons.Confirm) != 0, (pressed & MenuButtons.Back) != 0,
            ((pressed & MenuButtons.Down) != 0 ? 1 : 0) - ((pressed & MenuButtons.Up) != 0 ? 1 : 0),
            ((pressed & MenuButtons.Right) != 0 ? 1 : 0) - ((pressed & MenuButtons.Left) != 0 ? 1 : 0),
            (pressed & MenuButtons.Tab) == 0 ? 0 : keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift) ? -1 : 1,
            (held & MenuButtons.Click) != 0);
    }
}

[Flags]
internal enum MenuButtons
{
    Click = 1, Confirm = 2, Back = 4, Up = 8, Down = 16, Left = 32, Right = 64, Tab = 128,
}

internal readonly record struct LogoAlphaRegion(Vector2 Origin, float Scale, int Width, int Height, Color[]? Pixels)
{
    public bool Contains(Point mouse, byte minimumAlpha)
    {
        if (Scale <= 0f)
            return false;

        Vector2 position = (mouse.ToVector2() - Origin) / Scale;
        int x = (int)MathF.Floor(position.X);
        int y = (int)MathF.Floor(position.Y);
        return (uint)x < (uint)Width && (uint)y < (uint)Height && (Pixels == null || Pixels[y * Width + x].A >= minimumAlpha);
    }
}

internal readonly record struct LogoHitRegion(LogoAlphaRegion Ink, LogoAlphaRegion Occlusion = default)
{
    public bool Contains(Point mouse) => Ink.Contains(mouse, 160) && !Occlusion.Contains(mouse, 128);
}

internal sealed class LogoMenuFlyout
{
    internal const float HintHeadroom = 120f;
    private const int HomePage = 1000;
    private const int SinglePlayerPoint = 2000;
    private const int CreditsPoint = 2005;
    private const int LogoPoint = 2019;
    private const int LogoFocus = -1;
    private const int NoFocus = -2;
    private const float OpenSeconds = 0.32f;
    private const float CloseSeconds = 0.17f;
    private const float StaggerSeconds = 0.045f;
    private const float LogoFlareSeconds = 0.46f;
    private const string LabelPrefix = "Mods.Luxcinder.Menu.LogoMenu.";

    private static readonly string[] Labels = ["Language", "Updates", "Personalization"];
    private static readonly MainMenuUpdateLogOverlay.Page[] Pages =
        [MainMenuUpdateLogOverlay.Page.Language, MainMenuUpdateLogOverlay.Page.Updates, MainMenuUpdateLogOverlay.Page.Personalization];

    private readonly Rectangle[] _visibleButtons = new Rectangle[3];
    private readonly bool[] _canClick = new bool[3];
    private readonly float[] _labelScales = [0.8f, 0.8f, 0.8f];
    private Rectangle _logoBounds;
    private Rectangle _logoAnchor;
    private Vector2 _logoFocusPoint;
    private LogoHitRegion _currentLogoHit;
    private LogoHitRegion _incomingLogoHit;
    private Rectangle _nativeEntries;
    private Point _drawnScreen;
    private bool _split;
    private bool _open;
    private bool _logoPressed;
    private float _pressDepth;
    private float _flareRemaining;
    private int _focus = NoFocus;
    private float _animation;

    public bool HasLogo => !_logoBounds.IsEmpty;
    public bool IsOpen => _open;
    public Rectangle NativeEntries => _nativeEntries;
    public float LogoPressDepth => _pressDepth;
    public float LogoFlare => 1f - _flareRemaining / LogoFlareSeconds;

    public void UpdateLogoMotion(float elapsed, Point mouse)
    {
        float target = _logoPressed && IsLogoTarget(mouse) ? 1f : 0f;
        float step = Math.Clamp(elapsed, 0f, 0.05f);
        float blend = 1f - MathF.Exp(-(target > _pressDepth ? 42f : 22f) * step);
        _pressDepth = MathHelper.Lerp(_pressDepth, target, blend);
        _flareRemaining = Math.Max(0f, _flareRemaining - step);
    }
    public bool CoversCursor(Point mouse)
    {
        for (int i = 0; i < _visibleButtons.Length; i++)
        {
            if (ButtonProgress(_animation, i) > 0f && _visibleButtons[i].Contains(mouse))
                return true;
        }
        return false;
    }

    public bool IsHighlighted(Point mouse) => HasLogo && (PlayerInput.UsingGamepad
        ? UILinkPointNavigator.CurrentPage == HomePage && UILinkPointNavigator.CurrentPoint == LogoPoint
        : IsLogoTarget(mouse));

    public void SetLogo(Rectangle bounds, Rectangle anchor, LogoHitRegion current, LogoHitRegion incoming, Vector2? focusPoint)
    {
        _logoBounds = Rectangle.Intersect(bounds, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight));
        _logoAnchor = anchor;
        _logoFocusPoint = focusPoint ?? _logoBounds.Center.ToVector2();
        _currentLogoHit = current;
        _incomingLogoHit = incoming;
    }

    public void Reset()
    {
        if (HasLogo && PlayerInput.UsingGamepad && UILinkPointNavigator.CurrentPage == HomePage &&
            UILinkPointNavigator.CurrentPoint == LogoPoint)
            UILinkPointNavigator.ChangePoint(SinglePlayerPoint);

        _logoBounds = Rectangle.Empty;
        _nativeEntries = Rectangle.Empty;
        _open = false;
        _logoPressed = false;
        _pressDepth = 0f;
        _flareRemaining = 0f;
        _focus = NoFocus;
        _animation = 0f;
        Array.Clear(_canClick);
        Array.Fill(_labelScales, 0.8f);
    }

    public bool HandleInput(MenuInput input)
    {
        if (!HasLogo || _drawnScreen != Main.ScreenSize || !Main.hasFocus || PlayerInput.UsingGamepad && _logoPressed)
        {
            _logoPressed = false;
            return false;
        }

        bool gamepadOnLogo = PlayerInput.UsingGamepad && UILinkPointNavigator.CurrentPage == HomePage &&
            UILinkPointNavigator.CurrentPoint == LogoPoint;
        if (!_open && PlayerInput.UsingGamepad)
            _focus = gamepadOnLogo ? LogoFocus : NoFocus;

        if (_logoPressed)
        {
            if (input.Back || !input.MouseHeld)
            {
                _logoPressed = false;
                if (!input.Back && IsLogoTarget(input.Mouse))
                    ToggleLogoMenu(focusFirst: false);
            }
            return true;
        }

        if (input.Click)
        {
            if (IsLogoTarget(input.Mouse))
            {
                _logoPressed = true;
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.42f, Pitch = -0.26f });
                return true;
            }

            if (_open)
            {
                for (int i = 0; i < _visibleButtons.Length; i++)
                {
                    if (_canClick[i] && _visibleButtons[i].Contains(input.Mouse))
                    {
                        OpenPanel(i);
                        return true;
                    }
                }

                SetOpen(false, focusFirst: false);
            }

            _focus = NoFocus;
        }

        if (!_open)
        {
            if (input.Tab != 0)
                _focus = _focus == LogoFocus ? NoFocus : LogoFocus;
            if (input.Confirm && _focus == LogoFocus)
            {
                ToggleLogoMenu(focusFirst: true);
                return true;
            }

            if (input.Back && _focus == LogoFocus && !gamepadOnLogo)
                _focus = NoFocus;
            return gamepadOnLogo && input.Confirm;
        }

        if (input.Back)
        {
            SetOpen(false, focusFirst: false);
            return true;
        }

        int direction = input.Tab != 0 ? input.Tab : _split && input.Horizontal != 0 ? input.Horizontal : input.Vertical;
        if (direction != 0)
            _focus = WrapFocus(_focus, direction);
        if (input.Confirm)
        {
            if (_focus < 0)
                ToggleLogoMenu(focusFirst: false);
            else if (_canClick[_focus])
                OpenPanel(_focus);
        }

        return PlayerInput.UsingGamepad && (input.Confirm || input.Back);
    }

    private static int WrapFocus(int focus, int direction) => (focus + 1 + direction + 4) % 4 - 1;

    private bool IsLogoTarget(Point mouse) => _logoBounds.Contains(mouse) && (_split || !_nativeEntries.Contains(mouse)) &&
        (_currentLogoHit.Contains(mouse) || _incomingLogoHit.Contains(mouse));

    private void ToggleLogoMenu(bool focusFirst)
    {
        _flareRemaining = _open ? 0f : LogoFlareSeconds;
        SetOpen(!_open, focusFirst);
    }

    private void SetOpen(bool open, bool focusFirst)
    {
        _open = open;
        _focus = focusFirst ? 0 : NoFocus;
        SoundEngine.PlaySound(open ? SoundID.MenuOpen : SoundID.MenuClose);
    }

    private void OpenPanel(int index)
    {
        _focus = index;
        MainMenuUpdateLogOverlay.Open(Pages[index]);
    }

    // Point 2019 is reserved here only while the native seven-entry home page is active.
    public void ConnectNativeFocus(UILinkPage page, bool split)
    {
        if (!HasLogo || !page.LinkMap.TryGetValue(LogoPoint, out UILinkPoint? point))
            return;

        point.Enabled = true;
        point.Position = _logoFocusPoint * Main.UIScale;
        point.Left = -3;
        point.Up = -1;
        point.Right = -4;
        point.Down = _open || MainMenuUpdateLogOverlay.IsOpen ? -2 : SinglePlayerPoint;
        page.LinkMap[SinglePlayerPoint].Up = LogoPoint;
        if (split)
            page.LinkMap[CreditsPoint].Up = LogoPoint;
        if (PlayerInput.UsingGamepad && _open && page.CurrentPoint != LogoPoint)
            UILinkPointNavigator.ChangePoint(LogoPoint);
    }

    public void Draw(SpriteBatchX batch, GameTime time, LuxcinderModMenu menu, bool split, Point mouse, bool showHint)
    {
        if (!HasLogo)
            return;

        _drawnScreen = Main.ScreenSize;
        _nativeEntries = GetNativeEntries();

        DynamicSpriteFont font = MainMenuFontSystem.Heading;
        float width = 0f;
        int rowHeight = 50;
        for (int i = 0; i < Labels.Length; i++)
        {
            Vector2 size = Pages[i] == MainMenuUpdateLogOverlay.Page.Language ? MainMenuLanguageIcons.Size
                : font.MeasureString(Language.GetTextValue(LabelPrefix + Labels[i]));
            width = Math.Max(width, size.X + 8f);
            rowHeight = Math.Max(rowHeight, (int)MathF.Ceiling(size.Y));
        }
        Span<Rectangle> targets = stackalloc Rectangle[3];
        _split = ComputeTargets(_drawnScreen, _logoAnchor, split, _nativeEntries,
            (int)MathF.Ceiling(width), rowHeight, targets);
        float seconds = (float)time.TotalGameTime.TotalSeconds;
        if (showHint && !_open)
            DrawHint(batch.WrappedSpriteBatch, seconds);

        float elapsed = Math.Clamp((float)time.ElapsedGameTime.TotalSeconds, 0f, 0.05f);
        _animation = Math.Clamp(_animation + elapsed * (_open ? 1f : -OpenSeconds / CloseSeconds), 0f, OpenSeconds);
        MenuSceneLighting lighting = menu.SceneLighting;
        for (int i = 0; i < Labels.Length; i++)
        {
            float progress = ButtonProgress(_animation, i);
            Rectangle at = AnimateButton(targets[i], progress, _split);
            bool isLanguage = Pages[i] == MainMenuUpdateLogOverlay.Page.Language;
            string label = isLanguage ? string.Empty : Language.GetTextValue(LabelPrefix + Labels[i]);
            Vector2 size = isLanguage ? MainMenuLanguageIcons.Fit(at.Width, at.Height) : font.MeasureString(label);
            float scale = _labelScales[i];
            float fittedScale = isLanguage ? 1f : Math.Min(scale, Math.Min(
                at.Width / Math.Max(1f, size.X), at.Height / Math.Max(1f, size.Y)));
            int widthAtScale = Math.Min(at.Width, (int)MathF.Ceiling(size.X * fittedScale) + 6);
            int heightAtScale = Math.Min(at.Height, (int)MathF.Ceiling(size.Y * fittedScale) + 4);
            _visibleButtons[i] = new Rectangle(at.Center.X - widthAtScale / 2, at.Center.Y - heightAtScale / 2, widthAtScale, heightAtScale);
            bool hasRoom = !isLanguage || size != Vector2.Zero;
            _canClick[i] = _open && progress >= 0.58f && hasRoom && !_visibleButtons[i].Intersects(_nativeEntries);
            bool hover = !PlayerInput.UsingGamepad && _canClick[i] && _visibleButtons[i].Contains(mouse);
            bool focused = _focus == i || hover;
            _labelScales[i] = Math.Clamp(scale + (focused ? 0.02f : -0.02f), 0.8f, 1f);
            if (progress > 0f && hasRoom)
            {
                Vector2 center = at.Center.ToVector2();
                Vector2 inkSize = size * fittedScale;
                float opacity = MathHelper.SmoothStep(0f, 1f, Math.Min(1f, progress * 1.35f));
                float reveal = MathF.Sin(MathHelper.Pi * progress);
                lighting.DrawTextFog(batch, center - inkSize * 0.5f, inkSize, seconds,
                    opacity * (0.72f + reveal * 0.28f), focused || reveal > 0.65f);
                if (isLanguage)
                    MainMenuLanguageIcons.Draw(batch.WrappedSpriteBatch, LuxcinderLanguageSystem.CultureName,
                        center - size * 0.5f, size, opacity * (focused ? 1f : 0.85f));
                else
                    lighting.DrawLabel(batch.WrappedSpriteBatch, TextureAssets.MagicPixel.Value, font, label, center,
                        size * 0.5f, fittedScale, focused, onCenterColumn: !split, opacity: opacity, underlineFocus: false);
            }
        }
    }

    private void DrawHint(SpriteBatch batch, float seconds)
    {
        const float preferredScale = 1.4f;
        const float arrowLength = 44f;
        const float textGap = 8f;
        const float logoGap = 8f;
        const float floatHeight = 6f;
        const float screenMargin = 16f;
        string hint = Language.GetTextValue(LabelPrefix + "Hint");
        DynamicSpriteFont font = MainMenuFontSystem.Body;
        Vector2 size = font.MeasureString(hint);

        float textWidth = Math.Max(1f, _drawnScreen.X - screenMargin * 2f);
        float scale = Math.Min(preferredScale,
            textWidth / Math.Max(1f, size.X + size.Y * 0.06f));
        float halfHeight = size.Y * scale * 0.5f;
        float marginX = Math.Min(_drawnScreen.X * 0.5f, (size.X + size.Y * 0.06f) * scale * 0.5f + screenMargin);
        float topY = 8f + floatHeight + halfHeight + size.X * scale * 0.03f;
        float tipY = _logoBounds.Top - logoGap - floatHeight;
        Vector2 textPosition = new(
            Math.Clamp(_logoFocusPoint.X + MathF.Sin(seconds * 1.45f) * 4f, marginX, _drawnScreen.X - marginX),
            Math.Max(topY, tipY - arrowLength - textGap - halfHeight) + MathF.Sin(seconds * 2.1f) * floatHeight);
        Vector2 tail = textPosition + new Vector2(0f, halfHeight + textGap);

        Vector2 towardLogo = _logoFocusPoint - tail;
        float distance = towardLogo.Length();
        Vector2 direction = distance > 0f ? towardLogo / distance : Vector2.UnitY;
        float aimAngle = MathF.Atan2(direction.Y, direction.X);
        float textAngle = Math.Clamp(MathHelper.WrapAngle(aimAngle - MathHelper.PiOver2) * 0.45f, -0.03f, 0.03f)
            + MathF.Sin(seconds * 2.1f - 0.6f) * 0.03f;
        float shaftLength = Math.Min(arrowLength, Math.Min(distance - logoGap, _logoBounds.Top - logoGap - tail.Y));
        if (shaftLength >= 20f)
        {
            Vector2 tip = tail + direction * shaftLength;
            Vector2 headBase = tip - direction * Math.Min(17f, shaftLength * 0.5f);
            Vector2 wing = new Vector2(-direction.Y, direction.X) * 11f;
            for (int pass = 0; pass < 2; pass++)
            {
                Color color = pass == 0 ? Color.Black * 0.8f : new Color(255, 227, 167);
                int thickness = pass == 0 ? 10 : 6;
                DrawHintStroke(batch, tail, tip, color, thickness);
                DrawHintStroke(batch, headBase + wing, tip, color, thickness);
                DrawHintStroke(batch, headBase - wing, tip, color, thickness);
            }
        }

        Vector2 textOrigin = size * 0.5f;
        batch.DrawString(font, hint, textPosition + new Vector2(1f, 2f), Color.Black, textAngle, textOrigin, scale, SpriteEffects.None, 0f);
        batch.DrawString(font, hint, textPosition, Color.White, textAngle, textOrigin, scale, SpriteEffects.None, 0f);
    }

    private static void DrawHintStroke(SpriteBatch batch, Vector2 start, Vector2 end, Color color, int thickness)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        var source = new Rectangle(0, 0, 1, 1);
        Vector2 delta = end - start;
        float rotation = MathF.Atan2(delta.Y, delta.X);
        int length = (int)MathF.Ceiling(delta.Length()) + 1;
        var destination = new Rectangle((int)MathF.Round(start.X), (int)MathF.Round(start.Y), length, thickness);
        batch.Draw(pixel, destination, source, color, rotation, new Vector2(0f, 0.5f), SpriteEffects.None, 0f);
    }

    internal static Rectangle GetNativeEntries()
    {
        var positions = GamepadMainMenuHandler.MenuItemPositions;
        if (positions.Count != 7)
            return Rectangle.Empty;

        string[] labels = SplitMainMenuSystem.GetNativeEntryLabels();
        DynamicSpriteFont font = MainMenuFontSystem.Heading;
        float fontScale = ModContent.GetInstance<SplitMainMenuSystem>().AppliedFontScale;
        Rectangle bounds = Rectangle.Empty;
        for (int i = 0; i < positions.Count; i++)
        {
            Vector2 size = font.MeasureString(labels[i]) * fontScale;
            var entry = new Rectangle((int)MathF.Floor(positions[i].X - size.X / 2f),
                (int)MathF.Floor(positions[i].Y - size.Y / 2f), (int)MathF.Ceiling(size.X),
                (int)MathF.Ceiling(Math.Max(size.Y, 50f * fontScale)) + 1);
            bounds = i == 0 ? entry : Rectangle.Union(bounds, entry);
        }
        return bounds;
    }

    internal static bool ComputeTargets(Point screen, Rectangle anchor, bool split, Rectangle nativeEntries,
        int desiredWidth, int height, Span<Rectangle> targets)
    {
        int padding = Math.Min(20, screen.X / 20);
        int width = Math.Clamp(desiredWidth, 1, Math.Max(1, screen.X - padding * 2));
        int center = screen.X / 2;
        int gap = Math.Max(6, height / 5);
        if (split)
        {
            width = Math.Min(width, Math.Max(1, (screen.X - padding * 2 - gap * 2) / 3));
            int bottom = Math.Min(anchor.Top, nativeEntries.IsEmpty ? anchor.Top : nativeEntries.Top);
            int topRow = Math.Max(padding, bottom - height - 16);
            for (int i = 0; i < targets.Length; i++)
                targets[i] = new Rectangle(center - width / 2 + (i - 1) * (width + gap), topRow, width, height);
            return true;
        }

        int stackHeight = height * 3 + gap * 2;
        int minX = Math.Max(center + screen.X / 7, nativeEntries.Right + gap);
        minX = Math.Min(minX, screen.X - padding - 1);
        int left = Math.Max(minX, Math.Min(anchor.Right + gap, screen.X - padding - width));
        width = Math.Min(width, Math.Max(1, screen.X - padding - left));
        int top = Math.Clamp(anchor.Center.Y - stackHeight / 2, padding, Math.Max(padding, screen.Y - padding - stackHeight));
        for (int i = 0; i < targets.Length; i++)
            targets[i] = new Rectangle(left, top + i * (height + gap), width, height);
        return false;
    }

    internal static float ButtonProgress(float elapsed, int index) =>
        Math.Clamp((elapsed - StaggerSeconds * index) / (OpenSeconds - StaggerSeconds * 2f), 0f, 1f);

    private static Rectangle AnimateButton(Rectangle target, float progress, bool split)
    {
        float remaining = MathF.Pow(1f - progress, 3f);
        // Keep the reveal inside its row and on the side of the stock entries.
        int slide = (int)MathF.Round(14f * remaining);
        target.Offset(0, split ? slide : -slide);
        return target;
    }

}
