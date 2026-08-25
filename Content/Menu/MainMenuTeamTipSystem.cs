#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Menu;

public sealed class MainMenuTeamTipSystem : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    private static readonly FieldInfo? FocusedMenuField = typeof(Main).GetField(
        "focusMenu",
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static readonly FieldInfo? SpriteBatchBeginCalledField =
        typeof(SpriteBatch).GetField("beginCalled", BindingFlags.Instance | BindingFlags.NonPublic) ??
        typeof(SpriteBatch).GetField("_beginCalled", BindingFlags.Instance | BindingFlags.NonPublic);

    private const int SinglePlayerMenuIndex = 0;
    private const int MultiplayerMenuIndex = 1;

    private const float BottomOffsetPixels = 360f;
    private const float ScreenEdgePaddingPixels = 12f;
    private const float PanelPaddingPixels = 12f;
    private const float TextScale = 0.9f;
    private const float LineGapPixels = 2f;
    private const float MaxTextWidthPixels = 520f;
    private const float FadeLerp = 0.18f;

    private const string ThemeButtonTextKey = "Mods.Luxcinder.Menu.ChangeBackground";
    private const string ThemeButtonFallbackZh = "更换背景";
    private const string ThemeButtonFallbackEn = "Change Background";
    private const string MusicButtonTextKey = "Mods.Luxcinder.Menu.ChangeMusic";
    private const string MusicButtonFallbackZh = "更换音乐";
    private const string MusicButtonFallbackEn = "Change Music";
    private const string UpdateLogButtonTextKey = "Mods.Luxcinder.Menu.UpdateLog.Button";
    private const string UpdateLogButtonFallbackZh = "更新情况";
    private const string UpdateLogButtonFallbackEn = "Updates";
    private const float MenuButtonRightPadding = 28f;
    private const float MenuButtonTopPadding = 28f;
    private const float MenuButtonBottomPadding = 28f;
    private const float MenuButtonUpwardScreenRatio = 0.15f;
    private const float MenuButtonVisualScale = 2f;
    private const float MenuButtonTextScale = 0.9f * MenuButtonVisualScale;
    private const float MenuButtonHitPadding = 4f;
    private const float MenuButtonHorizontalPadding = 14f;
    private const float MenuButtonVerticalPadding = 8f;
    private const float MenuButtonGapPixels = 10f;

    private const string TextKey = "Mods.Luxcinder.Menu.TeamTips";
    private const string FallbackZh = "目前模组为测试版本，请携带Hero或者其他调试MOD使用。\n此模组目前不稳定，不建议带入正常游玩。";
    private const string FallbackEn = "This mod is in testing. Please use it with HEROsMod or other debugging mods.\nIt's currently unstable and not recommended for normal play.";

    private float _alpha;
    private float _themeButtonHoverAlpha;
    private float _musicButtonHoverAlpha;
    private float _updateLogButtonHoverAlpha;
    private bool _menuButtonWasDown;

    public override void OnModLoad()
    {
        if (Main.dedServ)
            return;

        On_Main.DrawMenu += DrawMainMenuTeamTip;
    }

    public override void OnModUnload()
    {
        if (Main.dedServ)
            return;

        MainMenuUpdateLogOverlay.CloseSilently();
        On_Main.DrawMenu -= DrawMainMenuTeamTip;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (!MainMenuUpdateLogOverlay.IsOpen)
            return;

        Main.blockMouse = true;
        Main.mouseLeftRelease = false;
    }

    private void DrawMainMenuTeamTip(On_Main.orig_DrawMenu original, Main main, GameTime gameTime)
    {
        bool updateLogOpenBeforeDraw = MainMenuUpdateLogOverlay.IsOpen;
        int realMouseX = Main.mouseX;
        int realMouseY = Main.mouseY;
        if (updateLogOpenBeforeDraw)
        {
            Main.mouseX = -10000;
            Main.mouseY = -10000;
        }

        try
        {
            original(main, gameTime);
        }
        finally
        {
            if (updateLogOpenBeforeDraw)
            {
                Main.mouseX = realMouseX;
                Main.mouseY = realMouseY;
            }
        }

        bool inTargetMenu = Main.gameMenu &&
                            Main.menuMode == 0 &&
                            ModContent.GetInstance<LuxcinderModMenu>().IsSelected;
        if (!inTargetMenu)
        {
            MainMenuUpdateLogOverlay.CloseSilently();
            ResetMenuButtonState();
            // Preserve the physical button edge while entering/leaving the menu;
            // holding the mouse during a menu transition must not click the theme button.
            _menuButtonWasDown = Main.mouseLeft;
            return;
        }

        if (MainMenuUpdateLogOverlay.IsOpen)
        {
            ResetMenuButtonState();
            MainMenuUpdateLogOverlay.Draw(Main.spriteBatch);
            _menuButtonWasDown = Main.mouseLeft;
            return;
        }

        LuxcinderModMenu menu = ModContent.GetInstance<LuxcinderModMenu>();
        TryDrawMenuButtons(Main.spriteBatch, menu);

        int focusedMenuIndex = GetFocusedMenuIndex();
        bool hoveringTargetButton = !PlayerInput.UsingGamepad &&
                                    (focusedMenuIndex == SinglePlayerMenuIndex ||
                                     focusedMenuIndex == MultiplayerMenuIndex);

        _alpha = MathHelper.Lerp(_alpha, hoveringTargetButton ? 1f : 0f, FadeLerp);
        if (_alpha <= 0.01f)
            return;

        TryDrawTooltip(Main.spriteBatch, _alpha);
    }

    private readonly struct MenuButtonLayout
    {
        public readonly string Text;
        public readonly Vector2 Position;
        public readonly Rectangle Panel;
        public readonly Rectangle HitBounds;

        public MenuButtonLayout(string text, Vector2 position, Rectangle panel, Rectangle hitBounds)
        {
            Text = text;
            Position = position;
            Panel = panel;
            HitBounds = hitBounds;
        }
    }

    private void TryDrawMenuButtons(SpriteBatch spriteBatch, LuxcinderModMenu menu)
    {
        if (spriteBatch == null || menu == null)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Rectangle viewport = GetViewportBounds();
        string themeText = GetLocalizedButtonText(
            ThemeButtonTextKey,
            ThemeButtonFallbackZh,
            ThemeButtonFallbackEn);
        string musicText = GetLocalizedButtonText(
            MusicButtonTextKey,
            MusicButtonFallbackZh,
            MusicButtonFallbackEn);
        string updateLogText = GetLocalizedButtonText(
            UpdateLogButtonTextKey,
            UpdateLogButtonFallbackZh,
            UpdateLogButtonFallbackEn);
        float bottomAnchor = viewport.Bottom - MenuButtonBottomPadding - viewport.Height * MenuButtonUpwardScreenRatio;
        MenuButtonLayout musicButton = CreateButtonLayout(font, musicText, viewport, bottomAnchor);
        float buttonGap = MenuButtonGapPixels * MenuButtonVisualScale;
        MenuButtonLayout themeButton = CreateButtonLayout(font, themeText, viewport, musicButton.Position.Y - buttonGap);
        MenuButtonLayout updateLogButton = CreateTopButtonLayout(font, updateLogText, viewport);

        Point mousePixels = MapMouseToViewport(viewport);
        bool hoveringThemeButton = themeButton.HitBounds.Contains(mousePixels);
        bool hoveringMusicButton = musicButton.HitBounds.Contains(mousePixels);
        bool hoveringUpdateLogButton = updateLogButton.HitBounds.Contains(mousePixels);
        _themeButtonHoverAlpha = MathHelper.Lerp(
            _themeButtonHoverAlpha,
            hoveringThemeButton ? 1f : 0f,
            FadeLerp);
        _musicButtonHoverAlpha = MathHelper.Lerp(
            _musicButtonHoverAlpha,
            hoveringMusicButton ? 1f : 0f,
            FadeLerp);
        _updateLogButtonHoverAlpha = MathHelper.Lerp(
            _updateLogButtonHoverAlpha,
            hoveringUpdateLogButton ? 1f : 0f,
            FadeLerp);

        bool mouseDown = Main.hasFocus && Main.mouseLeft;
        if (mouseDown && !_menuButtonWasDown)
        {
            if (hoveringThemeButton && !menu.IsThemeTransitioning)
                menu.TrySwitchTheme();
            else if (hoveringMusicButton)
                menu.SwitchMusic();
            else if (hoveringUpdateLogButton)
                MainMenuUpdateLogOverlay.Open();
        }
        _menuButtonWasDown = mouseDown;

        Texture2D pixel = TextureAssets.MagicPixel.Value;

        bool restoreMenuBatch = false;
        bool overlayBatchStarted = false;
        try
        {
            bool beginCalled = SpriteBatchBeginCalledField?.GetValue(spriteBatch) is true;
            if (beginCalled)
            {
                spriteBatch.End();
                restoreMenuBatch = true;
            }

            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone, effect: null, Matrix.Identity);
            overlayBatchStarted = true;
            DrawMenuButton(
                spriteBatch,
                pixel,
                font,
                themeButton,
                _themeButtonHoverAlpha,
                menu.IsThemeTransitioning ? 0.62f : 1f);
            DrawMenuButton(
                spriteBatch,
                pixel,
                font,
                musicButton,
                _musicButtonHoverAlpha,
                1f);
            DrawMenuButton(
                spriteBatch,
                pixel,
                font,
                updateLogButton,
                _updateLogButtonHoverAlpha,
                1f);
        }
        finally
        {
            if (overlayBatchStarted)
            {
                try { spriteBatch.End(); }
                catch { }
            }

            if (restoreMenuBatch)
            {
                try
                {
                    spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                        DepthStencilState.None, RasterizerState.CullNone, effect: null, Main.UIScaleMatrix);
                }
                catch { }
            }
        }
    }

    private void ResetMenuButtonState()
    {
        _alpha = 0f;
        _themeButtonHoverAlpha = 0f;
        _musicButtonHoverAlpha = 0f;
        _updateLogButtonHoverAlpha = 0f;
    }

    private static MenuButtonLayout CreateButtonLayout(
        DynamicSpriteFont font,
        string text,
        Rectangle viewport,
        float bottom)
    {
        float horizontalPadding = MenuButtonHorizontalPadding * MenuButtonVisualScale;
        float verticalPadding = MenuButtonVerticalPadding * MenuButtonVisualScale;
        Vector2 textSize = font.MeasureString(text) * MenuButtonTextScale;
        Vector2 buttonSize = textSize + new Vector2(horizontalPadding * 2f, verticalPadding * 2f);
        Vector2 position = new(
            viewport.Right - MenuButtonRightPadding - buttonSize.X,
            bottom - buttonSize.Y);
        Rectangle panel = new(
            (int)MathF.Round(position.X),
            (int)MathF.Round(position.Y),
            Math.Max(1, (int)MathF.Ceiling(buttonSize.X)),
            Math.Max(1, (int)MathF.Ceiling(buttonSize.Y)));
        Rectangle hitBounds = panel;
        int hitExpansion = Math.Max(
            0,
            (int)MathF.Ceiling(MenuButtonHitPadding * MenuButtonVisualScale));
        hitBounds.Inflate(hitExpansion, hitExpansion);
        return new MenuButtonLayout(text, position, panel, hitBounds);
    }

    private static MenuButtonLayout CreateTopButtonLayout(
        DynamicSpriteFont font,
        string text,
        Rectangle viewport)
    {
        float horizontalPadding = MenuButtonHorizontalPadding * MenuButtonVisualScale;
        float verticalPadding = MenuButtonVerticalPadding * MenuButtonVisualScale;
        Vector2 textSize = font.MeasureString(text) * MenuButtonTextScale;
        Vector2 buttonSize = textSize + new Vector2(horizontalPadding * 2f, verticalPadding * 2f);
        Vector2 position = new(
            viewport.Right - MenuButtonRightPadding - buttonSize.X,
            viewport.Top + MenuButtonTopPadding);
        Rectangle panel = new(
            (int)MathF.Round(position.X),
            (int)MathF.Round(position.Y),
            Math.Max(1, (int)MathF.Ceiling(buttonSize.X)),
            Math.Max(1, (int)MathF.Ceiling(buttonSize.Y)));
        Rectangle hitBounds = panel;
        int hitExpansion = Math.Max(
            0,
            (int)MathF.Ceiling(MenuButtonHitPadding * MenuButtonVisualScale));
        hitBounds.Inflate(hitExpansion, hitExpansion);
        return new MenuButtonLayout(text, position, panel, hitBounds);
    }

    private static void DrawMenuButton(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        DynamicSpriteFont font,
        MenuButtonLayout button,
        float hoverAlpha,
        float availabilityAlpha)
    {
        float alpha = availabilityAlpha * (0.72f + hoverAlpha * 0.28f);
        Color panelColor = Color.Black * (0.55f * alpha);
        Color borderColor = Color.Lerp(
            new Color(170, 150, 210),
            new Color(255, 222, 135),
            hoverAlpha) * alpha;
        Color textColor = Color.Lerp(Color.White * 0.82f, Color.White, hoverAlpha) * alpha;
        spriteBatch.Draw(pixel, button.Panel, panelColor);
        DrawBorder(
            spriteBatch,
            pixel,
            button.Panel,
            borderColor,
            Math.Max(1, (int)MathF.Round(MenuButtonVisualScale)));

        float horizontalPadding = MenuButtonHorizontalPadding * MenuButtonVisualScale;
        float verticalPadding = MenuButtonVerticalPadding * MenuButtonVisualScale;
        Vector2 textPosition = button.Position + new Vector2(horizontalPadding, verticalPadding);
        Vector2 shadowOffset = Vector2.One * MenuButtonVisualScale;
        spriteBatch.DrawString(
            font,
            button.Text,
            textPosition + shadowOffset,
            Color.Black * (0.8f * alpha),
            0f,
            Vector2.Zero,
            MenuButtonTextScale,
            SpriteEffects.None,
            0f);
        spriteBatch.DrawString(
            font,
            button.Text,
            textPosition,
            textColor,
            0f,
            Vector2.Zero,
            MenuButtonTextScale,
            SpriteEffects.None,
            0f);
    }

    private static string GetLocalizedButtonText(string key, string fallbackZh, string fallbackEn)
    {
        string value = Language.GetTextValue(key);
        if (!string.IsNullOrWhiteSpace(value) && !string.Equals(value, key, StringComparison.Ordinal))
            return value;

        return Language.ActiveCulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? fallbackZh
            : fallbackEn;
    }

    private static void TryDrawTooltip(SpriteBatch spriteBatch, float alpha)
    {
        if (spriteBatch == null)
            return;

        bool restoreMenuBatch = false;
        bool overlayBatchStarted = false;
        try
        {
            bool beginCalled = SpriteBatchBeginCalledField?.GetValue(spriteBatch) is true;
            if (beginCalled)
            {
                spriteBatch.End();
                restoreMenuBatch = true;
            }

            spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                effect: null,
                Matrix.Identity);
            overlayBatchStarted = true;

            DrawTooltip(spriteBatch, alpha);
        }
        finally
        {
            if (overlayBatchStarted)
            {
                try { spriteBatch.End(); }
                catch { }
            }

            if (restoreMenuBatch)
            {
                try
                {
                    spriteBatch.Begin(
                        SpriteSortMode.Deferred,
                        BlendState.AlphaBlend,
                        SamplerState.LinearClamp,
                        DepthStencilState.None,
                        RasterizerState.CullNone,
                        effect: null,
                        Main.UIScaleMatrix);
                }
                catch { }
            }
        }
    }

    private static void DrawTooltip(SpriteBatch spriteBatch, float alpha)
    {
        string text = GetLocalizedText();
        if (string.IsNullOrWhiteSpace(text))
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Rectangle viewport = GetViewportBounds();
        float renderScale = MathHelper.Clamp(Main.UIScale, 0.75f, 2.5f);
        float textScale = TextScale * renderScale;
        float panelPadding = PanelPaddingPixels * renderScale;
        float lineGap = LineGapPixels * renderScale;
        float edgePadding = ScreenEdgePaddingPixels * renderScale;
        float availableTextWidth = MathF.Max(
            160f * renderScale,
            viewport.Width - edgePadding * 2f - panelPadding * 2f);
        float maxTextWidth = MathF.Min(MaxTextWidthPixels * renderScale, availableTextWidth);
        List<string> lines = WrapText(font, text, maxTextWidth, textScale);
        if (lines.Count == 0)
            return;

        float widestLine = 0f;
        for (int i = 0; i < lines.Count; i++)
            widestLine = MathF.Max(widestLine, font.MeasureString(lines[i]).X * textScale);

        float panelWidth = widestLine + panelPadding * 2f;
        float panelHeight = lines.Count * font.LineSpacing * textScale +
                            Math.Max(0, lines.Count - 1) * lineGap +
                            panelPadding * 2f;

        Vector2 panelCenter = new(
            viewport.X + viewport.Width * 0.5f,
            viewport.Bottom - BottomOffsetPixels);
        Vector2 panelPosition = panelCenter - new Vector2(panelWidth, panelHeight) * 0.5f;

        panelPosition.X = MathHelper.Clamp(
            panelPosition.X,
            viewport.Left + edgePadding,
            MathF.Max(viewport.Left + edgePadding, viewport.Right - panelWidth - edgePadding));
        panelPosition.Y = MathHelper.Clamp(
            panelPosition.Y,
            viewport.Top + edgePadding,
            MathF.Max(viewport.Top + edgePadding, viewport.Bottom - panelHeight - edgePadding));

        var panel = new Rectangle(
            (int)MathF.Round(panelPosition.X),
            (int)MathF.Round(panelPosition.Y),
            Math.Max(1, (int)MathF.Ceiling(panelWidth)),
            Math.Max(1, (int)MathF.Ceiling(panelHeight)));

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Color background = new Color(18, 14, 20) * (0.88f * alpha);
        Color border = new Color(255, 214, 90) * (0.95f * alpha);
        Color textColor = Color.White * alpha;
        Color shadow = Color.Black * (0.72f * alpha);

        spriteBatch.Draw(pixel, panel, background);
        DrawBorder(spriteBatch, pixel, panel, border, Math.Max(1, (int)MathF.Round(2f * renderScale)));

        Vector2 cursor = panelPosition + new Vector2(panelPadding);
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i];
            if (line.Length > 0)
            {
                spriteBatch.DrawString(font, line, cursor + Vector2.One * renderScale, shadow, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
                spriteBatch.DrawString(font, line, cursor, textColor, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
            }

            cursor.Y += font.LineSpacing * textScale + lineGap;
        }
    }

    private static Rectangle GetViewportBounds()
    {
        try
        {
            Rectangle bounds = Main.graphics.GraphicsDevice.Viewport.Bounds;
            if (bounds.Width > 0 && bounds.Height > 0)
                return bounds;
        }
        catch { }

        return new Rectangle(0, 0, Math.Max(1, Main.screenWidth), Math.Max(1, Main.screenHeight));
    }

    private static Point MapMouseToViewport(Rectangle viewport)
    {
        float screenWidth = Math.Max(1, Main.screenWidth);
        float screenHeight = Math.Max(1, Main.screenHeight);
        float x = viewport.Left + Main.mouseX * (viewport.Width / screenWidth);
        float y = viewport.Top + Main.mouseY * (viewport.Height / screenHeight);
        return new Point((int)MathF.Round(x), (int)MathF.Round(y));
    }

    private static string GetLocalizedText()
    {
        string value = Language.GetTextValue(TextKey);
        if (!string.IsNullOrWhiteSpace(value) && !string.Equals(value, TextKey, StringComparison.Ordinal))
            return value;

        return Language.ActiveCulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? FallbackZh
            : FallbackEn;
    }

    private static int GetFocusedMenuIndex()
    {
        if (FocusedMenuField == null || Main.instance == null)
            return -1;

        try
        {
            return FocusedMenuField.GetValue(Main.instance) is int index ? index : -1;
        }
        catch
        {
            return -1;
        }
    }

    private static List<string> WrapText(DynamicSpriteFont font, string text, float maxWidth, float textScale)
    {
        var result = new List<string>();
        string[] paragraphs = text.Replace("\r\n", "\n").Split('\n');

        for (int paragraphIndex = 0; paragraphIndex < paragraphs.Length; paragraphIndex++)
        {
            string paragraph = paragraphs[paragraphIndex] ?? string.Empty;
            if (paragraph.Length == 0)
            {
                result.Add(string.Empty);
                continue;
            }

            string line = string.Empty;
            for (int characterIndex = 0; characterIndex < paragraph.Length; characterIndex++)
            {
                char character = paragraph[characterIndex];
                string candidate = line + character;
                if (line.Length > 0 && font.MeasureString(candidate).X * textScale > maxWidth)
                {
                    result.Add(line);
                    line = character.ToString();
                }
                else
                {
                    line = candidate;
                }
            }

            if (line.Length > 0)
                result.Add(line);
        }

        while (result.Count > 0 && result[^1].Length == 0)
            result.RemoveAt(result.Count - 1);

        return result;
    }

    private static void DrawBorder(SpriteBatch spriteBatch, Texture2D pixel, Rectangle rectangle, Color color, int thickness)
    {
        thickness = Math.Max(1, thickness);
        spriteBatch.Draw(pixel, new Rectangle(rectangle.X, rectangle.Y, rectangle.Width, thickness), color);
        spriteBatch.Draw(pixel, new Rectangle(rectangle.X, rectangle.Bottom - thickness, rectangle.Width, thickness), color);
        spriteBatch.Draw(pixel, new Rectangle(rectangle.X, rectangle.Y, thickness, rectangle.Height), color);
        spriteBatch.Draw(pixel, new Rectangle(rectangle.Right - thickness, rectangle.Y, thickness, rectangle.Height), color);
    }
}
