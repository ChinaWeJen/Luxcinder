#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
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

namespace Luxcinder.Content.Menu;

internal static class MainMenuUpdateLogOverlay
{
    private static readonly FieldInfo? SpriteBatchBeginCalledField =
        typeof(SpriteBatch).GetField("beginCalled", BindingFlags.Instance | BindingFlags.NonPublic) ??
        typeof(SpriteBatch).GetField("_beginCalled", BindingFlags.Instance | BindingFlags.NonPublic);

    private const string TitleKey = "Mods.Luxcinder.Menu.UpdateLog.Title";
    private const string CloseKey = "Mods.Luxcinder.Menu.UpdateLog.Close";
    private const string ContentKey = "Mods.Luxcinder.Menu.UpdateLog.Content";
    private const float PanelWidthRatio = 0.72f;
    private const float PanelHeightRatio = 0.78f;
    private const float PanelMaxWidthPixels = 1100f;
    private const float PanelMaxHeightPixels = 820f;
    private const float PanelMinWidthPixels = 440f;
    private const float PanelMinHeightPixels = 340f;
    private const float PanelPaddingPixels = 24f;
    private const float HeaderHeightPixels = 54f;
    private const float TextScale = 0.9f;
    private const float LineGapPixels = 4f;
    private const float ScrollStepPixels = 54f;
    private const float ScrollbarWidthPixels = 10f;
    private const float ScrollbarGapPixels = 14f;
    private const float ScrollbarMinThumbPixels = 36f;

    private static readonly List<string> WrappedLines = new();

    private static bool _isOpen;
    private static bool _mouseWasDown;
    private static bool _escapeWasDown;
    private static bool _draggingScrollbar;
    private static float _scrollOffset;
    private static float _scrollbarGrabOffset;
    private static string _cachedText = string.Empty;
    private static float _cachedWrapWidth = -1f;
    private static float _cachedTextScale = -1f;

    public static bool IsOpen => _isOpen;

    public static void Open()
    {
        if (_isOpen)
            return;

        _isOpen = true;
        _scrollOffset = 0f;
        _draggingScrollbar = false;
        _mouseWasDown = Main.mouseLeft;
        _escapeWasDown = Main.keyState.IsKeyDown(Keys.Escape);
        Main.blockMouse = true;
        Main.mouseLeftRelease = false;
        SoundEngine.PlaySound(SoundID.MenuOpen);
    }

    public static void CloseSilently()
    {
        _isOpen = false;
        _draggingScrollbar = false;
        Main.blockMouse = false;
    }

    public static void Draw(SpriteBatch spriteBatch)
    {
        if (!_isOpen || spriteBatch == null)
            return;

        Rectangle viewport = GetViewportBounds();
        float renderScale = MathHelper.Clamp(Main.UIScale, 0.75f, 2.5f);
        UpdateLogLayout layout = CreateLayout(viewport, renderScale);
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        string content = GetText(ContentKey, GetFallbackContentZh(), GetFallbackContentEn());
        float textScale = TextScale * renderScale;
        EnsureWrappedLines(font, content, layout.Content.Width, textScale);

        float lineHeight = font.LineSpacing * textScale + LineGapPixels * renderScale;
        float contentHeight = WrappedLines.Count * lineHeight;
        float maxScroll = Math.Max(0f, contentHeight - layout.Content.Height);
        _scrollOffset = MathHelper.Clamp(_scrollOffset, 0f, maxScroll);

        Rectangle scrollThumb = CalculateScrollThumb(layout.ScrollTrack, layout.Content.Height, contentHeight, maxScroll);
        HandleInput(viewport, layout, scrollThumb, maxScroll);
        if (!_isOpen)
            return;

        _scrollOffset = MathHelper.Clamp(_scrollOffset, 0f, maxScroll);
        scrollThumb = CalculateScrollThumb(layout.ScrollTrack, layout.Content.Height, contentHeight, maxScroll);
        DrawOverlay(spriteBatch, font, layout, scrollThumb, lineHeight, textScale, renderScale, maxScroll);
        DrawCursorOnTop(spriteBatch);

        Main.blockMouse = true;
        Main.mouseLeftRelease = false;
    }

    private static void HandleInput(
        Rectangle viewport,
        UpdateLogLayout layout,
        Rectangle scrollThumb,
        float maxScroll)
    {
        Point mouse = MapMouseToViewport(viewport);
        bool mouseDown = Main.hasFocus && Main.mouseLeft;
        bool mousePressed = mouseDown && !_mouseWasDown;

        bool escapeDown = Main.keyState.IsKeyDown(Keys.Escape);
        if (escapeDown && !_escapeWasDown)
        {
            Close(playSound: true);
            _escapeWasDown = escapeDown;
            _mouseWasDown = mouseDown;
            return;
        }
        _escapeWasDown = escapeDown;

        int wheelDelta = PlayerInput.ScrollWheelDeltaForUI;
        if (wheelDelta != 0 && layout.Panel.Contains(mouse))
        {
            _scrollOffset -= wheelDelta / 120f * ScrollStepPixels;
            PlayerInput.ScrollWheelDeltaForUI = 0;
        }

        if (mousePressed && layout.CloseButton.Contains(mouse))
        {
            Close(playSound: true);
            _mouseWasDown = mouseDown;
            return;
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

        _mouseWasDown = mouseDown;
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
        _isOpen = false;
        _draggingScrollbar = false;
        Main.blockMouse = false;
        Main.mouseLeftRelease = false;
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
        float maxScroll)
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

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            spriteBatch.Draw(pixel, layout.Viewport, Color.Black * 0.72f);
            spriteBatch.Draw(pixel, layout.Panel, new Color(20, 16, 28) * 0.97f);
            DrawBorder(spriteBatch, pixel, layout.Panel, new Color(210, 178, 110), Math.Max(1, (int)MathF.Round(2f * renderScale)));

            string title = GetText(TitleKey, "Luxcinder 更新情况", "Luxcinder Updates");
            float titleScale = 1.15f * renderScale;
            Vector2 titleSize = font.MeasureString(title) * titleScale;
            Vector2 titlePosition = new(
                layout.Panel.Center.X - titleSize.X * 0.5f,
                layout.Panel.Top + PanelPaddingPixels * renderScale * 0.62f);
            DrawTextWithShadow(spriteBatch, font, title, titlePosition, Color.White, titleScale, renderScale);

            bool closeHovered = layout.CloseButton.Contains(MapMouseToViewport(layout.Viewport));
            Color closeBackground = closeHovered ? new Color(84, 62, 98) : new Color(54, 41, 68);
            spriteBatch.Draw(pixel, layout.CloseButton, closeBackground);
            DrawBorder(spriteBatch, pixel, layout.CloseButton, new Color(180, 151, 105), Math.Max(1, (int)MathF.Round(renderScale)));
            string closeText = GetText(CloseKey, "关闭", "Close");
            float closeScale = 0.82f * renderScale;
            Vector2 closeSize = font.MeasureString(closeText) * closeScale;
            Vector2 closePosition = new(
                layout.CloseButton.Center.X - closeSize.X * 0.5f,
                layout.CloseButton.Center.Y - closeSize.Y * 0.5f);
            DrawTextWithShadow(spriteBatch, font, closeText, closePosition, Color.White, closeScale, renderScale);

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
                    DrawTextWithShadow(spriteBatch, font, line, position, Color.White * 0.94f, textScale, renderScale);
                }

                cursorY += lineHeight;
                if (cursorY > layout.Content.Bottom + lineHeight)
                    break;
            }

            spriteBatch.Draw(pixel, layout.ScrollTrack, new Color(8, 7, 12) * 0.82f);
            Color thumbColor = _draggingScrollbar
                ? new Color(255, 222, 135)
                : maxScroll > 0f ? new Color(184, 154, 211) : new Color(90, 78, 105);
            spriteBatch.Draw(pixel, scrollThumb, thumbColor);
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

    private static UpdateLogLayout CreateLayout(Rectangle viewport, float renderScale)
    {
        float panelWidth = MathHelper.Clamp(
            viewport.Width * PanelWidthRatio,
            Math.Min(PanelMinWidthPixels * renderScale, viewport.Width - 24f),
            Math.Min(PanelMaxWidthPixels * renderScale, viewport.Width - 24f));
        float panelHeight = MathHelper.Clamp(
            viewport.Height * PanelHeightRatio,
            Math.Min(PanelMinHeightPixels * renderScale, viewport.Height - 24f),
            Math.Min(PanelMaxHeightPixels * renderScale, viewport.Height - 24f));
        var panel = new Rectangle(
            (int)MathF.Round(viewport.Center.X - panelWidth * 0.5f),
            (int)MathF.Round(viewport.Center.Y - panelHeight * 0.5f),
            Math.Max(1, (int)MathF.Round(panelWidth)),
            Math.Max(1, (int)MathF.Round(panelHeight)));

        int padding = Math.Max(12, (int)MathF.Round(PanelPaddingPixels * renderScale));
        int headerHeight = Math.Max(42, (int)MathF.Round(HeaderHeightPixels * renderScale));
        int scrollWidth = Math.Max(7, (int)MathF.Round(ScrollbarWidthPixels * renderScale));
        int scrollGap = Math.Max(8, (int)MathF.Round(ScrollbarGapPixels * renderScale));
        var closeButton = new Rectangle(
            panel.Right - padding - Math.Max(70, (int)MathF.Round(76f * renderScale)),
            panel.Top + Math.Max(10, (int)MathF.Round(12f * renderScale)),
            Math.Max(70, (int)MathF.Round(76f * renderScale)),
            Math.Max(30, (int)MathF.Round(34f * renderScale)));
        var scrollTrack = new Rectangle(
            panel.Right - padding - scrollWidth,
            panel.Top + headerHeight,
            scrollWidth,
            Math.Max(1, panel.Height - headerHeight - padding));
        var content = new Rectangle(
            panel.Left + padding,
            panel.Top + headerHeight,
            Math.Max(1, panel.Width - padding * 2 - scrollGap - scrollWidth),
            Math.Max(1, panel.Height - headerHeight - padding));

        return new UpdateLogLayout(viewport, panel, content, scrollTrack, closeButton);
    }

    private static Rectangle CalculateScrollThumb(
        Rectangle track,
        float viewportHeight,
        float contentHeight,
        float maxScroll)
    {
        float visibleRatio = contentHeight <= 0f ? 1f : MathHelper.Clamp(viewportHeight / contentHeight, 0f, 1f);
        int minThumb = Math.Min(track.Height, Math.Max(12, (int)MathF.Round(ScrollbarMinThumbPixels * Main.UIScale)));
        int thumbHeight = Math.Clamp((int)MathF.Round(track.Height * visibleRatio), minThumb, track.Height);
        float progress = maxScroll <= 0f ? 0f : MathHelper.Clamp(_scrollOffset / maxScroll, 0f, 1f);
        int top = track.Y + (int)MathF.Round((track.Height - thumbHeight) * progress);
        return new Rectangle(track.X, top, track.Width, thumbHeight);
    }

    private static void EnsureWrappedLines(
        DynamicSpriteFont font,
        string text,
        float wrapWidth,
        float textScale)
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
                    WrappedLines.Add(line);
                    line = character.ToString();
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

    private static void DrawCursorOnTop(SpriteBatch spriteBatch)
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

            Main.DrawCursor(Vector2.Zero, false);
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

    private static Point MapMouseToViewport(Rectangle viewport)
    {
        float screenWidth = Math.Max(1, Main.screenWidth);
        float screenHeight = Math.Max(1, Main.screenHeight);
        float x = viewport.Left + Main.mouseX * (viewport.Width / screenWidth);
        float y = viewport.Top + Main.mouseY * (viewport.Height / screenHeight);
        return new Point((int)MathF.Round(x), (int)MathF.Round(y));
    }

    private static string GetText(string key, string fallbackZh, string fallbackEn)
    {
        string value = Language.GetTextValue(key);
        if (!string.IsNullOrWhiteSpace(value) && !string.Equals(value, key, StringComparison.Ordinal))
            return value;

        return Language.ActiveCulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? fallbackZh
            : fallbackEn;
    }

    private static string GetFallbackContentZh() =>
        "【版本 1.5002】\n\n" +
        "· 重构幽光行者剧情入口，并加入 26 帧花苞出场动画。\n" +
        "· 单击幽光行者查看回忆，按住 0.4 秒查看命运感知，达到 0.8 秒进入奇异构造。\n" +
        "· 奇异构造改用幽光行者功能框，支持建筑图标、实际预览、基座检测与多人建造。\n" +
        "· 加入独立剧情选项、记录持久化、旧存档迁移与完整调试入口。\n" +
        "· 重做幽光行者面板缩放、滚动、边缘约束和动画反馈。\n\n" +
        "【版本 1.5001】\n" +
        "· 修复传送门黑屏、错误线程释放资源及多项多人模式问题。\n" +
        "· 加强渲染状态恢复与专用服务器加载边界。\n\n" +
        "【版本 1.5000】\n" +
        "· 建筑蓝图、暗光石碑记忆兑换与奥林匹斯山脉内容投入使用。\n" +
        "· 主菜单支持背景及音乐切换。\n\n" +
        "【版本 1.4500】\n" +
        "· 加入奥林匹斯山脉、专属天空、背景和环境音乐。\n" +
        "· 重构梦魇核心、石蝎傀儡及契约武器系统。\n" +
        "· 强化任务 UI、本地化与底层资源管理。\n\n" +
        "【版本 0.1200】\n" +
        "· 打通早期任务流程并扩充冉妮娅对话。\n" +
        "· 加入幽光女神、黄金守卫和大量装备内容。\n" +
        "· 重构主菜单粒子、背景过渡和视觉表现。\n\n" +
        "【版本 0.1001】\n" +
        "· 项目正式更名为 Luxcinder。\n" +
        "· 建立冉妮娅、早期任务、Boss 原型和基础 UI 框架。";

    private static string GetFallbackContentEn() =>
        "[Version 1.5002]\n\n" +
        "- Reworked the Gloom Messenger story entry and added the complete 26-frame bud animation.\n" +
        "- Click for Memories, hold 0.4 seconds for Fate Perception, or reach 0.8 seconds for Strange Construction.\n" +
        "- Strange Construction now uses the Gloom Messenger function frame with icons, live previews, foundation checks, and multiplayer building.\n" +
        "- Added independent story choices, persistent records, legacy migration, and debugging controls.\n" +
        "- Rebuilt Gloom Messenger panel scaling, scrolling, screen constraints, and animation feedback.\n\n" +
        "[Version 1.5001]\n" +
        "- Fixed portal black screens, wrong-thread graphics disposal, and several multiplayer issues.\n" +
        "- Hardened render-state recovery and dedicated-server loading boundaries.\n\n" +
        "[Version 1.5000]\n" +
        "- Added blueprint construction, Stone Tablet memory exchange, and Olympus Range content.\n" +
        "- Main-menu background and music switching are available.\n\n" +
        "[Version 1.4500]\n" +
        "- Added Olympus Range with dedicated skies, backgrounds, and music.\n" +
        "- Rebuilt the Nightmare Core, Golem Scorpion, and contract weapons.\n" +
        "- Improved mission UI, localization, and resource management.\n\n" +
        "[Version 0.1200]\n" +
        "- Established the early mission flow and expanded Rania's dialogue.\n" +
        "- Added the Goddess of Dim Light, Golden Guards, and many equipment lines.\n" +
        "- Rebuilt menu particles, transitions, and visual presentation.\n\n" +
        "[Version 0.1001]\n" +
        "- Renamed the project to Luxcinder.\n" +
        "- Established Rania, early quests, boss prototypes, and the foundational UI framework.";

    private static void DrawBorder(SpriteBatch spriteBatch, Texture2D pixel, Rectangle rectangle, Color color, int thickness)
    {
        thickness = Math.Max(1, thickness);
        spriteBatch.Draw(pixel, new Rectangle(rectangle.X, rectangle.Y, rectangle.Width, thickness), color);
        spriteBatch.Draw(pixel, new Rectangle(rectangle.X, rectangle.Bottom - thickness, rectangle.Width, thickness), color);
        spriteBatch.Draw(pixel, new Rectangle(rectangle.X, rectangle.Y, thickness, rectangle.Height), color);
        spriteBatch.Draw(pixel, new Rectangle(rectangle.Right - thickness, rectangle.Y, thickness, rectangle.Height), color);
    }

    private readonly struct UpdateLogLayout
    {
        public readonly Rectangle Viewport;
        public readonly Rectangle Panel;
        public readonly Rectangle Content;
        public readonly Rectangle ScrollTrack;
        public readonly Rectangle CloseButton;

        public UpdateLogLayout(
            Rectangle viewport,
            Rectangle panel,
            Rectangle content,
            Rectangle scrollTrack,
            Rectangle closeButton)
        {
            Viewport = viewport;
            Panel = panel;
            Content = content;
            ScrollTrack = scrollTrack;
            CloseButton = closeButton;
        }
    }
}
