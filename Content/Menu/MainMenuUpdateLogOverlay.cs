#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Luxcinder.Common.Systems;
using Luxcinder.Configs;
using Luxcinder.Core.Renderer;
using Luxcinder.VFXLibrary.UIsEffect.Advanced;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace Luxcinder.Content.Menu;

internal static class MainMenuUpdateLogOverlay
{
    private static readonly FieldInfo? SpriteBatchBeginCalledField =
        typeof(SpriteBatch).GetField("beginCalled", BindingFlags.Instance | BindingFlags.NonPublic) ??
        typeof(SpriteBatch).GetField("_beginCalled", BindingFlags.Instance | BindingFlags.NonPublic);

    internal const string LanguageButtonKey = "Mods.Luxcinder.Menu.Language.Button";
    private const string FollowGameKey = "Mods.Luxcinder.Menu.Language.FollowGame";
    private const string UpdateTitleKey = "Mods.Luxcinder.Menu.UpdateLog.Title";
    private const string CloseKey = "Mods.Luxcinder.Menu.UpdateLog.Close";
    private const string UpdateLogKey = "Mods.Luxcinder.Menu.UpdateLog.";
    private const string LogoMenuKey = "Mods.Luxcinder.Menu.LogoMenu.";
    private const float PanelPaddingPixels = 24f;
    private const float HeaderHeightPixels = 54f;
    private const float TextScale = 0.9f;
    private const float LineGapPixels = 4f;
    private const float ScrollStepPixels = 54f;
    private const float ScrollbarWidthPixels = 10f;
    private const float ScrollbarGapPixels = 14f;
    private const float ScrollbarMinThumbPixels = 36f;
    private const float SplitPanelWidthRatio = 0.414f;
    private const float SplitPanelHeightRatio = 0.31f;
    private const float SplitPanelBottomMarginRatio = 0.046f;
    private const float SplitPanelDesignWidth = 768f;
    private const float SplitPanelDesignHeight = 320f;

    private static readonly List<string> WrappedLines = new();

    private static bool _isOpen;
    private static bool _draggingScrollbar;
    private static Page _page;
    private static UpdateSection _updateSection;
    private static UpdateLogLayout _layout;
    private static Point _drawnScreen;
    private static float _renderScale;
    private static bool _saveError;
    private static int _focusedRow;
    private static readonly Dictionary<string, string> UpdateNotes = new();
    private static float _scrollOffset;
    private static float _scrollbarGrabOffset;
    private static string _cachedText = string.Empty;
    private static float _cachedWrapWidth = -1f;
    private static float _cachedTextScale = -1f;

    public static bool IsOpen => _isOpen;

    internal enum Page { Updates, Language, Personalization }
    private enum UpdateSection { History, Community, System }
    private const int UpdateSectionCount = 3;

    private static int UpdateActionCount => _updateSection switch
    {
        UpdateSection.Community => 1,
        UpdateSection.System => MainMenuSystemInfo.ShowPatreon ? 3 : 2,
        _ => 0,
    };
    private static int UpdateLinkCount => _updateSection == UpdateSection.System ? MainMenuSystemInfo.LinkCount : 0;

    private static int OptionCount => _page switch
    {
        Page.Language => LuxcinderLanguageSystem.Languages.Count + 1,
        Page.Personalization => 3,
        _ => 0,
    };

    internal static void Load(Mod mod)
    {
        foreach (var (code, _) in LuxcinderLanguageSystem.Languages)
            UpdateNotes.Add(code, Encoding.UTF8.GetString(mod.GetFileBytes($"Content/Menu/UpdateLogs/{code}.txt")));
    }

    internal static void Unload()
    {
        CloseSilently();
        UpdateNotes.Clear();
        _cachedText = string.Empty;
        WrappedLines.Clear();
    }

    public static void Open(Page page)
    {
        if (_isOpen)
            return;

        _isOpen = true;
        _scrollOffset = 0f;
        _draggingScrollbar = false;
        _saveError = false;
        _page = page;
        _updateSection = UpdateSection.History;
        _focusedRow = page == Page.Updates ? 0 : 1;
        SoundEngine.PlaySound(SoundID.MenuOpen);
    }

    public static void CloseSilently()
    {
        if (!_isOpen)
            return;
        _isOpen = false;
        _draggingScrollbar = false;
        _layout = default;
    }

    public static bool HandleInput(MenuInput input, LuxcinderModMenu? menu)
    {
        if (!_isOpen || _layout.Panel.IsEmpty || _drawnScreen != Main.ScreenSize)
            return false;

        Point mouse = MapMouseToViewport(_layout.Viewport, input.Mouse);
        bool overPanel = !PlayerInput.UsingGamepad && _layout.Panel.Contains(mouse);
        if (input.Click && !overPanel && !_draggingScrollbar)
        {
            Close(playSound: true);
            return false;
        }

        bool capture = (overPanel && input.Click) || _draggingScrollbar || (PlayerInput.UsingGamepad && input.Confirm);
        UpdateLogLayout layout = _layout;
        HandleMenuInput(layout, mouse, input, menu);
        if (_isOpen && _page == Page.Updates)
        {
            float maxScroll = MeasureUpdateLog(layout, _renderScale, out _, out Rectangle thumb);
            bool mouseDown = Main.hasFocus && !PlayerInput.UsingGamepad && Main.mouseLeft;
            if (_focusedRow == 0)
                _scrollOffset += input.Vertical * ScrollStepPixels * _renderScale;
            HandleScrollInput(layout, thumb, maxScroll, mouse, mouseDown, input.Click);
            _scrollOffset = MathHelper.Clamp(_scrollOffset, 0f, maxScroll);
        }

        return capture;
    }

    public static bool Draw(SpriteBatch spriteBatch, Point mouse, LuxcinderModMenu? menu, Rectangle nativeEntries,
        bool split, float seconds)
    {
        Rectangle viewport = GetViewportBounds();
        _drawnScreen = Main.ScreenSize;
        _layout = CreateLayout(viewport, nativeEntries, split, menu != null, out _renderScale);
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float lineHeight = 0f;
        float maxScroll = 0f;
        Rectangle scrollThumb = Rectangle.Empty;
        if (_page == Page.Updates)
            maxScroll = MeasureUpdateLog(_layout, _renderScale, out lineHeight, out scrollThumb);

        Point panelMouse = MapMouseToViewport(viewport, mouse);
        DrawOverlay(spriteBatch, font, _layout, scrollThumb, lineHeight, TextScale * _renderScale, _renderScale,
            maxScroll, panelMouse, menu, seconds);
        return _layout.Panel.Contains(panelMouse) || _draggingScrollbar;
    }

    private static float MeasureUpdateLog(UpdateLogLayout layout, float renderScale, out float lineHeight, out Rectangle scrollThumb)
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float textScale = TextScale * renderScale;
        lineHeight = font.LineSpacing * textScale + LineGapPixels * renderScale;
        string culture = LuxcinderLanguageSystem.CultureName;
        string content = _updateSection switch
        {
            UpdateSection.Community => $"{LuxcinderModMenu.TeamThanksText}\n\n{LuxcinderModMenu.CommunityLinkHint}",
            UpdateSection.System => GetSystemText(),
            _ => UpdateNotes[culture],
        };
        EnsureWrappedLines(font, content, layout.Content.Width, textScale,
            wrapAtWords: culture == LuxcinderLanguageSystem.English);

        float contentHeight = WrappedLines.Count * lineHeight;
        float maxScroll = Math.Max(0f, contentHeight - layout.Content.Height);
        _scrollOffset = MathHelper.Clamp(_scrollOffset, 0f, maxScroll);
        scrollThumb = CalculateScrollThumb(layout.ScrollTrack, layout.Content.Height, contentHeight, maxScroll, renderScale);
        return maxScroll;
    }

    private static void HandleMenuInput(UpdateLogLayout layout, Point mouse, MenuInput input, LuxcinderModMenu? menu)
    {
        if (_page == Page.Updates)
        {
            HandleUpdateInput(layout, mouse, input);
            return;
        }

        int count = OptionCount;
        int direction = input.Tab != 0 ? input.Tab : input.Vertical;
        if (count > 0 && direction != 0)
            _focusedRow = (_focusedRow + direction + count + 1) % (count + 1);

        if (input.Back || (input.Click && layout.CloseButton.Contains(mouse)) || (input.Confirm && _focusedRow == 0))
        {
            Close(playSound: true);
            return;
        }

        for (int i = 0; i < count; i++)
        {
            if (!(input.Click && layout.GetOption(i, count).Contains(mouse)) && !(input.Confirm && _focusedRow == i + 1))
                continue;

            _focusedRow = i + 1;
            if (_page == Page.Language)
            {
                string selection = i == 0 ? LuxcinderLanguageSystem.FollowGame : LuxcinderLanguageSystem.Languages[i - 1].Code;
                Main.QueueMainThreadAction(() => LuxcinderLanguageSystem.Select(selection));
                SoundEngine.PlaySound(SoundID.MenuTick);
            }
            else if (menu != null)
            {
                switch (i)
                {
                    case 0: menu.TrySwitchTheme(); break;
                    case 1: menu.SwitchMusic(); break;
                    case 2: ToggleSplitLayout(menu); break;
                }
            }
            return;
        }
    }

    private static void HandleUpdateInput(UpdateLogLayout layout, Point mouse, MenuInput input)
    {
        if (input.Back || (input.Click && layout.CloseButton.Contains(mouse)))
        {
            Close(playSound: true);
            return;
        }

        int section = (int)_updateSection;
        if (input.Horizontal != 0)
            section = (section + input.Horizontal + UpdateSectionCount) % UpdateSectionCount;
        for (int i = 0; input.Click && i < UpdateSectionCount; i++)
        {
            if (layout.GetUpdateTab(i).Contains(mouse))
                section = i;
        }

        if (section != (int)_updateSection)
        {
            _updateSection = (UpdateSection)section;
            _focusedRow = 0;
            _scrollOffset = 0f;
            _draggingScrollbar = false;
            SoundEngine.PlaySound(SoundID.MenuTick);
            return;
        }

        int count = UpdateActionCount;
        int linkCount = UpdateLinkCount;
        int focusCount = count + linkCount + 1;
        int direction = PlayerInput.UsingGamepad && _focusedRow > 0 ? input.Vertical : input.Tab;
        if (direction != 0)
            _focusedRow = (_focusedRow + direction + focusCount) % focusCount;
        if (input.Confirm && _focusedRow == 0)
        {
            if (PlayerInput.UsingGamepad && focusCount > 1)
                _focusedRow = 1;
            else
                Close(playSound: true);
            return;
        }

        for (int i = 0; i < count; i++)
        {
            if (!(input.Click && layout.GetUpdateAction(i, count).Contains(mouse)) &&
                !(input.Confirm && _focusedRow == i + 1))
                continue;
            if (!CanUseUpdateAction(i))
                return;

            if (_updateSection == UpdateSection.Community)
                LuxcinderModMenu.CopyCommunityGroupNumber();
            else if (i == 0)
                MainMenuSystemInfo.OpenVersionInfo();
            else if (i == 1)
                MainMenuSystemInfo.OpenNews();
            else
                MainMenuSystemInfo.OpenPatreon();

            SoundEngine.PlaySound(SoundID.MenuTick);
            return;
        }

        for (int i = 0; i < linkCount; i++)
        {
            if ((input.Click && layout.GetUpdateLink(i, linkCount).Contains(mouse)) ||
                (input.Confirm && _focusedRow == count + i + 1))
            {
                SoundEngine.PlaySound(SoundID.MenuTick);
                Utils.OpenToURL(MainMenuSystemInfo.GetLink(i).LinkUrl);
                return;
            }
        }
    }

    private static bool CanUseUpdateAction(int index) =>
        _updateSection != UpdateSection.System || index != 1 || MainMenuSystemInfo.HasNewsLink;

    private static string GetSystemText()
    {
        string text = $"{MainMenuSystemInfo.GetVersionText()}\n\n{MainMenuSystemInfo.GetNewsText()}";
        return MainMenuSystemInfo.ShowPatreon ? $"{text}\n\n{MainMenuSystemInfo.GetPatreonText()}" : text;
    }

    private static void ToggleSplitLayout(LuxcinderModMenu menu)
    {
        LuxcinderClientConfig active = LuxcinderClientConfig.Instance;
        var pending = (LuxcinderClientConfig)ConfigManager.GeneratePopulatedClone(active);
        pending.UseSplitMainMenu = !active.UseSplitMainMenu;
        try
        {
            _saveError = active.SaveChanges(pending, silent: true) != ConfigSaveResult.Success;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _saveError = true;
            menu.Mod.Logger.Warn("Could not save the main menu layout preference.", error);
        }

        SoundEngine.PlaySound(_saveError ? SoundID.MenuClose : SoundID.MenuTick);
    }

    private static void HandleScrollInput(
        UpdateLogLayout layout,
        Rectangle scrollThumb,
        float maxScroll,
        Point mouse,
        bool mouseDown,
        bool mousePressed)
    {

        int wheelDelta = PlayerInput.ScrollWheelDeltaForUI;
        if (wheelDelta != 0 && layout.Panel.Contains(mouse))
        {
            _scrollOffset -= wheelDelta / 120f * ScrollStepPixels;
            PlayerInput.ScrollWheelDeltaForUI = 0;
        }

        if (maxScroll > 0f && mousePressed)
        {
            if (scrollThumb.Contains(mouse))
            {
                _draggingScrollbar = true;
                _scrollbarGrabOffset = mouse.Y - scrollThumb.Y;
            }
            else if (layout.ScrollTrack.Contains(mouse))
            {
                _draggingScrollbar = true;
                _scrollbarGrabOffset = scrollThumb.Height * 0.5f;
                SetScrollFromMouse(layout.ScrollTrack, scrollThumb.Height, mouse.Y, maxScroll);
            }
        }

        if (_draggingScrollbar)
        {
            if (mouseDown)
                SetScrollFromMouse(layout.ScrollTrack, scrollThumb.Height, mouse.Y, maxScroll);
            else
                _draggingScrollbar = false;
        }
    }

    private static void SetScrollFromMouse(Rectangle track, int thumbHeight, int mouseY, float maxScroll)
    {
        float movableHeight = Math.Max(1f, track.Height - thumbHeight);
        float thumbTop = mouseY - track.Y - _scrollbarGrabOffset;
        float progress = MathHelper.Clamp(thumbTop / movableHeight, 0f, 1f);
        _scrollOffset = progress * maxScroll;
    }

    private static void Close(bool playSound)
    {
        CloseSilently();
        if (playSound)
            SoundEngine.PlaySound(SoundID.MenuClose);
    }

    private static void DrawOverlay(
        SpriteBatch spriteBatch,
        DynamicSpriteFont font,
        UpdateLogLayout layout,
        Rectangle scrollThumb,
        float lineHeight,
        float textScale,
        float renderScale,
        float maxScroll,
        Point mouse,
        LuxcinderModMenu? menu,
        float seconds)
    {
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

            var batch = new SpriteBatchX(spriteBatch);
            MenuSceneLighting lighting = menu?.SceneLighting ?? MenuSceneLighting.ForWallpaper(0);
            lighting.DrawPanelFog(batch, layout.Panel, seconds);
            void Button(Rectangle bounds, string label, bool selected = false, bool focused = false,
                bool enabled = true, float scaleFactor = 0.82f) =>
                DrawButton(batch, font, bounds, label, mouse, renderScale, seconds, lighting, selected, focused, enabled, scaleFactor);

            string title = Language.GetTextValue(_page switch
            {
                Page.Language => LogoMenuKey + "Language",
                Page.Personalization => LogoMenuKey + "Personalization",
                _ => UpdateTitleKey,
            });
            Vector2 titleSize = font.MeasureString(title);
            float titleScale = Math.Min(1.15f * renderScale,
                Math.Max(1, layout.CloseButton.Left - layout.Content.Left - 8) / Math.Max(1f, titleSize.X));
            Vector2 titlePosition = new(
                layout.Content.Left,
                layout.CloseButton.Center.Y - titleSize.Y * titleScale * 0.5f);
            DrawTextWithShadow(spriteBatch, font, title, titlePosition, Color.White, titleScale, renderScale);
            Button(layout.CloseButton, Language.GetTextValue(CloseKey), focused: _focusedRow == 0);
            if (_page == Page.Language)
            {
                var languages = LuxcinderLanguageSystem.Languages;
                string selected = LuxcinderLanguageSystem.Selection;
                Button(layout.GetOption(0, OptionCount), Language.GetTextValue(FollowGameKey),
                    selected == LuxcinderLanguageSystem.FollowGame, focused: _focusedRow == 1);
                for (int i = 0; i < languages.Count; i++)
                    Button(layout.GetOption(i + 1, OptionCount), languages[i].Name,
                        selected == languages[i].Code, focused: _focusedRow == i + 2);
                return;
            }

            if (_page == Page.Personalization)
            {
                bool split = LuxcinderClientConfig.Instance.UseSplitMainMenu;
                for (int i = 0; i < OptionCount; i++)
                {
                    string label = Language.GetTextValue(i switch
                    {
                        0 => "Mods.Luxcinder.Menu.ChangeBackground",
                        1 => "Mods.Luxcinder.Menu.ChangeMusic",
                        _ => LogoMenuKey + (split ? "LayoutOn" : "LayoutOff"),
                    });
                    Button(layout.GetOption(i, OptionCount), label, focused: _focusedRow == i + 1,
                        enabled: i != 0 || menu?.IsThemeTransitioning != true, scaleFactor: TextScale);
                }

                if (_saveError)
                {
                    string message = Language.GetTextValue(LogoMenuKey + "SaveFailed");
                    float errorScale = Math.Min(textScale, layout.Content.Width / Math.Max(1f, font.MeasureString(message).X));
                    DrawTextWithShadow(spriteBatch, font, message, new Vector2(layout.Content.Left, layout.Content.Bottom + 3),
                        new Color(255, 187, 143), errorScale, renderScale);
                }
                return;
            }

            for (int i = 0; i < UpdateSectionCount; i++)
            {
                string label = Language.GetTextValue(UpdateLogKey + ((UpdateSection)i).ToString());
                Button(layout.GetUpdateTab(i), label,
                    selected: i == (int)_updateSection);
            }

            int actionCount = UpdateActionCount;
            for (int i = 0; i < actionCount; i++)
            {
                string label = _updateSection == UpdateSection.Community
                    ? LuxcinderModMenu.CommunityLinkText
                    : i switch
                    {
                        0 => MainMenuSystemInfo.VersionActionLabel,
                        1 => Language.GetTextValue(UpdateLogKey + "OpenNews"),
                        _ => "Patreon",
                    };
                Button(layout.GetUpdateAction(i, actionCount), label, focused: _focusedRow == i + 1, enabled: CanUseUpdateAction(i));
            }

            DrawUpdateLinks(batch, font, layout, mouse, renderScale, actionCount, seconds, lighting);

            float cursorY = layout.Content.Top - _scrollOffset;
            float textHeight = font.LineSpacing * textScale;
            for (int i = 0; i < WrappedLines.Count; i++)
            {
                string line = WrappedLines[i];
                if (cursorY >= layout.Content.Top &&
                    cursorY + textHeight <= layout.Content.Bottom &&
                    line.Length > 0)
                {
                    Vector2 position = new(layout.Content.Left, cursorY);
                    bool heading = i == 0 || (line.Length > 1 && line[0] == 'v' && char.IsAsciiDigit(line[1]));
                    Color textColor = heading ? new Color(255, 219, 151) : Color.White * 0.94f;
                    DrawTextWithShadow(spriteBatch, font, line, position, textColor, textScale, renderScale);
                }

                cursorY += lineHeight;
                if (cursorY > layout.Content.Bottom + lineHeight)
                    break;
            }

            UIFogEffect.DrawScrollbar(batch, layout.ScrollTrack, scrollThumb, seconds, maxScroll > 0f, _draggingScrollbar);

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

    private static void DrawUpdateLinks(SpriteBatchX batch, DynamicSpriteFont font,
        UpdateLogLayout layout, Point mouse, float scale, int actionCount, float seconds, MenuSceneLighting lighting)
    {
        int count = UpdateLinkCount;
        for (int i = 0; i < count; i++)
        {
            var link = MainMenuSystemInfo.GetLink(i);
            Rectangle bounds = layout.GetUpdateLink(i, count);
            bool hovered = _focusedRow == actionCount + i + 1 ||
                (!PlayerInput.UsingGamepad && bounds.Contains(mouse));
            Texture2D icon = link.Image.Value;
            Rectangle frame = (hovered ? link.FrameWehnSelected : null) ?? link.FrameWhenNotSelected ?? icon.Bounds;
            Vector2 size = frame.Size();
            // Use the native size whenever it fits, and constrain oversized frames to their cell.
            int width = Math.Max(1, Math.Min(bounds.Width - 2, frame.Width));
            int height = Math.Max(1, Math.Min(bounds.Height - 2, frame.Height));
            if (width == frame.Width && height == frame.Height)
                batch.Draw(icon, bounds.Center.ToVector2(), frame, Color.White, 0f, size * 0.5f, 1f, SpriteEffects.None, 0f);
            else
            {
                float fit = Math.Min(width / size.X, height / size.Y);
                width = Math.Max(1, (int)(size.X * fit));
                height = Math.Max(1, (int)(size.Y * fit));
                var destination = new Rectangle(bounds.Center.X - width / 2, bounds.Center.Y - height / 2, width, height);
                batch.Draw(icon, destination, frame, Color.White);
            }
            if (hovered)
            {
                string label = Language.GetTextValue(link.TooltipTextKey);
                Rectangle tooltip = layout.LinkLabel;
                DrawButton(batch, font, tooltip, label, Point.Zero, scale, seconds, lighting);
            }
        }
    }

    private static void DrawButton(
        SpriteBatchX batch,
        DynamicSpriteFont font,
        Rectangle bounds,
        string label,
        Point mouse,
        float renderScale,
        float seconds,
        MenuSceneLighting lighting,
        bool selected = false,
        bool focused = false,
        bool enabled = true,
        float scaleFactor = 0.82f)
    {
        bool hovering = enabled && !PlayerInput.UsingGamepad && bounds.Contains(mouse);
        Vector2 size = font.MeasureString(label);
        float textScale = Math.Min(scaleFactor * renderScale, Math.Min(
            Math.Max(1, bounds.Width - 8) / Math.Max(1f, size.X),
            Math.Max(1, bounds.Height - 4) / Math.Max(1f, size.Y)));
        Vector2 textPosition = bounds.Center.ToVector2() - size * textScale * 0.5f;
        Color color = selected ? new Color(255, 219, 151) : Color.White;
        lighting.DrawTextFog(batch, textPosition, size * textScale, seconds, enabled ? 0.78f : 0.35f,
            selected || (enabled && (focused || hovering)));
        DrawTextWithShadow(batch.WrappedSpriteBatch, font, label, textPosition, enabled ? color : color * 0.45f, textScale, renderScale);
    }

    private static UpdateLogLayout CreateLayout(Rectangle viewport, Rectangle nativeEntries, bool split,
        bool modMenu, out float renderScale)
    {
        const int margin = 12;
        int left = viewport.Left + margin;
        int right = viewport.Right - margin;
        int top = viewport.Top + margin;
        int bottom = viewport.Bottom - margin;
        if (split)
        {
            bottom = viewport.Bottom - Math.Max(margin, (int)MathF.Round(viewport.Height * SplitPanelBottomMarginRatio));
            int nativeBottom = MapMouseToViewport(viewport, new Point(0, nativeEntries.Bottom)).Y;
            top = Math.Min(bottom - 1, Math.Max(top, nativeBottom + margin));
        }
        else if (modMenu)
        {
            int nativeLeft = MapMouseToViewport(viewport, nativeEntries.Location).X;
            right = Math.Min(viewport.Left + (int)(viewport.Width * 0.36f),
                nativeEntries.IsEmpty ? right : nativeLeft - margin);
        }
        else
        {
            int nativeRight = MapMouseToViewport(viewport, new Point(nativeEntries.Right, 0)).X;
            left = Math.Max(viewport.Right - (int)(viewport.Width * 0.36f), nativeRight + margin);
            top += 76;
        }

        int availableWidth = Math.Max(1, right - left);
        int availableHeight = Math.Max(1, bottom - top);
        Rectangle panel;
        if (split)
        {
            int width = Math.Clamp((int)MathF.Round(viewport.Width * SplitPanelWidthRatio), 1, availableWidth);
            int height = Math.Clamp((int)MathF.Round(viewport.Height * SplitPanelHeightRatio), 1, availableHeight);
            renderScale = Math.Min(width / SplitPanelDesignWidth, height / SplitPanelDesignHeight);
            panel = new Rectangle(left + (availableWidth - width) / 2, bottom - height, width, height);
        }
        else
        {
            int preferredWidth = _page == Page.Updates ? 560 : 390;
            int preferredHeight = _page switch
            {
                Page.Updates => 480,
                Page.Language => 300,
                _ => 250,
            };
            float requestedScale = MathHelper.Clamp(Main.UIScale, 0.75f, 1.3f);
            if (modMenu)
                requestedScale = Math.Max(requestedScale, viewport.Height / 1080f);

            int width = Math.Clamp((int)MathF.Round(preferredWidth * requestedScale), 1, availableWidth);
            int height = Math.Clamp((int)MathF.Round(preferredHeight * requestedScale), 1, availableHeight);
            renderScale = Math.Min(requestedScale, Math.Min(width / 340f, height / preferredHeight));
            panel = new Rectangle(modMenu ? left : right - width, top + (availableHeight - height) / 2, width, height);
        }

        int padding = Math.Max(2, (int)MathF.Round(PanelPaddingPixels * renderScale));
        int headerHeight = Math.Max(4, (int)MathF.Round(HeaderHeightPixels * renderScale));
        int scrollWidth = Math.Max(2, (int)MathF.Round(ScrollbarWidthPixels * renderScale));
        int scrollGap = Math.Max(2, (int)MathF.Round(ScrollbarGapPixels * renderScale));
        int closeWidth = Math.Max(1, Math.Min(panel.Width / 4, (int)MathF.Round(68f * renderScale)));
        int buttonY = panel.Top + Math.Max(1, (int)MathF.Round(12f * renderScale));
        int buttonHeight = Math.Max(1, (int)MathF.Round(32f * renderScale));
        var closeButton = new Rectangle(panel.Right - padding - closeWidth, buttonY, closeWidth, buttonHeight);
        Rectangle updateTabs = Rectangle.Empty;
        Rectangle updateActions = Rectangle.Empty;
        Rectangle updateLinks = Rectangle.Empty;
        Rectangle linkLabel = Rectangle.Empty;
        int contentTop = panel.Top + headerHeight;
        int contentBottom = panel.Bottom - padding;
        if (_page == Page.Updates)
        {
            int rowWidth = Math.Max(1, panel.Width - 2 * padding);
            updateTabs = new Rectangle(panel.Left + padding, contentTop, rowWidth, buttonHeight);
            contentTop = updateTabs.Bottom + scrollGap;
            if (UpdateActionCount > 0)
            {
                updateActions = new Rectangle(panel.Left + padding, contentBottom - buttonHeight, rowWidth, buttonHeight);
                contentBottom = updateActions.Top - scrollGap;
            }
            if (UpdateLinkCount > 0)
            {
                int iconHeight = buttonHeight;
                updateLinks = new Rectangle(panel.Left + padding, contentBottom - iconHeight, rowWidth * 2 / 3, iconHeight);
                linkLabel = new Rectangle(updateLinks.Right, updateLinks.Top, rowWidth - updateLinks.Width, iconHeight);
                contentBottom = updateLinks.Top - scrollGap;
            }
        }
        if (_page == Page.Personalization)
            contentBottom -= padding;

        var content = new Rectangle(
            panel.Left + padding,
            contentTop,
            Math.Max(1, panel.Width - padding * 2 - (_page == Page.Updates ? scrollGap + scrollWidth : 0)),
            Math.Max(1, contentBottom - contentTop));
        var scrollTrack = new Rectangle(panel.Right - padding - scrollWidth, content.Top, scrollWidth, content.Height);

        return new UpdateLogLayout(viewport, panel, content, scrollTrack, closeButton, updateTabs, updateActions, updateLinks, linkLabel);
    }

    private static Rectangle CalculateScrollThumb(
        Rectangle track,
        float viewportHeight,
        float contentHeight,
        float maxScroll,
        float renderScale)
    {
        float visibleRatio = contentHeight <= 0f ? 1f : MathHelper.Clamp(viewportHeight / contentHeight, 0f, 1f);
        int minThumb = Math.Min(track.Height, Math.Max(12, (int)MathF.Round(ScrollbarMinThumbPixels * renderScale)));
        int thumbHeight = Math.Clamp((int)MathF.Round(track.Height * visibleRatio), minThumb, track.Height);
        float progress = maxScroll <= 0f ? 0f : MathHelper.Clamp(_scrollOffset / maxScroll, 0f, 1f);
        int top = track.Y + (int)MathF.Round((track.Height - thumbHeight) * progress);
        return new Rectangle(track.X, top, track.Width, thumbHeight);
    }

    private static void EnsureWrappedLines(
        DynamicSpriteFont font,
        string text,
        float wrapWidth,
        float textScale,
        bool wrapAtWords)
    {
        if (string.Equals(_cachedText, text, StringComparison.Ordinal) &&
            Math.Abs(_cachedWrapWidth - wrapWidth) < 0.5f &&
            Math.Abs(_cachedTextScale - textScale) < 0.001f)
        {
            return;
        }

        _cachedText = text;
        _cachedWrapWidth = wrapWidth;
        _cachedTextScale = textScale;
        WrappedLines.Clear();

        string[] paragraphs = text.Replace("\r\n", "\n").Split('\n');
        foreach (string paragraph in paragraphs)
        {
            if (paragraph.Length == 0)
            {
                WrappedLines.Add(string.Empty);
                continue;
            }

            string line = string.Empty;
            foreach (char character in paragraph)
            {
                string candidate = line + character;
                if (line.Length > 0 && font.MeasureString(candidate).X * textScale > wrapWidth)
                {
                    int wordBreak = wrapAtWords ? candidate.LastIndexOf(' ') : -1;
                    if (wordBreak > 2)
                    {
                        WrappedLines.Add(candidate[..wordBreak]);
                        line = candidate[(wordBreak + 1)..];
                    }
                    else
                    {
                        WrappedLines.Add(line);
                        line = character.ToString();
                    }
                }
                else
                {
                    line = candidate;
                }
            }

            if (line.Length > 0)
                WrappedLines.Add(line);
        }
    }

    private static void DrawTextWithShadow(
        SpriteBatch spriteBatch,
        DynamicSpriteFont font,
        string text,
        Vector2 position,
        Color color,
        float scale,
        float renderScale)
    {
        spriteBatch.DrawString(font, text, position + Vector2.One * renderScale, Color.Black * 0.78f, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, text, position, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
    }

    internal static void DrawCursorOnTop(SpriteBatch spriteBatch)
    {
        bool cursorBatchStarted = false;
        try
        {
            bool beginCalled = SpriteBatchBeginCalledField?.GetValue(spriteBatch) is true;
            if (!beginCalled)
            {
                spriteBatch.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.LinearClamp,
                    DepthStencilState.None,
                    RasterizerState.CullNone,
                    effect: null,
                    Main.UIScaleMatrix);
                cursorBatchStarted = true;
            }

            Main.DrawCursor(Main.DrawThickCursor(), false);
        }
        finally
        {
            if (cursorBatchStarted)
            {
                try { spriteBatch.End(); }
                catch { }
            }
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

    private static Point MapMouseToViewport(Rectangle viewport, Point position)
    {
        float screenWidth = Math.Max(1, Main.screenWidth);
        float screenHeight = Math.Max(1, Main.screenHeight);
        float x = viewport.Left + position.X * (viewport.Width / screenWidth);
        float y = viewport.Top + position.Y * (viewport.Height / screenHeight);
        return new Point((int)MathF.Round(x), (int)MathF.Round(y));
    }

    private readonly struct UpdateLogLayout
    {
        public readonly Rectangle Viewport;
        public readonly Rectangle Panel;
        public readonly Rectangle Content;
        public readonly Rectangle ScrollTrack;
        public readonly Rectangle CloseButton;
        private readonly Rectangle _updateTabs;
        private readonly Rectangle _updateActions;
        private readonly Rectangle _updateLinks;
        public readonly Rectangle LinkLabel;

        public UpdateLogLayout(
            Rectangle viewport,
            Rectangle panel,
            Rectangle content,
            Rectangle scrollTrack,
            Rectangle closeButton,
            Rectangle updateTabs,
            Rectangle updateActions,
            Rectangle updateLinks,
            Rectangle linkLabel)
        {
            Viewport = viewport;
            Panel = panel;
            Content = content;
            ScrollTrack = scrollTrack;
            CloseButton = closeButton;
            _updateTabs = updateTabs;
            _updateActions = updateActions;
            _updateLinks = updateLinks;
            LinkLabel = linkLabel;
        }

        public Rectangle GetUpdateTab(int index) => GetHorizontalButton(_updateTabs, index, UpdateSectionCount);
        public Rectangle GetUpdateAction(int index, int count) => GetHorizontalButton(_updateActions, index, count);
        public Rectangle GetUpdateLink(int index, int count) => GetHorizontalButton(_updateLinks, index, count);

        private static Rectangle GetHorizontalButton(Rectangle row, int index, int count)
        {
            int cellWidth = Math.Max(1, row.Width / count);
            int gap = Math.Min(6, cellWidth / 8);
            return new Rectangle(row.Left + cellWidth * index, row.Top, cellWidth - gap, row.Height);
        }

        public Rectangle GetOption(int index, int count)
        {
            int rowHeight = Math.Max(1, Content.Height / count);
            int gap = Math.Min(8, rowHeight / 5);
            return new Rectangle(Content.X, Content.Y + rowHeight * index + gap, Content.Width, rowHeight - gap);
        }
    }
}
