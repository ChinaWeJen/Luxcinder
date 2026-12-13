#nullable enable
using System;
using Luxcinder.Common.Systems;
using Luxcinder.Core.Renderer;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.IO;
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

    private const string TextKey = "Mods.Luxcinder.Menu.TeamTips";
    private const string LogoHintSeenKey = "LogoHintSeen";
    private const string FallbackZh = "目前模组为测试版本，请携带Hero或者其他调试MOD使用。\n此模组目前不稳定，不建议带入正常游玩。";
    private const string FallbackEn = "This mod is in testing. Please use it with HEROsMod or other debugging mods.\nIt's currently unstable and not recommended for normal play.";

    private float _alpha;
    private float _legacyLanguageHover;
    private MenuButtons _previousMenuButtons;
    private Point _menuMouse;
    private Preferences? _menuPreferences;
    private bool _logoHintSeen;
    private float _logoHintRemaining;

    internal LogoMenuFlyout LogoMenu { get; } = new();
    internal MainMenuCameraMode CameraMode { get; } = new();
    internal bool HighlightLogo => LogoMenu.IsHighlighted(_menuMouse);

    public override void OnModLoad()
    {
        Main.OnPreDraw += InitializeOnHomeScreen;
    }

    private void InitializeOnHomeScreen(GameTime _)
    {
        if (!Program.LoadedEverything || !Main.gameMenu || Main.menuMode != 0)
            return;

        Main.OnPreDraw -= InitializeOnHomeScreen;
        MainMenuUpdateLogOverlay.Load(Mod);
        MainMenuSystemInfo.Load();
        CameraMode.Load(Mod);
        string preferencesPath = Path.Combine(Main.SavePath, "LuxcinderMenu.json");
        _menuPreferences = new Preferences(preferencesPath);
        _logoHintSeen = File.Exists(preferencesPath) && _menuPreferences.Load() && _menuPreferences.Get(LogoHintSeenKey, false);
        On_Main.DrawMenu += DrawMainMenuTeamTip;
    }

    public override void OnModUnload()
    {
        if (Main.dedServ)
            return;

        Main.OnPreDraw -= InitializeOnHomeScreen;
        MainMenuUpdateLogOverlay.Unload();
        MainMenuSystemInfo.Unload();
        CameraMode.Unload();
        On_Main.DrawMenu -= DrawMainMenuTeamTip;
    }

    private void DrawMainMenuTeamTip(On_Main.orig_DrawMenu original, Main main, GameTime gameTime)
    {
        MenuInput input = MenuInput.Read(ref _previousMenuButtons);
        _menuMouse = input.Mouse;
        bool onHome = Main.gameMenu && Main.menuMode == 0;
        var menu = MenuLoader.CurrentMenu as LuxcinderModMenu;
        bool wasCameraMode = CameraMode.IsActive;
        Rectangle cameraButton = CameraMode.Update(input, gameTime.TotalGameTime);
        bool cameraMode = CameraMode.IsActive;
        if (cameraMode && !wasCameraMode)
        {
            MainMenuUpdateLogOverlay.CloseSilently();
            LogoMenu.Reset();
            _logoHintRemaining = 0f;
            _alpha = 0f;
        }

        bool capture = !cameraButton.IsEmpty || (!cameraMode && onHome &&
            (MainMenuUpdateLogOverlay.HandleInput(input, menu) ||
            (!MainMenuUpdateLogOverlay.IsOpen && menu != null && LogoMenu.HandleInput(input))));
        LogoMenu.UpdateLogoMotion((float)gameTime.ElapsedGameTime.TotalSeconds, input.Mouse);
        if (capture)
        {
            Main.mouseX = -10000;
            Main.mouseY = -10000;
            Main.mouseLeftRelease = false;
            Main.mouseRightRelease = false;
        }

        try
        {
            original(main, gameTime);
        }
        finally
        {
            if (capture)
            {
                Main.mouseX = input.Mouse.X;
                Main.mouseY = input.Mouse.Y;
            }
        }

        if (!Main.gameMenu || Main.menuMode != 0)
        {
            MainMenuUpdateLogOverlay.CloseSilently();
            LogoMenu.Reset();
            _logoHintRemaining = 0f;
            _alpha = 0f;
            return;
        }

        menu = MenuLoader.CurrentMenu as LuxcinderModMenu;
        if (menu == null && LogoMenu.HasLogo)
        {
            MainMenuUpdateLogOverlay.CloseSilently();
            LogoMenu.Reset();
            _logoHintRemaining = 0f;
        }

        var split = ModContent.GetInstance<SplitMainMenuSystem>().AppliedLayout;
        if (!CameraMode.IsActive || !cameraButton.IsEmpty)
            DrawMenuControls(Main.spriteBatch, gameTime, input with { Click = input.Click && !capture },
                menu, split != null, cameraButton);
        if (CameraMode.IsActive)
        {
            if (CameraMode.ShowCursor)
                MainMenuUpdateLogOverlay.DrawCursorOnTop(Main.spriteBatch);
            return;
        }

        bool redrawCursor = capture || (menu != null && LogoMenu.CoversCursor(input.Mouse));
        if (MainMenuUpdateLogOverlay.IsOpen)
        {
            _alpha = 0f;
            Rectangle nativeEntries = menu != null ? LogoMenu.NativeEntries : LogoMenuFlyout.GetNativeEntries();
            bool coversCursor = MainMenuUpdateLogOverlay.Draw(Main.spriteBatch, input.Mouse, menu, nativeEntries,
                split != null, (float)gameTime.TotalGameTime.TotalSeconds);
            if (redrawCursor || coversCursor)
                MainMenuUpdateLogOverlay.DrawCursorOnTop(Main.spriteBatch);
            return;
        }

        if (redrawCursor)
            MainMenuUpdateLogOverlay.DrawCursorOnTop(Main.spriteBatch);

        if (menu == null || LogoMenu.IsOpen)
        {
            _alpha = 0f;
            return;
        }

        int focusedMenuIndex = GetFocusedMenuIndex();
        bool hoveringTargetButton = !PlayerInput.UsingGamepad &&
                                    (focusedMenuIndex == SinglePlayerMenuIndex || focusedMenuIndex == MultiplayerMenuIndex);
        _alpha = MathHelper.Lerp(_alpha, hoveringTargetButton ? 1f : 0f, FadeLerp);
        if (_alpha > 0.01f)
            TryDrawTooltip(Main.spriteBatch, _alpha, menu, (float)gameTime.TotalGameTime.TotalSeconds);
    }

    private void DrawMenuControls(SpriteBatch spriteBatch, GameTime time, MenuInput input, LuxcinderModMenu? menu,
        bool split, Rectangle cameraButton)
    {
        bool restoreBatch = SpriteBatchBeginCalledField?.GetValue(spriteBatch) is true;
        if (restoreBatch)
            spriteBatch.End();

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect: null, menu == null ? Matrix.Identity : Main.UIScaleMatrix);
        try
        {
            var batch = new SpriteBatchX(spriteBatch);
            float seconds = (float)time.TotalGameTime.TotalSeconds;
            if (!CameraMode.IsActive)
            {
                if (menu != null)
                    LogoMenu.Draw(batch, time, menu, split, input.Mouse, UpdateLogoHint(time));
                else
                    DrawLanguageButton(batch, input, seconds);
            }

            if (menu != null && !cameraButton.IsEmpty)
                CameraMode.Draw(batch, cameraButton, seconds, menu.SceneLighting);
        }
        finally
        {
            spriteBatch.End();
            if (restoreBatch)
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone, effect: null, Main.UIScaleMatrix);
        }
    }

    private float UpdateLogoHint(GameTime time)
    {
        if (!LogoMenu.HasLogo)
            return 0f;

        if (!_logoHintSeen)
        {
            _logoHintSeen = true;
            _logoHintRemaining = 5f;
            _menuPreferences?.Put(LogoHintSeenKey, true);
            if (_menuPreferences?.Save() == false)
                Mod.Logger.Warn("Could not save the Luxcinder logo hint preference.");
        }

        _logoHintRemaining = LogoMenu.IsOpen ? 0f : Math.Max(0f, _logoHintRemaining - (float)time.ElapsedGameTime.TotalSeconds);
        return Math.Min(1f, _logoHintRemaining);
    }

    private void DrawLanguageButton(SpriteBatchX batch, MenuInput input, float seconds)
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        string text = Language.GetTextValue(MainMenuUpdateLogOverlay.LanguageButtonKey);
        Vector2 size = font.MeasureString(text) * 1.8f;
        const int padding = 28;
        Rectangle viewport = GetViewportBounds();
        int width = (int)MathF.Ceiling(size.X) + padding * 2;
        var bounds = new Rectangle(viewport.Right - width - padding, viewport.Top + padding, width, (int)MathF.Ceiling(size.Y) + 32);
        var mouse = new Point(viewport.Left + (int)MathF.Round(input.Mouse.X * viewport.Width / (float)Math.Max(1, Main.screenWidth)),
            viewport.Top + (int)MathF.Round(input.Mouse.Y * viewport.Height / (float)Math.Max(1, Main.screenHeight)));
        Rectangle hit = bounds;
        hit.Inflate(8, 8);
        bool hovering = hit.Contains(mouse) && !PlayerInput.UsingGamepad;
        _legacyLanguageHover = MathHelper.Lerp(_legacyLanguageHover, hovering ? 1f : 0f, FadeLerp);
        if (hovering && input.Click)
            MainMenuUpdateLogOverlay.Open(MainMenuUpdateLogOverlay.Page.Language);

        float alpha = 0.72f + _legacyLanguageHover * 0.28f;
        SpriteBatch spriteBatch = batch.WrappedSpriteBatch;
        Vector2 textAt = new(bounds.X + padding, bounds.Y + 16);
        MenuSceneLighting.ForWallpaper(0).DrawTextFog(batch, textAt, size, seconds, alpha, hovering);
        Color textColor = Color.Lerp(Color.White * 0.82f, Color.White, _legacyLanguageHover) * alpha;
        spriteBatch.DrawString(font, text, textAt + new Vector2(2f), Color.Black * (0.8f * alpha), 0f, Vector2.Zero, 1.8f, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, text, textAt, textColor, 0f, Vector2.Zero, 1.8f, SpriteEffects.None, 0f);
    }

    private static void TryDrawTooltip(SpriteBatch spriteBatch, float alpha, LuxcinderModMenu? menu, float seconds)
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

            DrawTooltip(spriteBatch, alpha, menu?.SceneLighting ?? MenuSceneLighting.ForWallpaper(0), seconds);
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

    private static void DrawTooltip(SpriteBatch spriteBatch, float alpha, MenuSceneLighting lighting, float seconds)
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
            ModContent.GetInstance<SplitMainMenuSystem>().PlacedEntries
                ? viewport.Top + viewport.Height * 0.77f
                : viewport.Bottom - BottomOffsetPixels);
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

        Color textColor = Color.White * alpha;
        Color shadow = Color.Black * (0.72f * alpha);

        lighting.DrawPanelFog(new SpriteBatchX(spriteBatch), panel, seconds, alpha);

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

    private static string GetLocalizedText()
    {
        string value = Language.GetTextValue(TextKey);
        if (!string.IsNullOrWhiteSpace(value) && !string.Equals(value, TextKey, StringComparison.Ordinal))
            return value;

        return LuxcinderLanguageSystem.CultureName.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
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

}
