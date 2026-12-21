#nullable enable
using System;
using Luxcinder.Common.Systems;
using Luxcinder.Core.Renderer;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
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
    private const string LogoHintCompletedKey = "LogoHintCompleted";
    private const int CommunityLinkVerticalOffset = 12;
    private const int CommunityLinkSpacing = 52;
    private const string SponsorshipLabelKey = "Mods.Luxcinder.Menu.ModSponsorship";
    private const string FallbackZh = "目前模组为测试版本，请携带Hero或者其他调试MOD使用。\n此模组目前不稳定，不建议带入正常游玩。";
    private const string FallbackEn = "This mod is in testing. Please use it with HEROsMod or other debugging mods.\nIt's currently unstable and not recommended for normal play.";

    private float _alpha;
    private float _legacyLanguageHover;
    private MenuButtons _previousMenuButtons;
    private Point _menuMouse;
    private Preferences? _menuPreferences;
    private MainMenuDiscoveryHint? _discoveryHint;
    private bool _logoHintCompleted;
    private Asset<Effect>? _updateBackgroundBlur;
    private RenderTarget2D? _themeInterface;
    private RenderTarget2D? _menuScene;
    private RenderTarget2D? _menuBlur;
    private RenderTargetBinding[]? _menuDestination;
    private Viewport _menuViewport;
    private Rectangle _menuScissor;
    private readonly CommunityLink[] _communityLinks =
    [
        new("Sponsorship", "https://ifdian.net/item/13112c0889c111f1a8eb52540025c377",
            static () => Language.GetTextValue(SponsorshipLabelKey)),
        new("Discord", "https://discord.gg/3MSpQC4tyd", static () => "Luxcinder Discord"),
        new("Bilibili", "https://space.bilibili.com/1195508399", static () => "Bilibili"),
    ];
    private Rectangle _communityLinksBounds;
    private Point _communityLinksScreen;

    private sealed class CommunityLink(string iconName, string url, Func<string> getLabel)
    {
        public string IconName { get; } = iconName;
        public string Url { get; } = url;
        public Func<string> GetLabel { get; } = getLabel;
        public Asset<Texture2D>? Icon { get; set; }
    }

    internal LogoMenuFlyout LogoMenu { get; } = new();
    internal MainMenuCameraMode CameraMode { get; } = new();
    internal bool HighlightLogo => LogoMenu.IsHighlighted(_menuMouse);
    internal bool IsCompositingThemeInterface { get; private set; }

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
        foreach (CommunityLink link in _communityLinks)
            link.Icon = Mod.Assets.Request<Texture2D>($"Content/Menu/MainMenuUI/{link.IconName}", AssetRequestMode.ImmediateLoad);
        string preferencesPath = Path.Combine(Main.SavePath, "LuxcinderMenu.json");
        _menuPreferences = new Preferences(preferencesPath);
        _logoHintCompleted = File.Exists(preferencesPath) && _menuPreferences.Load() && _menuPreferences.Get(LogoHintCompletedKey, false);
        _discoveryHint = new MainMenuDiscoveryHint(Mod, _menuPreferences);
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
        foreach (CommunityLink link in _communityLinks)
            link.Icon = null;
        _discoveryHint = null;
        On_Main.DrawMenu -= DrawMainMenuTeamTip;
        RenderTarget2D? interfaceSurface = _themeInterface;
        RenderTarget2D? scene = _menuScene;
        RenderTarget2D? blur = _menuBlur;
        Main.QueueMainThreadAction(() =>
        {
            interfaceSurface?.Dispose();
            scene?.Dispose();
            blur?.Dispose();
        });
        _themeInterface = null;
        _menuScene = null;
        _menuBlur = null;
        _updateBackgroundBlur = null;
    }

    private void DrawMainMenuTeamTip(On_Main.orig_DrawMenu original, Main main, GameTime gameTime)
    {
        MenuInput input = MenuInput.Read(ref _previousMenuButtons);
        bool onHome = Main.gameMenu && Main.menuMode == 0;
        var menu = MenuLoader.CurrentMenu as LuxcinderModMenu;
        if (!onHome && menu?.IsThemeTransitioning == true)
            menu.FinishThemeSwitch();
        bool switching = onHome && menu?.IsThemeTransitioning == true;
        if (switching)
            input = new MenuInput(new Point(-10000, -10000), false, false, false, 0, 0, 0, false);
        Rectangle viewport = GetViewportBounds();
        Point viewportMouse = GetViewportMouse(input.Mouse, viewport);
        float seconds = (float)gameTime.TotalGameTime.TotalSeconds;
        bool updateModal = onHome && MainMenuUpdateLogOverlay.IsUpdateModalOpen;
        MenuInput backgroundInput = updateModal
            ? input with { Mouse = new Point(-10000, -10000), Click = false }
            : input;
        _menuMouse = backgroundInput.Mouse;
        Rectangle discoveryArrow = onHome ? _discoveryHint?.GetArrowBounds(viewport, seconds) ?? Rectangle.Empty : Rectangle.Empty;
        bool discoveryHovered = !updateModal && MainMenuDiscoveryHint.IsHovered(discoveryArrow, viewportMouse);
        if (discoveryHovered && input.Click)
            _discoveryHint?.OpenMenu();
        bool wasCameraMode = CameraMode.IsActive;
        var (cameraButton, musicButton) = CameraMode.Update(backgroundInput, gameTime.TotalGameTime, menu);
        bool cornerVisible = !musicButton.IsEmpty;
        bool cameraMode = CameraMode.IsActive;
        if (cameraMode && !wasCameraMode)
        {
            MainMenuUpdateLogOverlay.CloseSilently();
            LogoMenu.Reset();
            _alpha = 0f;
        }

        bool capture = switching || discoveryHovered || cornerVisible || (!cameraMode && onHome &&
            (MainMenuUpdateLogOverlay.HandleInput(input, menu) ||
            (!MainMenuUpdateLogOverlay.IsOpen && menu != null &&
                (LogoMenu.HandleInput(input) || (!Main.MenuUI.IsVisible && HandleCommunityLinkInput(input))))));
        if (!_logoHintCompleted && LogoMenu.IsOpen)
        {
            _logoHintCompleted = true;
            _menuPreferences?.Put(LogoHintCompletedKey, true);
            if (_menuPreferences?.Save() == false)
                Mod.Logger.Warn("Could not save the Luxcinder logo hint preference.");
        }

        _communityLinksBounds = Rectangle.Empty;
        if (MainMenuUpdateLogOverlay.IsUpdateModalOpen)
            _menuMouse = new Point(-10000, -10000);
        LogoMenu.UpdateLogoMotion((float)gameTime.ElapsedGameTime.TotalSeconds, _menuMouse);
        Point originalMouse = new(Main.mouseX, Main.mouseY);
        if (capture)
        {
            Main.mouseX = -10000;
            Main.mouseY = -10000;
            Main.mouseLeftRelease = false;
            Main.mouseRightRelease = false;
        }

        try
        {
            bool separateThemeInterface = onHome && menu?.IsThemeTransitioning == true;
            if (separateThemeInterface || (onHome && MainMenuUpdateLogOverlay.IsUpdateModalOpen))
                BeginMenuScene(Main.spriteBatch.GraphicsDevice, separateThemeInterface);

            DrawMenuAndControls(original, main, gameTime, input, originalMouse, capture, cameraButton,
                musicButton, discoveryArrow, viewport);
        }
        finally
        {
            IsCompositingThemeInterface = false;
            EndMenuScene(Main.spriteBatch, menu?.ThemeInterfaceOpacity ?? 1f);
            if (capture)
            {
                Main.mouseX = originalMouse.X;
                Main.mouseY = originalMouse.Y;
            }
        }
    }

    private void DrawMenuAndControls(On_Main.orig_DrawMenu original, Main main, GameTime gameTime, MenuInput input,
        Point originalMouse, bool capture, Rectangle cameraButton, Rectangle musicButton, Rectangle discoveryArrow,
        Rectangle viewport)
    {
        try
        {
            original(main, gameTime);
        }
        finally
        {
            if (capture)
            {
                Main.mouseX = originalMouse.X;
                Main.mouseY = originalMouse.Y;
            }
        }
        if (!Main.gameMenu || Main.menuMode != 0)
        {
            MainMenuUpdateLogOverlay.CloseSilently();
            LogoMenu.Reset();
            _alpha = 0f;
            return;
        }

        var menu = MenuLoader.CurrentMenu as LuxcinderModMenu;
        if (menu != null)
            _discoveryHint?.RecordVisit();
        if (menu == null && LogoMenu.HasLogo)
        {
            MainMenuUpdateLogOverlay.CloseSilently();
            LogoMenu.Reset();
        }

        var split = ModContent.GetInstance<SplitMainMenuSystem>().AppliedLayout;
        bool updateModal = MainMenuUpdateLogOverlay.IsUpdateModalOpen;
        if (!CameraMode.IsActive || !musicButton.IsEmpty)
            DrawMenuControls(Main.spriteBatch, gameTime, input with { Mouse = _menuMouse, Click = input.Click && !capture },
                menu, split != null, cameraButton, musicButton, discoveryArrow, viewport);
        if (CameraMode.IsActive)
        {
            if (CameraMode.ShowCursor)
                MainMenuUpdateLogOverlay.DrawCursorOnTop(Main.spriteBatch);
            return;
        }

        bool redrawCursor = capture || GetHoveredCommunityLink(input.Mouse) >= 0 || (menu != null && LogoMenu.CoversCursor(input.Mouse));
        if (MainMenuUpdateLogOverlay.IsOpen)
        {
            _alpha = 0f;
            if (updateModal && !IsCompositingThemeInterface)
                EndMenuScene(Main.spriteBatch, 1f, blurBackground: true);
            Rectangle nativeEntries = menu != null ? LogoMenu.NativeEntries : LogoMenuFlyout.GetNativeEntries();
            bool coversCursor = MainMenuUpdateLogOverlay.Draw(Main.spriteBatch, input.Mouse, menu, nativeEntries,
                split != null, (float)gameTime.TotalGameTime.TotalSeconds);
            if (updateModal || redrawCursor || coversCursor)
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

    private void BeginMenuScene(GraphicsDevice device, bool separateThemeInterface)
    {
        if (_menuDestination != null)
            return;

        RenderTargetBinding[] destination = device.GetRenderTargets();
        foreach (RenderTargetBinding binding in destination)
            if (binding.RenderTarget is RenderTarget2D target && target.RenderTargetUsage == RenderTargetUsage.DiscardContents)
                return;

        Viewport viewport = device.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0)
            return;
        if (!MatchesViewport(_menuScene, device, viewport))
        {
            _menuScene?.Dispose();
            _menuScene = new RenderTarget2D(device, viewport.Width, viewport.Height, false,
                SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }
        if (separateThemeInterface && !MatchesViewport(_themeInterface, device, viewport))
        {
            _themeInterface?.Dispose();
            _themeInterface = new RenderTarget2D(device, viewport.Width, viewport.Height, false,
                SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.DiscardContents);
        }

        _menuDestination = destination;
        _menuViewport = viewport;
        _menuScissor = device.ScissorRectangle;
        device.Textures[0] = null;
        device.SetRenderTarget(_menuScene);
        device.Clear(Color.Black);
        IsCompositingThemeInterface = separateThemeInterface;
    }

    private static bool MatchesViewport(RenderTarget2D? target, GraphicsDevice device, Viewport viewport) =>
        target != null && !target.IsDisposed && target.GraphicsDevice == device &&
        target.Width == viewport.Width && target.Height == viewport.Height;

    internal void BeginThemeInterface(GraphicsDevice device)
    {
        device.Textures[0] = null;
        device.SetRenderTarget(_themeInterface);
        device.Clear(Color.Transparent);
    }

    private void EndMenuScene(SpriteBatch batch, float opacity, bool blurBackground = false)
    {
        if (_menuDestination == null)
            return;

        GraphicsDevice device = batch.GraphicsDevice;
        if (SpriteBatchBeginCalledField?.GetValue(batch) is true)
            batch.End();
        var activeTarget = device.GetRenderTargets();
        bool hasInterface = activeTarget.Length == 1 && ReferenceEquals(activeTarget[0].RenderTarget, _themeInterface);
        Effect? blur = null;
        try
        {
            if (blurBackground && _menuScene != null)
                blur = DrawHorizontalMenuBlur(batch, _menuScene);
        }
        finally
        {
            device.SetRenderTargets(_menuDestination);
            _menuDestination = null;
            device.Viewport = _menuViewport;
            device.ScissorRectangle = _menuScissor;
        }

        if (_menuScene == null)
            return;

        if (blur != null)
        {
            batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, blur);
            batch.Draw(_menuBlur!, _menuViewport.Bounds, Color.White);
            batch.End();
            return;
        }

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        Vector2 origin = new(_menuViewport.X, _menuViewport.Y);
        batch.Draw(_menuScene, origin, null, Color.White, 0f, Vector2.Zero,
            1.0f, SpriteEffects.None, 0f);
        if (hasInterface && opacity > 0f && _themeInterface != null)
            batch.Draw(_themeInterface, origin, null, Color.White * opacity, 0f, Vector2.Zero,
                1.0f, SpriteEffects.None, 0f);
        batch.End();
    }

    private Effect DrawHorizontalMenuBlur(SpriteBatch batch, RenderTarget2D scene)
    {
        GraphicsDevice device = batch.GraphicsDevice;
        var bounds = new Rectangle(0, 0, Math.Max(1, scene.Width / 2), Math.Max(1, scene.Height / 2));
        if (_menuBlur == null || _menuBlur.IsDisposed || _menuBlur.GraphicsDevice != device ||
            _menuBlur.Width != bounds.Width || _menuBlur.Height != bounds.Height)
        {
            _menuBlur?.Dispose();
            _menuBlur = new RenderTarget2D(device, bounds.Width, bounds.Height, false,
                SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.DiscardContents);
        }

        _updateBackgroundBlur ??= Mod.Assets.Request<Effect>("Assets/Shaders/LuxVfxComposite", AssetRequestMode.ImmediateLoad);
        Effect blur = _updateBackgroundBlur.Value;
        blur.CurrentTechnique = blur.Techniques["Blur"];
        blur.Parameters["uExtract"].SetValue(0f);
        float step = MathHelper.Clamp(scene.Height / 270f, 1.5f, 8f);
        blur.Parameters["uStep"].SetValue(new Vector2(step / scene.Width, 0f));
        device.Textures[0] = null;
        device.SetRenderTarget(_menuBlur);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, blur);
        batch.Draw(scene, bounds, Color.White);
        batch.End();
        blur.Parameters["uStep"].SetValue(new Vector2(0f, step / scene.Height));
        return blur;
    }

    private void DrawMenuControls(SpriteBatch spriteBatch, GameTime time, MenuInput input, LuxcinderModMenu? menu,
        bool split, Rectangle cameraButton, Rectangle musicButton, Rectangle discoveryArrow, Rectangle viewport)
    {
        bool restoreBatch = SpriteBatchBeginCalledField?.GetValue(spriteBatch) is true;
        if (restoreBatch)
            spriteBatch.End();

        if (menu != null && !CameraMode.IsActive && !Main.MenuUI.IsVisible &&
            (!MainMenuUpdateLogOverlay.IsOpen || MainMenuUpdateLogOverlay.IsUpdateModalOpen))
            DrawCommunityLinks(spriteBatch, input.Mouse, split);

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect: null, menu == null ? Matrix.Identity : Main.UIScaleMatrix);
        try
        {
            var batch = new SpriteBatchX(spriteBatch);
            float seconds = (float)time.TotalGameTime.TotalSeconds;
            if (!CameraMode.IsActive)
            {
                if (menu != null)
                    LogoMenu.Draw(batch, time, menu, split, input.Mouse, showHint: !_logoHintCompleted && !Main.MenuUI.IsVisible);
                else
                {
                    DrawLanguageButton(batch, input, seconds);
                    if (!discoveryArrow.IsEmpty && !Main.MenuUI.IsVisible && !MainMenuUpdateLogOverlay.IsOpen)
                        _discoveryHint?.Draw(spriteBatch, discoveryArrow, viewport);
                }
            }

            if (menu != null && !CameraMode.IsActive && !Main.MenuUI.IsVisible && !MainMenuUpdateLogOverlay.IsOpen)
                MainMenuLuxSRBadge.Draw(batch, seconds, menu.SceneLighting);

            if (menu != null && !cameraButton.IsEmpty)
                CameraMode.Draw(batch, cameraButton, seconds, menu.SceneLighting);

            if (menu != null && !musicButton.IsEmpty)
                menu.DrawMusicButton(spriteBatch, musicButton, input.Mouse);
        }
        finally
        {
            spriteBatch.End();
            if (restoreBatch)
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone, effect: null, Main.UIScaleMatrix);
        }
    }

    private Rectangle GetCommunityLinkBounds(int index) => new(
        _communityLinksBounds.X + index * CommunityLinkSpacing, _communityLinksBounds.Y,
        _communityLinksBounds.Width - (_communityLinks.Length - 1) * CommunityLinkSpacing, _communityLinksBounds.Height);

    private int GetHoveredCommunityLink(Point mouse)
    {
        if (!Main.hasFocus || PlayerInput.UsingGamepad || _communityLinksScreen != Main.ScreenSize ||
            !_communityLinksBounds.Contains(mouse))
            return -1;

        for (int i = 0; i < _communityLinks.Length; i++)
        {
            if (GetCommunityLinkBounds(i).Contains(mouse))
                return i;
        }

        return -1;
    }

    private bool HandleCommunityLinkInput(MenuInput input)
    {
        int hovered = GetHoveredCommunityLink(input.Mouse);
        if (hovered < 0)
            return false;

        if (input.Click)
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Utils.OpenToURL(_communityLinks[hovered].Url);
        }

        return true;
    }

    private void DrawCommunityLinks(SpriteBatch spriteBatch, Point mouse, bool split)
    {
        if (_communityLinks[0].Icon == null)
            return;

        const int screenPadding = 10;
        const int labelGap = 4;
        Texture2D atlas = _communityLinks[0].Icon!.Value;
        DynamicSpriteFont font = MainMenuFontSystem.Body;
        int rowWidth = (_communityLinks.Length - 1) * CommunityLinkSpacing + atlas.Width;
        int frameHeight = atlas.Height / 2;
        int labelHeight = font.LineSpacing;
        _communityLinksScreen = Main.ScreenSize;
        int bottomLimit = _communityLinksScreen.Y - screenPadding - frameHeight - labelGap - labelHeight;
        int top = _communityLinksScreen.Y * 3 / 4 + CommunityLinkVerticalOffset - frameHeight / 2;
        _communityLinksBounds = new Rectangle((_communityLinksScreen.X - rowWidth) / 2,
            Math.Min(top, bottomLimit), rowWidth, frameHeight);

        if (!split)
        {
            Rectangle entries = LogoMenuFlyout.GetNativeEntries();
            entries.Inflate(screenPadding, screenPadding + CommunityLinkVerticalOffset + frameHeight / 2);
            if (_communityLinksBounds.Intersects(entries))
            {
                if (entries.Bottom <= bottomLimit)
                    _communityLinksBounds.Y = entries.Bottom;
                else
                    _communityLinksBounds.X = Math.Min(entries.Right, _communityLinksScreen.X - rowWidth - screenPadding);
            }
        }

        int hovered = GetHoveredCommunityLink(mouse);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect: null, Main.UIScaleMatrix);
        try
        {
            for (int i = 0; i < _communityLinks.Length; i++)
            {
                Texture2D icon = _communityLinks[i].Icon!.Value;
                Rectangle bounds = GetCommunityLinkBounds(i);
                Rectangle frame = new(0, hovered == i ? frameHeight : 0, bounds.Width, frameHeight);
                spriteBatch.Draw(icon, bounds.Location.ToVector2(), frame, Color.White,
                    0f, Vector2.Zero, 1.0f, SpriteEffects.None, 0f);
            }

            if (hovered >= 0)
            {
                string label = _communityLinks[hovered].GetLabel();
                Rectangle bounds = GetCommunityLinkBounds(hovered);
                float labelWidth = font.MeasureString(label).X;
                float scale = Math.Min(1f, Math.Max(1, _communityLinksScreen.X - screenPadding * 2) / Math.Max(1f, labelWidth));
                float width = labelWidth * scale;
                float x = Math.Clamp(bounds.Center.X - width / 2f, screenPadding,
                    Math.Max(screenPadding, _communityLinksScreen.X - width - screenPadding));
                Vector2 position = new(x, bounds.Bottom + labelGap);
                spriteBatch.DrawString(font, label, position + Vector2.One, Color.Black, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                spriteBatch.DrawString(font, label, position, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
        }
        finally
        {
            spriteBatch.End();
        }
    }

    private void DrawLanguageButton(SpriteBatchX batch, MenuInput input, float seconds)
    {
        Vector2 size = MainMenuLanguageIcons.CompactSize;
        const int padding = 28;
        Rectangle viewport = GetViewportBounds();
        int width = (int)MathF.Ceiling(size.X) + padding * 2;
        var bounds = new Rectangle(viewport.Right - width - padding, viewport.Top + padding, width, (int)MathF.Ceiling(size.Y) + 32);
        Point mouse = GetViewportMouse(input.Mouse, viewport);
        Rectangle hit = bounds;
        hit.Inflate(8, 8);
        bool hovering = hit.Contains(mouse) && !PlayerInput.UsingGamepad;
        _legacyLanguageHover = MathHelper.Lerp(_legacyLanguageHover, hovering ? 1f : 0f, FadeLerp);
        if (hovering && input.Click)
            MainMenuUpdateLogOverlay.Open(MainMenuUpdateLogOverlay.Page.Language);

        float alpha = 0.72f + _legacyLanguageHover * 0.28f;
        Vector2 iconPosition = new(bounds.X + padding, bounds.Y + 16);
        MenuSceneLighting.ForWallpaper(0).DrawTextFog(batch, iconPosition, size, seconds, alpha, hovering);
        MainMenuLanguageIcons.Draw(batch.WrappedSpriteBatch, LuxcinderLanguageSystem.CultureName, iconPosition, size, alpha);
    }

    private static Point GetViewportMouse(Point mouse, Rectangle viewport) =>
        new(viewport.Left + (int)MathF.Round(mouse.X * viewport.Width / (float)Math.Max(1, Main.screenWidth)),
            viewport.Top + (int)MathF.Round(mouse.Y * viewport.Height / (float)Math.Max(1, Main.screenHeight)));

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

        DynamicSpriteFont font = MainMenuFontSystem.Body;
        Rectangle viewport = GetViewportBounds();
        float renderScale = MathHelper.Clamp(Main.UIScale, 0.75f, 2.5f);
        float textScale = TextScale * renderScale;
        float panelPadding = PanelPaddingPixels * renderScale;
        float lineGap = LineGapPixels * renderScale;
        float edgePadding = ScreenEdgePaddingPixels * renderScale;
        float availableTextWidth = MathF.Max(1f, viewport.Width - edgePadding * 2f - panelPadding * 2f);
        float maxTextWidth = MathF.Min(MaxTextWidthPixels * renderScale, availableTextWidth);
        List<string> lines = WrapText(font, text, maxTextWidth, textScale);
        if (lines.Count == 0)
            return;

        float widestLine = 0f;
        for (int i = 0; i < lines.Count; i++)
            widestLine = MathF.Max(widestLine, font.MeasureString(lines[i]).X);

        float availableTextHeight = MathF.Max(1f, viewport.Height - (edgePadding + panelPadding) * 2f);
        int gaps = lines.Count - 1;
        if (gaps > 0)
            lineGap = Math.Min(lineGap, availableTextHeight / (2f * gaps));
        textScale = Math.Min(textScale, Math.Min(availableTextWidth / Math.Max(1f, widestLine),
            (availableTextHeight - gaps * lineGap) / Math.Max(1f, lines.Count * font.LineSpacing)));

        float panelWidth = widestLine * textScale + panelPadding * 2f;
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
