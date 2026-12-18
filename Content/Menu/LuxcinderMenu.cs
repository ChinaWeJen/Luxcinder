using System;
using System.Collections.Generic;
using Luxcinder.Common.Systems;
using Luxcinder.Configs;
using Luxcinder.Content.MainDialogueSystem.UI;
using Terraria;
using Terraria.Audio;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.OS;

using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Graphics.Effects;
using Terraria.GameContent;
using ReLogic.Graphics;
using Terraria.UI;
using Terraria.GameContent.UI.Elements;
using Terraria.Localization;
using Luxcinder.Assets.Register;

namespace Luxcinder.Content.Menu
{
    [Autoload(true)]
    public class LuxcinderModMenu : ModMenu
    {
        // 背景贴图数组
        private Asset<Texture2D>[] _backgroundTextures;
        // 标题贴图数组
        private Asset<Texture2D>[] _logoTextures;

        private const string TeamThanksTextKey = "Mods.Luxcinder.Menu.TeamThanks";
        private const string TeamThanksFallbackZh = "感谢支持Luxcinder模组\n感兴趣可以进QQ群了解更多实况和更新动态\n我们正在努力变得更好！\n---Luxcinder制作组";
        private const string TeamThanksFallbackEn = "Thanks for supporting Luxcinder.\nJoin our QQ group for updates and playthroughs.\nWe're working hard to get better!\n---Luxcinder Team";
        private const string QQGroupTextKey = "Mods.Luxcinder.Menu.QQGroup";
        private const string QQGroupHintKey = "Mods.Luxcinder.Menu.QQGroupHint";
        private const string QQGroupTextFallbackZh = "QQ群646872537";
        private const string QQGroupTextFallbackEn = "QQ Group 646872537";
        private const string QQGroupHintFallbackZh = "左键复制群号，在QQ中搜索加入";
        private const string QQGroupHintFallbackEn = "Left-click to copy the group number";
        private const string QQGroupNumber = "646872537";
        private const float LogoIntroSeconds = 1.1f;
        private static readonly string[] MenuMusicPaths =
        {
            "Assets/Music/Menu/TheDeepSea",
            "Assets/Music/Menu/ElysianLament",
            "Assets/Music/Menu/Elysian lament Re1",
            "Assets/Music/Menu/Homesick",
            "Assets/Music/Menu/Sadness"
        };

        internal static string FirstMusicPath => MenuMusicPaths[0];

        private bool _qqGroupLinkWasDown;
        private int _currentMusicIndex;
        private bool _menuMusicPaused;
        private Asset<Texture2D> _musicPlayingIcon;
        private Asset<Texture2D> _musicPausedIcon;
        
        private MenuThemeTransitionSystem _themeTransitionSystem;
        private readonly MenuSnowfall _snowfall = new(new Random());
        private readonly MenuGlass _glass = new(new Random());
        private Asset<Effect> _glassEffect;
        private MenuWallpaperMotion _wallpaperMotion;
        private readonly MenuVersionMist _versionMist = new();
        private Asset<Effect> _versionEffect;
        private string _versionLabel;
        private long _lastSnowFrame;
        private long? _logoIntroStartedAt;
        private bool _foregroundPending;

        internal MenuSceneLighting SceneLighting => _themeTransitionSystem.Lighting;

        public override string DisplayName => "Luxcinder";

        public override Asset<Texture2D> Logo => _themeTransitionSystem?.CurrentLogo ?? _logoTextures[0];
        public override Asset<Texture2D> SunTexture => LuxTexture.InvisAsset.Texture;
        public override Asset<Texture2D> MoonTexture => LuxTexture.InvisAsset.Texture;

        public override ModSurfaceBackgroundStyle MenuBackgroundStyle => ModContent.GetInstance<NullSurfaceBackground>();
        public override void OnSelected()
        {
            PrepareMenuMusic();
            _lastSnowFrame = 0;
            _foregroundPending = false;
            _versionMist.Reset();
            _themeTransitionSystem ??= new MenuThemeTransitionSystem(_backgroundTextures, _logoTextures);
            
            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Menu/MainMenuSwitching"), Main.screenPosition + new Vector2(Main.screenWidth / 2f, Main.screenHeight / 2f)); 
        }

        internal bool IsThemeTransitioning => _themeTransitionSystem?.IsTransitioning == true;
        internal float ThemeInterfaceOpacity => _themeTransitionSystem?.InterfaceOpacity ?? 1f;
        internal void FinishThemeSwitch() => _themeTransitionSystem?.Finish();

        internal bool TrySwitchTheme()
        {
            if (_themeTransitionSystem == null || !_themeTransitionSystem.RequestNextTheme())
                return false;

            SoundEngine.PlaySound(SoundID.MenuTick);
            return true;
        }

        internal void SwitchMusic()
        {
            AdvanceMusic();
            SoundEngine.PlaySound(SoundID.MenuTick);
        }

        public override int Music => MusicLoader.GetMusicSlot(Mod, MenuMusicPaths[_currentMusicIndex]);

        internal void ToggleMenuMusic()
        {
            if (GetMenuMusicTrack(Music) is not { } track)
                return;

            _menuMusicPaused = !_menuMusicPaused;
            track.SetMenuPaused(_menuMusicPaused);
            if (_menuMusicPaused)
            {
                // A previous playlist entry may still be fading out after a skip.
                foreach (string path in MenuMusicPaths)
                {
                    if (GetMenuMusicTrack(MusicLoader.GetMusicSlot(Mod, path)) is { } previous &&
                        previous != track && !previous.IsStopped)
                        previous.Stop(AudioStopOptions.Immediate);
                }
            }

            SoundEngine.PlaySound(SoundID.MenuTick);
        }

        internal void DrawMusicButton(SpriteBatch batch, Rectangle bounds, Point mouse)
        {
            Texture2D texture = (_menuMusicPaused ? _musicPausedIcon : _musicPlayingIcon).Value;
            Vector2 position = new(bounds.Center.X - texture.Width / 2, bounds.Center.Y - texture.Height / 2);
            Color color = bounds.Contains(mouse) ? Color.White : Color.White * 0.8f;
            batch.Draw(texture, position, null, color, 0f, Vector2.Zero, 1.0f, SpriteEffects.None, 0f);
        }

        public override void OnDeselected()
        {
            FinishThemeSwitch();
            ClearMenuMusicPause();
            _menuMusicPaused = false;
        }

        public override void Update(bool isOnTitleScreen)
        {
            int slot = Music;
            if (!_menuMusicPaused && Main.curMusic == slot && Main.musicVolume > 0f &&
                GetMenuMusicTrack(slot) is { HasFinished: true } track)
            {
                track.Stop(AudioStopOptions.Immediate);
                AdvanceMusic();
            }
        }

        private void AdvanceMusic()
        {
            ClearMenuMusicPause();
            _currentMusicIndex = (_currentMusicIndex + 1) % MenuMusicPaths.Length;
            Main.newMusic = Music;
            if (_menuMusicPaused)
                GetMenuMusicTrack(Main.newMusic)?.SetMenuPaused(true);
        }

        private void ClearMenuMusicPause()
        {
            if (!_menuMusicPaused || GetMenuMusicTrack(Music) is not { } track)
                return;

            if (!track.IsStopped)
                track.Stop(AudioStopOptions.Immediate);
            track.SetMenuPaused(false);
        }

        private static MenuMusicTrack GetMenuMusicTrack(int slot) =>
            Main.audioSystem is LegacyAudioSystem audio && slot > 0 && slot < audio.AudioTracks.Length
                ? audio.AudioTracks[slot] as MenuMusicTrack
                : null;

        private void PrepareMenuMusic()
        {
            if (Main.audioSystem is not LegacyAudioSystem audio)
                return;

            foreach (string path in MenuMusicPaths)
            {
                int slot = MusicLoader.GetMusicSlot(Mod, path);
                if (slot > 0 && audio.AudioTracks[slot] is OGGAudioTrack original)
                {
                    // The music loader owns these slots and disposes their tracks on unload.
                    audio.AudioTracks[slot] = new MenuMusicTrack(Mod.GetFileStream(path + ".ogg", newFileStream: true));
                    original.Dispose();
                }
            }
        }
        

        private sealed class MenuThemeTransitionSystem
        {
            private const float TravelSeconds = 4.55f;
            private const float InterfaceFadeOut = .40f;
            private const float InterfaceFadeIn = .50f;
            private readonly Asset<Texture2D>[] _backgrounds;
            private readonly Asset<Texture2D>[] _logos;
            private readonly Dictionary<Texture2D, (Rectangle Bounds, Color[] Pixels)> _logoContent = new();
            private int _currentIndex;
            private int _nextIndex;
            private float _transitionProgress;
            private bool _isTransitioning;
            private Texture2D _composedWallpaper;
            private RuinsMenuTitle _ruinsTitle;
            private bool _sceneTitleEnabled;

            public MenuThemeTransitionSystem(
                Asset<Texture2D>[] backgrounds,
                Asset<Texture2D>[] logos)
            {
                _backgrounds = backgrounds;
                _logos = logos;
                _currentIndex = 0;
                _nextIndex = 0;
                _transitionProgress = 0f;
            }

            public bool IsTransitioning => _isTransitioning;
            public Asset<Texture2D> CurrentLogo => _logos[_currentIndex % _logos.Length];
            private MenuSceneLighting CurrentLighting => MenuSceneLighting.ForWallpaper(_currentIndex % _backgrounds.Length);
            private MenuSceneLighting NextLighting => MenuSceneLighting.ForWallpaper(_nextIndex % _backgrounds.Length);
            private bool UsesRuinsTitle(int index) => _sceneTitleEnabled && index % _backgrounds.Length == RuinsMenuTitle.WallpaperIndex;
            private bool CurrentIsRuins => UsesRuinsTitle(_currentIndex);
            private bool IncomingIsRuins => _isTransitioning && UsesRuinsTitle(_nextIndex);
            private int CurrentWallpaper => _currentIndex % _backgrounds.Length;
            private int NextWallpaper => _nextIndex % _backgrounds.Length;
            private float TravelProgress => MathHelper.Clamp(
                (_transitionProgress - InterfaceFadeOut) / (TravelSeconds - InterfaceFadeOut), 0f, 1f);
            public float InterfaceOpacity => !_isTransitioning ? 1f
                : 1f - SmoothStep(_transitionProgress / InterfaceFadeOut)
                    + SmoothStep((_transitionProgress - TravelSeconds) / InterfaceFadeIn);
            private bool HasArrived => _isTransitioning && _transitionProgress >= TravelSeconds;
            public MenuSceneLighting Lighting => _isTransitioning
                ? MenuSceneLighting.Blend(CurrentLighting, NextLighting, SmoothStep(TravelProgress))
                : CurrentLighting;

            public bool RequestNextTheme()
            {
                if (_isTransitioning || _backgrounds.Length <= 1)
                    return false;

                // Both cycles wrap without repeating a wallpaper on the same click.
                _nextIndex = (_currentIndex + 1) % (_backgrounds.Length * _logos.Length);
                _transitionProgress = 0f;
                _isTransitioning = true;
                return true;
            }

            public void Update(float elapsed)
            {
                if (!_isTransitioning)
                    return;

                _transitionProgress += Math.Max(0f, elapsed);
                if (_transitionProgress >= TravelSeconds + InterfaceFadeIn)
                    Finish();
            }

            public void Finish()
            {
                if (!_isTransitioning)
                    return;
                _currentIndex = _nextIndex;
                _transitionProgress = 0f;
                _isTransitioning = false;
            }

            private static float CaveDistance(float progress)
            {
                // Integrate a smooth acceleration, cruise, then a longer smooth brake.
                const float acceleration = .16f, brakeStart = .49f, braking = 1f - brakeStart;
                const float total = brakeStart - acceleration * .5f + braking * .5f;
                if (progress < acceleration)
                {
                    float t = progress / acceleration;
                    return acceleration * t * t * t * (1f - .5f * t) / total;
                }
                if (progress <= brakeStart)
                    return (progress - acceleration * .5f) / total;

                float coast = (1f - progress) / braking;
                return 1f - braking * coast * coast * coast * (1f - .5f * coast) / total;
            }

            private Vector2 CaveShake()
            {
                float progress = TravelProgress;
                float strength = SmoothStep((progress - .06f) / .22f) *
                    (1f - SmoothStep((progress - .52f) / .24f));
                float seconds = _transitionProgress - InterfaceFadeOut;
                return new Vector2(
                    6f * MathF.Sin(seconds * MathHelper.TwoPi * 2.5f) + 2f * MathF.Sin(seconds * MathHelper.TwoPi * 3.6f),
                    4f * MathF.Sin(seconds * MathHelper.TwoPi * 2.9f + .7f) + 1.5f * MathF.Sin(seconds * MathHelper.TwoPi * 1.7f))
                    * strength;
            }

            public void DrawBackground(SpriteBatch spriteBatch, MenuGlass glass, Effect effect,
                MenuWallpaperMotion wallpaperMotion, MenuSnowfall snowfall, float elapsedSeconds,
                bool deferForeground, float ribbonHeight)
            {
                int currentIndex = CurrentWallpaper;
                int incomingIndex = _isTransitioning ? NextWallpaper : currentIndex;
                var (current, incoming) = wallpaperMotion.Prepare(spriteBatch, currentIndex, _backgrounds[currentIndex].Value,
                    incomingIndex, _backgrounds[incomingIndex].Value, elapsedSeconds, _isTransitioning);
                _composedWallpaper = current;
                float progress = TravelProgress;
                Vector3 caveTravel = _isTransitioning
                    ? new Vector3(CaveDistance(progress), currentIndex == 0 ? 1f : -1f, progress)
                    : Vector3.Zero;
                glass.DrawBackground(spriteBatch, effect, current, incoming, currentIndex == 0, caveTravel, CaveShake(), snowfall,
                    elapsedSeconds, deferForeground, ribbonHeight);
            }

            public void DrawForeground(SpriteBatch spriteBatch, MenuGlass glass, Effect effect, MenuSnowfall snowfall) =>
                glass.DrawForeground(spriteBatch, effect, _composedWallpaper, snowfall, true, Lighting.Air);

            public void PrepareRuinsTitle(Viewport viewport, double seconds, float opacity, bool onHome)
            {
                _sceneTitleEnabled = onHome;
                if (CurrentIsRuins || IncomingIsRuins)
                {
                    _ruinsTitle ??= new RuinsMenuTitle();
                    _ruinsTitle.Prepare(viewport, seconds, opacity);
                }
            }

            public void SetRuinsTitleEffect(Effect effect, float opacity, float focus, float pressDepth, float flare)
            {
                effect.Parameters["uRuinsTitleOpacity"].SetValue(new Vector2(
                    CurrentIsRuins && !HasArrived ? opacity * InterfaceOpacity : 0f,
                    IncomingIsRuins && HasArrived ? opacity * InterfaceOpacity : 0f));
                if (CurrentIsRuins || IncomingIsRuins)
                    _ruinsTitle.Bind(effect, focus, pressDepth, flare);
            }

            public void DrawLogo(SpriteBatch spriteBatch, Effect effect, Vector2 center, Vector2 maximumSize,
                float opacity, float focus, float pressDepth, float flare)
            {
                effect.CurrentTechnique = effect.Techniques["LogoRelief"];
                spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp,
                    DepthStencilState.None, RasterizerState.CullNone, effect, Main.UIScaleMatrix);
                if (!UsesRuinsTitle(VisibleTheme))
                    DrawFittedLogo(spriteBatch, effect, _logos[VisibleTheme % _logos.Length].Value, center, maximumSize,
                        HasArrived ? NextLighting : CurrentLighting, opacity, focus, pressDepth, flare);
                spriteBatch.End();
            }

            public LogoHitRegion GetLogoHit(Vector2 center, Vector2 maximumSize)
            {
                if (_isTransitioning)
                    return default;

                if (CurrentIsRuins)
                    return _ruinsTitle.HitRegion;

                Texture2D texture = CurrentLogo.Value;
                float scale = 1.6f * FitMultiplier(texture, maximumSize);
                Vector2 origin = center - texture.Size() * (scale * 0.5f);
                _logoContent.TryGetValue(texture, out var content);
                return new LogoHitRegion(new LogoAlphaRegion(origin, scale, texture.Width, texture.Height, content.Pixels));
            }

            public Rectangle LogoBounds(Vector2 center, Vector2 maximumSize, bool resting = false)
            {
                return UsesRuinsTitle(VisibleTheme) ? _ruinsTitle.Bounds(resting)
                    : FittedBounds(_logos[VisibleTheme % _logos.Length].Value, center, maximumSize);
            }

            private int VisibleTheme => HasArrived ? _nextIndex : _currentIndex;

            public Vector2? LogoFocusPoint => UsesRuinsTitle(VisibleTheme) ? _ruinsTitle.FocusPoint : null;

            private Rectangle FittedBounds(Texture2D texture, Vector2 center, Vector2 maximumSize)
            {
                if (!_logoContent.TryGetValue(texture, out var geometry))
                {
                    geometry = ReadLogoContent(texture);
                    _logoContent.Add(texture, geometry);
                }
                Rectangle content = geometry.Bounds;

                float scale = 1.6f * FitMultiplier(texture, maximumSize);
                Vector2 origin = center - texture.Size() * (scale * .5f);
                int x = (int)MathF.Floor(origin.X + content.X * scale);
                int y = (int)MathF.Floor(origin.Y + content.Y * scale);
                return new Rectangle(x, y, (int)MathF.Ceiling(origin.X + content.Right * scale) - x,
                    (int)MathF.Ceiling(origin.Y + content.Bottom * scale) - y);
            }

            private static (Rectangle Bounds, Color[] Pixels) ReadLogoContent(Texture2D texture)
            {
                if (texture.Format != SurfaceFormat.Color)
                    return (texture.Bounds, null);

                var pixels = new Color[texture.Width * texture.Height];
                texture.GetData(pixels);
                int left = texture.Width, top = texture.Height, right = 0, bottom = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i].A < 48)
                        continue;

                    int x = i % texture.Width;
                    int y = i / texture.Width;
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x + 1);
                    bottom = Math.Max(bottom, y + 1);
                }

                Rectangle bounds = right > left && bottom > top
                    ? new Rectangle(left, top, right - left, bottom - top)
                    : texture.Bounds;
                return (bounds, pixels);
            }

            public Vector2 GetVersionPlacement(Vector2 center, Vector2 maximumSize)
            {
                if (UsesRuinsTitle(VisibleTheme))
                    return _ruinsTitle.VersionAnchor;

                int index = VisibleTheme % _logos.Length;
                Texture2D texture = _logos[index].Value;
                Vector2 size = texture.Size() * (1.6f * FitMultiplier(texture, maximumSize));
                return center + MenuVersionMist.GetAnchorOffset(index, size);
            }

            private static void DrawFittedLogo(
                SpriteBatch spriteBatch,
                Effect effect,
                Texture2D texture,
                Vector2 center,
                Vector2 maximumSize,
                MenuSceneLighting lighting,
                float opacity,
                float focus,
                float pressDepth,
                float flare)
            {
                float scale = 1.6f * FitMultiplier(texture, maximumSize);
                lighting.DrawLogo(spriteBatch, effect, texture, center, scale, opacity, focus, pressDepth, flare);
            }

            private static float FitMultiplier(Texture2D texture, Vector2 maximumSize)
            {
                const float baseLogoScale = 1.6f;
                return Math.Min(
                    1f,
                    Math.Min(
                        maximumSize.X / (texture.Width * baseLogoScale),
                        maximumSize.Y / (texture.Height * baseLogoScale)));
            }

            private static float SmoothStep(float value)
            {
                value = MathHelper.Clamp(value, 0f, 1f);
                return value * value * (3f - 2f * value);
            }

        }

        public override void Load()
        {
            // 预加载纹理
            // 支持切换的背景贴图数组
            _backgroundTextures = new Asset<Texture2D>[]
            {
                this.RequestModRelativeTexture("MenuBackground1"),
                this.RequestModRelativeTexture("MenuBackground2")
            };
            
            _logoTextures = new Asset<Texture2D>[]
            {
                this.RequestModRelativeTexture("MenuTitle"),
                this.RequestModRelativeTexture("MenuTitle2"),
                this.RequestModRelativeTexture("MenuTitle3")
            };
            _glassEffect = ModContent.Request<Effect>(MenuGlass.EffectPath, AssetRequestMode.ImmediateLoad);
            _versionEffect = ModContent.Request<Effect>("Luxcinder/Assets/Shaders/MenuVersionMist", AssetRequestMode.ImmediateLoad);
            // MusicPaused has sound waves, and MusicPlaying has a slash.
            _musicPlayingIcon = this.RequestModRelativeTexture("MainMenuUI/MusicPaused");
            _musicPausedIcon = this.RequestModRelativeTexture("MainMenuUI/MusicPlaying");
            _versionLabel = $"v{Mod.Version}";
            _wallpaperMotion = new MenuWallpaperMotion();
        }

        public override void Unload()
        {
            if (!Main.dedServ)
            {
                Main.QueueMainThreadAction(_snowfall.Dispose);
                Main.QueueMainThreadAction(_versionMist.Dispose);
                if (_wallpaperMotion != null)
                    Main.QueueMainThreadAction(_wallpaperMotion.Dispose);
            }
        }

        internal void DrawSceneForeground(SpriteBatch batch)
        {
            bool pending = _foregroundPending;
            _foregroundPending = false;
            if (pending && Main.menuMode == 0 && !Main.MenuUI.IsVisible)
                _themeTransitionSystem.DrawForeground(batch, _glass, _glassEffect.Value, _snowfall);
        }

        public override bool PreDrawLogo(SpriteBatch spriteBatch, ref Vector2 logoDrawCenter, ref float logoRotation, ref float logoScale, ref Color drawColor)
        {
            var layoutSystem = ModContent.GetInstance<SplitMainMenuSystem>();
            SplitMainMenuSystem.Layout splitLayout = layoutSystem.PrepareLayout();
            _themeTransitionSystem ??= new MenuThemeTransitionSystem(_backgroundTextures, _logoTextures);

            long now = Stopwatch.GetTimestamp();
            float elapsedSeconds = _lastSnowFrame == 0 ? 0f : (float)Stopwatch.GetElapsedTime(_lastSnowFrame, now).TotalSeconds;
            _lastSnowFrame = now;
            _themeTransitionSystem.Update(elapsedSeconds);
            _versionMist.Update(elapsedSeconds);

            var controls = ModContent.GetInstance<MainMenuTeamTipSystem>();
            bool cameraMode = controls.CameraMode.IsActive;
            _foregroundPending = layoutSystem.HasSceneHooks && Main.menuMode == 0 && !Main.MenuUI.IsVisible;
            float ribbonHeight = splitLayout != null ? 0.55f : 0.31f;

            drawColor = Color.White;
            Main.time = 27000;
            Main.dayTime = true;

            Vector2 logoAnchor = splitLayout?.LogoCenter ?? new Vector2(Main.screenWidth / 2f, 120f);
            Vector2 maximumLogoSize = splitLayout?.LogoSize ?? new Vector2(
                Math.Min(720f, Main.screenWidth * 0.70f), Math.Min(320f, Main.screenHeight * 0.30f));
            bool onHome = Main.menuMode == 0 && Program.LoadedEverything && !Main.MenuUI.IsVisible;
            if (onHome && !cameraMode && splitLayout is null)
            {
                float top = LogoMenuFlyout.HintHeadroom;
                float bottom = Math.Max(top + 48f, Math.Min(Main.screenHeight * 0.34f, layoutSystem.CenteredLogoBottomLimit));
                maximumLogoSize.Y = Math.Min(maximumLogoSize.Y, bottom - top);
                logoAnchor.Y = top + maximumLogoSize.Y * 0.5f;
            }

            if (onHome)
                _logoIntroStartedAt ??= now;

            double logoTime = _logoIntroStartedAt is long introStart
                ? Stopwatch.GetElapsedTime(introStart, now).TotalSeconds
                : 0.0;
            float introProgress = MathHelper.Clamp((float)(logoTime / LogoIntroSeconds), 0f, 1f);
            float opacity = MathHelper.SmoothStep(0f, 1f, introProgress);
            _themeTransitionSystem.PrepareRuinsTitle(spriteBatch.GraphicsDevice.Viewport, logoTime, opacity, onHome);
            if (onHome && !cameraMode && splitLayout is null)
            {
                Rectangle logoBounds = _themeTransitionSystem.LogoBounds(logoAnchor, maximumLogoSize, resting: true);
                float versionY = _themeTransitionSystem.GetVersionPlacement(logoAnchor, maximumLogoSize).Y;
                layoutSystem.CenteredEntryTop = (int)MathF.Ceiling(Math.Max(logoBounds.Bottom, versionY + 8f) + 24f);
            }
            float remaining = 1f - introProgress;
            float introOffset = -(logoAnchor.Y + maximumLogoSize.Y * 0.5f) * remaining * remaining * remaining;
            Vector2 drift = new((float)Math.Cos(logoTime * 0.3) * 3.9f, (float)Math.Sin(logoTime * 0.5) * 15f);
            Vector2 drawPos = logoAnchor + drift * opacity + new Vector2(0f, introOffset);
            bool highlightLogo = false;
            float pressDepth = 0f;
            float flare = 1f;
            if (onHome && !cameraMode && introProgress >= 1f)
            {
                controls.LogoMenu.SetLogo(
                    _themeTransitionSystem.LogoBounds(drawPos, maximumLogoSize),
                    _themeTransitionSystem.LogoBounds(logoAnchor, maximumLogoSize, resting: true),
                    _themeTransitionSystem.GetLogoHit(drawPos, maximumLogoSize),
                    default,
                    _themeTransitionSystem.LogoFocusPoint);
                highlightLogo = controls.HighlightLogo;
                pressDepth = controls.LogoMenu.LogoPressDepth;
                flare = controls.LogoMenu.LogoFlare;
            }

            spriteBatch.End();
            float focus = highlightLogo ? 1f : 0f;
            Effect glassEffect = _glassEffect.Value;
            _themeTransitionSystem.SetRuinsTitleEffect(glassEffect, opacity, focus, pressDepth, flare);
            _themeTransitionSystem.DrawBackground(spriteBatch, _glass, glassEffect, _wallpaperMotion, _snowfall,
                elapsedSeconds, _foregroundPending, ribbonHeight);
            if (controls.IsCompositingThemeInterface)
            {
                DrawSceneForeground(spriteBatch);
                controls.BeginThemeInterface(spriteBatch.GraphicsDevice);
            }

            float recoil = MathF.Sin(MathHelper.Pi * Math.Min(1f, flare * 2.8f)) * (1f - flare);
            Vector2 responsivePosition = drawPos + new Vector2(0f, MathF.Round(3f * pressDepth - 2f * recoil));
            _themeTransitionSystem.DrawLogo(spriteBatch, glassEffect, responsivePosition, maximumLogoSize,
                opacity, focus, pressDepth, flare);
            if (!cameraMode)
            {
                Vector2 versionAnchor = _themeTransitionSystem.GetVersionPlacement(drawPos, maximumLogoSize);
                DynamicSpriteFont fallbackVersionFont = DialogueFontSystem.GetFont(DialogueFontPreset.OrangeFont);
                DynamicSpriteFont bodyFont = MainMenuFontSystem.Body;
                DynamicSpriteFont versionFont = MainMenuFontSystem.IsCustom(bodyFont) ? bodyFont : fallbackVersionFont;
                _versionMist.Draw(spriteBatch, _versionEffect.Value, versionFont, fallbackVersionFont,
                    _versionLabel, versionAnchor, MathHelper.Clamp(maximumLogoSize.Y / 173f, 0.7f, 1f),
                    opacity, Color.Lerp(Color.White, SceneLighting.Highlight, 0.43f), Main.UIScaleMatrix);
            }

            spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.menuMode == 0 ? SamplerState.LinearClamp : SamplerState.PointClamp,
                DepthStencilState.None, 
                Main.Rasterizer, 
                null, 
                Main.UIScaleMatrix
            );

            if (Main.menuMode == 0)
            {
                _qqGroupLinkWasDown = false;
                return false;
            }

            // 在左上角添加自定义文本
            // 多行文本内容
            string linesText = TeamThanksText;
            linesText = linesText.Replace("\r\n", "\n");
            string[] lines = linesText.Split('\n');
            
            Vector2 basePosition = new Vector2(20, 20);
            float lineHeight = FontAssets.MouseText.Value.MeasureString("A").Y * 1.5f;
            
            // 动态彩色效果 - 随时间变化的颜色
            float hue = (float)(Main.timeForVisualEffects * 0.01 % 1.0);
            Color dynamicColor = Main.hslToRgb(hue, 1f, 0.75f);
            
            // 绘制每行文本
            for (int i = 0; i < lines.Length; i++)
            {
                Vector2 position = basePosition + new Vector2(0, lineHeight * i);
                Color textColor = i == lines.Length - 1 ? dynamicColor : Color.White;
                
                // 添加轻微的动态偏移效果
                if (i == lines.Length - 1)
                {
                    float offset = (float)Math.Sin(Main.timeForVisualEffects * 0.05) * 3f;
                    position.X += offset;
                    
                    // 为最后一行添加粒子光晕效果
                    if (Main.rand.NextBool(3)) // 控制粒子生成频率
                    {
                        Vector2 particlePos = position + new Vector2(
                            Main.rand.NextFloat(-50, 50),
                            Main.rand.NextFloat(-10, 10));
                        
                        Dust dust = Dust.NewDustPerfect(
                            particlePos,
                            DustID.GemSapphire, // 使用蓝宝石色粒子
                            Vector2.Zero,
                            0, dynamicColor, 1.5f);
                        
                        dust.noGravity = true;
                        dust.fadeIn = 1f;
                        
                        // 根据动态颜色调整粒子颜色
                        dust.color = dynamicColor * 0.7f;
                    }
                }
                
                spriteBatch.DrawString(FontAssets.MouseText.Value, lines[i], position, textColor);
            }

            DrawQQGroupLink(spriteBatch, basePosition + new Vector2(0f, lineHeight * lines.Length));

            return false;
        }

        private static string GetMenuText(string key, string zhFallback, string enFallback)
        {
            string value = Language.GetTextValue(key);
            if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
                return LuxcinderLanguageSystem.CultureName.StartsWith("zh") ? zhFallback : enFallback;

            return value;
        }

        internal static string TeamThanksText => GetMenuText(TeamThanksTextKey, TeamThanksFallbackZh, TeamThanksFallbackEn);
        internal static string CommunityLinkText => GetMenuText(QQGroupTextKey, QQGroupTextFallbackZh, QQGroupTextFallbackEn);
        internal static string CommunityLinkHint => GetMenuText(QQGroupHintKey, QQGroupHintFallbackZh, QQGroupHintFallbackEn);
        internal static void CopyCommunityGroupNumber() => Platform.Get<IClipboard>().Value = QQGroupNumber;

        private void DrawQQGroupLink(SpriteBatch spriteBatch, Vector2 position)
        {
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            string text = CommunityLinkText;
            Vector2 size = font.MeasureString(text);
            Rectangle hitBounds = new(
                (int)MathF.Floor(position.X),
                (int)MathF.Floor(position.Y),
                Math.Max(1, (int)MathF.Ceiling(size.X)),
                Math.Max(1, (int)MathF.Ceiling(size.Y)));

            bool hovering = hitBounds.Contains(Main.mouseX, Main.mouseY);
            bool mouseDown = Main.hasFocus && Main.mouseLeft;
            if (hovering && mouseDown && !_qqGroupLinkWasDown)
            {
                SoundEngine.PlaySound(SoundID.MenuOpen);
                CopyCommunityGroupNumber();
            }
            _qqGroupLinkWasDown = mouseDown;

            Color linkColor = hovering ? new Color(255, 222, 135) : new Color(220, 220, 225);
            spriteBatch.DrawString(font, text, position, linkColor);

            if (!hovering)
                return;

            const float HintScale = 0.7f;
            string hint = CommunityLinkHint;
            Vector2 hintPosition = position + new Vector2(0f, size.Y + 2f);
            spriteBatch.DrawString(font, hint, hintPosition + Vector2.One, Color.Black * 0.8f,
                0f, Vector2.Zero, HintScale, SpriteEffects.None, 0f);
            spriteBatch.DrawString(font, hint, hintPosition, Color.White,
                0f, Vector2.Zero, HintScale, SpriteEffects.None, 0f);
        }

    }



}
