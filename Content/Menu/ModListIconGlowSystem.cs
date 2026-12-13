using System.Reflection;
using Luxcinder.Common.Hooking;
using ReLogic.Content;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.Menu
{
    public sealed partial class ModListIconGlowSystem : ModSystem
    {
        private const string TargetModName = "Luxcinder";
        private const float TimeScale = 0.5f;

        private static bool _hooksInstalled;
        private static bool _active;
        private static Mod _mod;
        private static bool _useModItemDrawSelfBackdrop;

        private static MethodInfo _uiElementDrawMethod;
        private static Action<Action<UIElement, SpriteBatch>, UIElement, SpriteBatch> _hookUIElementDrawDelegate;
        private static MethodInfo _uiTextDrawSelfMethod;
        private static Action<Action<UIText, SpriteBatch>, UIText, SpriteBatch> _hookUITextDrawSelfDelegate;
        private static MethodInfo _uiPanelDrawSelfMethod;
        private static Action<Action<UIPanel, SpriteBatch>, UIPanel, SpriteBatch> _hookUIPanelDrawSelfDelegate;
        private static MethodInfo _uiModItemDrawSelfMethod;
        private static Action<Action<object, SpriteBatch>, object, SpriteBatch> _hookUIModItemDrawSelfDelegate;
        private static MethodInfo _uiModDownloadItemDrawSelfMethod;
        private static Action<Action<object, SpriteBatch>, object, SpriteBatch> _hookUIModDownloadItemDrawSelfDelegate;

        private static readonly Color BrandGold = new(255, 214, 90);
        private static readonly Color BrandInk = new(18, 14, 20);
        private static readonly Color BrandLavender = new(201, 184, 232);
        private static readonly Color BrandPhantom = new(154, 149, 232);

        public override void OnModLoad()
        {
            if (!Main.dedServ)
                Main.OnPreDraw += InitializeOnModList;
        }

        private void InitializeOnModList(GameTime _)
        {
            if (!Main.gameMenu || Main.MenuUI?.CurrentState?.GetType().FullName is not
                ("Terraria.ModLoader.UI.UIMods" or "Terraria.ModLoader.UI.ModBrowser.UIModBrowser"))
                return;

            Main.OnPreDraw -= InitializeOnModList;
            _active = true;
            _mod = Mod;

            _mod?.Logger?.Info("[Luxcinder] ModListIconGlowSystem loaded (Mods list UI overlays enabled).");

            _uiElementElementsField = typeof(UIElement).GetField("_elements", BindingFlags.Instance | BindingFlags.NonPublic);
            _uiElementElementsProperty = typeof(UIElement).GetProperty("Elements", BindingFlags.Instance | BindingFlags.Public);

            Type uiTextType = typeof(UIText);
            _uiTextGetTextMethod = uiTextType.GetMethod("GetText", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, binder: null, types: Type.EmptyTypes, modifiers: null);
            _uiTextTextProperty = uiTextType.GetProperty("Text", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            _uiTextTextField = uiTextType.GetField("_text", BindingFlags.Instance | BindingFlags.NonPublic) ?? uiTextType.GetField("Text", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            _uiTextScaleProperty = uiTextType.GetProperty("TextScale", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            _uiTextScaleField = uiTextType.GetField("_textScale", BindingFlags.Instance | BindingFlags.NonPublic);
            _uiTextIsLargeProperty = uiTextType.GetProperty("IsLarge", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            _uiTextIsLargeField = uiTextType.GetField("_isLarge", BindingFlags.Instance | BindingFlags.NonPublic);

            _uiModItemType = typeof(ModLoader).Assembly.GetType("Terraria.ModLoader.UI.UIModItem", throwOnError: false);
            _uiModItemModNameProperty = _uiModItemType?.GetProperty("ModName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            _uiModItemLocalModField = _uiModItemType?.GetField("_mod", BindingFlags.Instance | BindingFlags.NonPublic);

            Type localModType = typeof(ModLoader).Assembly.GetType("Terraria.ModLoader.Core.LocalMod", throwOnError: false);
            _localModNameProperty = localModType?.GetProperty("Name", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            _localModNameField = localModType?.GetField("Name", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            _localModEnabledProperty = localModType?.GetProperty("Enabled", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            _localModEnabledField = localModType?.GetField("Enabled", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            _uiModDownloadItemType = typeof(ModLoader).Assembly.GetType("Terraria.ModLoader.UI.ModBrowser.UIModDownloadItem", throwOnError: false);
            Type modDownloadItemType = typeof(ModLoader).Assembly.GetType("Terraria.ModLoader.UI.ModBrowser.ModDownloadItem", throwOnError: false);

            _uiModDownloadItemModDownloadField = _uiModDownloadItemType?.GetField("ModDownload", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            _modDownloadItemModNameField = modDownloadItemType?.GetField("ModName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            _trackedModNameTexts ??= new Dictionary<UIText, long>(ReferenceEqualityComparer<UIText>.Instance);
            _trackedModNameTextIntensity ??= new Dictionary<UIText, float>(ReferenceEqualityComparer<UIText>.Instance);
            _trackedBackgroundPanels ??= new Dictionary<UIPanel, long>(ReferenceEqualityComparer<UIPanel>.Instance);
            _trackedBackgroundPanelIntensity ??= new Dictionary<UIPanel, float>(ReferenceEqualityComparer<UIPanel>.Instance);
            _trackedActionButtons ??= new Dictionary<UIElement, long>(ReferenceEqualityComparer<UIElement>.Instance);
            _trackedActionButtonIntensity ??= new Dictionary<UIElement, float>(ReferenceEqualityComparer<UIElement>.Instance);
            _trackedActionButtonKind ??= new Dictionary<UIElement, ActionButtonKind>(ReferenceEqualityComparer<UIElement>.Instance);
            _trackedEnableToggleState ??= new Dictionary<UIElement, bool>(ReferenceEqualityComparer<UIElement>.Instance);

            if (DebugActionButtons)
            {
                _debugRectsFrame ??= new Dictionary<UIElement, long>(ReferenceEqualityComparer<UIElement>.Instance);
                _debugRects ??= new Dictionary<UIElement, DebugRects>(ReferenceEqualityComparer<UIElement>.Instance);
            }

            const string helpAssetPath = "Luxcinder/Content/Menu/ModManagementTextures/Help";
            if (ModContent.HasAsset(helpAssetPath))
                _helpIconAsset = ModContent.Request<Texture2D>(helpAssetPath, AssetRequestMode.ImmediateLoad);

            const string enabledToggleAssetPath = "Luxcinder/Content/Menu/ModManagementTextures/ModHasBeenEnabled";
            if (ModContent.HasAsset(enabledToggleAssetPath))
                _modEnabledToggleAsset = ModContent.Request<Texture2D>(enabledToggleAssetPath, AssetRequestMode.ImmediateLoad);

            const string disabledToggleAssetPath = "Luxcinder/Content/Menu/ModManagementTextures/ModHasBeenDisabled";
            if (ModContent.HasAsset(disabledToggleAssetPath))
                _modDisabledToggleAsset = ModContent.Request<Texture2D>(disabledToggleAssetPath, AssetRequestMode.ImmediateLoad);

            if (!_hooksInstalled)
            {
                _uiElementDrawMethod = typeof(UIElement).GetMethod("Draw", BindingFlags.Instance | BindingFlags.Public);
                if (_uiElementDrawMethod != null)
                {
                    _hookUIElementDrawDelegate = HookUIElementDraw;
                    MonoModHooks.Add(
                        _uiElementDrawMethod,
                        _hookUIElementDrawDelegate);
                }

                _uiTextDrawSelfMethod = typeof(UIText).GetMethod("DrawSelf", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_uiTextDrawSelfMethod != null)
                {
                    _hookUITextDrawSelfDelegate = HookUITextDrawSelf;
                    MonoModHooks.Add(
                        _uiTextDrawSelfMethod,
                        _hookUITextDrawSelfDelegate);
                }

                _uiPanelDrawSelfMethod = typeof(UIPanel).GetMethod("DrawSelf", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_uiPanelDrawSelfMethod != null)
                {
                    _hookUIPanelDrawSelfDelegate = HookUIPanelDrawSelf;
                    MonoModHooks.Add(
                        _uiPanelDrawSelfMethod,
                        _hookUIPanelDrawSelfDelegate);
                }

                // 背景最稳的钩子：直接挂到 UIModItem/UIModDownloadItem 的 DrawSelf 上，避免猜 panel 失败导致“宇宙背景消失”
                try
                {
                    _uiModItemDrawSelfMethod = _uiModItemType?.GetMethod("DrawSelf", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (_uiModItemDrawSelfMethod != null)
                    {
                        _hookUIModItemDrawSelfDelegate = HookUIModItemDrawSelf;
                        MonoModHooks.Add(
                            _uiModItemDrawSelfMethod,
                            _hookUIModItemDrawSelfDelegate);
                        _useModItemDrawSelfBackdrop = true;
                    }
                }
                catch
                {
                }

                try
                {
                    _uiModDownloadItemDrawSelfMethod = _uiModDownloadItemType?.GetMethod("DrawSelf", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (_uiModDownloadItemDrawSelfMethod != null)
                    {
                        _hookUIModDownloadItemDrawSelfDelegate = HookUIModDownloadItemDrawSelf;
                        MonoModHooks.Add(
                            _uiModDownloadItemDrawSelfMethod,
                            _hookUIModDownloadItemDrawSelfDelegate);
                        _useModItemDrawSelfBackdrop = true;
                    }
                }
                catch
                {
                }

                if (_useModItemDrawSelfBackdrop)
                    _mod?.Logger?.Info("[Luxcinder] Installed DrawSelf backdrop hooks for mod list items.");
                else
                    _mod?.Logger?.Warn("[Luxcinder] Failed to install DrawSelf backdrop hooks; falling back to panel tracking.");

                _hooksInstalled = true;
            }
        }

        public override void OnModUnload()
        {
            Main.OnPreDraw -= InitializeOnModList;
            if (_hooksInstalled)
            {
                MonoModHookLifecycle.TryRemove(_uiElementDrawMethod, _hookUIElementDrawDelegate, Mod, "ModListIconGlow: UIElement.Draw");
                MonoModHookLifecycle.TryRemove(_uiTextDrawSelfMethod, _hookUITextDrawSelfDelegate, Mod, "ModListIconGlow: UIText.DrawSelf");
                MonoModHookLifecycle.TryRemove(_uiPanelDrawSelfMethod, _hookUIPanelDrawSelfDelegate, Mod, "ModListIconGlow: UIPanel.DrawSelf");
                MonoModHookLifecycle.TryRemove(_uiModItemDrawSelfMethod, _hookUIModItemDrawSelfDelegate, Mod, "ModListIconGlow: UIModItem.DrawSelf");
                MonoModHookLifecycle.TryRemove(_uiModDownloadItemDrawSelfMethod, _hookUIModDownloadItemDrawSelfDelegate, Mod, "ModListIconGlow: UIModDownloadItem.DrawSelf");
            }

            _active = false;
            _mod = null;
            _useModItemDrawSelfBackdrop = false;
            _hooksInstalled = false;

            _uiElementDrawMethod = null;
            _hookUIElementDrawDelegate = null;
            _uiTextDrawSelfMethod = null;
            _hookUITextDrawSelfDelegate = null;
            _uiPanelDrawSelfMethod = null;
            _hookUIPanelDrawSelfDelegate = null;
            _uiModItemDrawSelfMethod = null;
            _hookUIModItemDrawSelfDelegate = null;
            _uiModDownloadItemDrawSelfMethod = null;
            _hookUIModDownloadItemDrawSelfDelegate = null;

            _uiElementElementsField = null;
            _uiElementElementsProperty = null;

            _uiModItemType = null;
            _uiModItemModNameProperty = null;
            _uiModItemLocalModField = null;
            _localModNameProperty = null;
            _localModNameField = null;
            _localModEnabledProperty = null;
            _localModEnabledField = null;

            _uiModDownloadItemType = null;
            _uiModDownloadItemModDownloadField = null;
            _modDownloadItemModNameField = null;

            _uiTextGetTextMethod = null;
            _uiTextTextProperty = null;
            _uiTextTextField = null;
            _uiTextScaleProperty = null;
            _uiTextScaleField = null;
            _uiTextIsLargeProperty = null;
            _uiTextIsLargeField = null;

            DisposeGeneratedTextures();

            _trackedModNameTexts?.Clear();
            _trackedModNameTexts = null;
            _trackedModNameTextIntensity?.Clear();
            _trackedModNameTextIntensity = null;
            _trackedBackgroundPanels?.Clear();
            _trackedBackgroundPanels = null;
            _trackedBackgroundPanelIntensity?.Clear();
            _trackedBackgroundPanelIntensity = null;
            _trackedActionButtons?.Clear();
            _trackedActionButtons = null;
            _trackedActionButtonIntensity?.Clear();
            _trackedActionButtonIntensity = null;
            _trackedActionButtonKind?.Clear();
            _trackedActionButtonKind = null;
            _helpIconAsset = null;
            _modEnabledToggleAsset = null;
            _modDisabledToggleAsset = null;
            _trackedEnableToggleState?.Clear();
            _trackedEnableToggleState = null;
            _debugRectsFrame?.Clear();
            _debugRectsFrame = null;
            _debugRects?.Clear();
            _debugRects = null;
            _lastTrackedCleanupFrame = 0;
            _lastDebugLogFrame = 0;
        }

        private static void HookUIElementDraw(Action<UIElement, SpriteBatch> orig, UIElement self, SpriteBatch spriteBatch)
        {
            if (orig == null)
                return;

            if (_active && self != null && spriteBatch != null && IsTrackedActionButton(self, out ActionButtonKind kind))
            {
                if (kind == ActionButtonKind.EnableToggle)
                {
                    DrawLuxcinderEnableToggleOverlay(spriteBatch, self);
                    return;
                }

                if (kind == ActionButtonKind.Help)
                {
                    orig(self, spriteBatch);
                    DrawLuxcinderHelpIconOverlay(spriteBatch, self);
                    return;
                }

                orig(self, spriteBatch);
                DrawLuxcinderActionButtonOverlay(spriteBatch, self, kind);
                return;
            }

            if (!_active || self == null || spriteBatch == null || !TryGetLuxcinderModListItem(self, out float extraIntensity))
            {
                orig(self, spriteBatch);
                return;
            }

            TrackModNameUIText(self, extraIntensity);

            bool isInstalledModItem = TryGetLuxcinderLocalModEnabled(self, out _);
            if (isInstalledModItem)
                TrackModListActionButtons(self, extraIntensity);

            if (!_useModItemDrawSelfBackdrop)
            {
                UIPanel panel = FindLikelyBackgroundPanelByOverlap(self);
                if (panel != null)
                    TrackBackgroundPanel(panel, extraIntensity);
            }

            orig(self, spriteBatch);

            if (isInstalledModItem)
            {
                DrawEnableToggleOverlayFallback(spriteBatch, self);
                DrawHelpOverlayFallback(spriteBatch, self, extraIntensity);
            }

            if (DebugActionButtons && IsDebugHotkeyDown())
                DrawDebugRectsIfAny(spriteBatch, self);
        }

        private static void HookUIPanelDrawSelf(Action<UIPanel, SpriteBatch> orig, UIPanel self, SpriteBatch spriteBatch)
        {
            if (orig == null)
                return;

            orig(self, spriteBatch);

            if (!_active || self == null || spriteBatch == null)
                return;

            if (!IsTrackedBackgroundPanel(self, out float intensityScale))
                return;

            EnsureTextures();
            if (_softParticleTexture == null || _softParticleTexture.IsDisposed)
                return;

            DrawCosmicBackdrop(spriteBatch, self.GetDimensions(), intensityScale);
            DrawWatermark(spriteBatch, self.GetDimensions(), intensityScale);

            if (DebugActionButtons && IsDebugHotkeyDown())
            {
                Rectangle r = ToInsetRectangle(self.GetDimensions(), inset: 0);
                DrawRectOutline(spriteBatch, r, new Color(80, 150, 255) * 0.85f, thickness: 2);
            }
        }

        private static void HookUIModItemDrawSelf(Action<object, SpriteBatch> orig, object self, SpriteBatch spriteBatch)
        {
            if (orig == null)
                return;

            orig(self, spriteBatch);

            if (!_active || self == null || spriteBatch == null || _uiModItemType == null || !_uiModItemType.IsInstanceOfType(self))
                return;

            string modName = GetModNameFromModItem(self);
            if (!string.Equals(modName, TargetModName, StringComparison.OrdinalIgnoreCase))
                return;

            if (self is not UIElement element)
                return;

            EnsureTextures();
            if (_softParticleTexture == null || _softParticleTexture.IsDisposed)
                return;

            float intensity = element.IsMouseHovering ? 1.25f : 1f;
            DrawCosmicBackdrop(spriteBatch, element.GetDimensions(), intensity);
            DrawWatermark(spriteBatch, element.GetDimensions(), intensity);

            if (DebugActionButtons && IsDebugHotkeyDown())
            {
                Rectangle r = ToInsetRectangle(element.GetDimensions(), inset: 0);
                DrawRectOutline(spriteBatch, r, new Color(120, 190, 255) * 0.85f, thickness: 2);
            }
        }

        private static void HookUIModDownloadItemDrawSelf(Action<object, SpriteBatch> orig, object self, SpriteBatch spriteBatch)
        {
            if (orig == null)
                return;

            orig(self, spriteBatch);

            if (!_active || self == null || spriteBatch == null || _uiModDownloadItemType == null || !_uiModDownloadItemType.IsInstanceOfType(self))
                return;

            string modName = GetModNameFromDownloadItem(self);
            if (!string.Equals(modName, TargetModName, StringComparison.OrdinalIgnoreCase))
                return;

            if (self is not UIElement element)
                return;

            EnsureTextures();
            if (_softParticleTexture == null || _softParticleTexture.IsDisposed)
                return;

            float intensity = element.IsMouseHovering ? 1.25f : 1f;
            DrawCosmicBackdrop(spriteBatch, element.GetDimensions(), intensity);
            DrawWatermark(spriteBatch, element.GetDimensions(), intensity);

            if (DebugActionButtons && IsDebugHotkeyDown())
            {
                Rectangle r = ToInsetRectangle(element.GetDimensions(), inset: 0);
                DrawRectOutline(spriteBatch, r, new Color(120, 190, 255) * 0.85f, thickness: 2);
            }
        }

        private static void HookUITextDrawSelf(Action<UIText, SpriteBatch> orig, UIText self, SpriteBatch spriteBatch)
        {
            if (orig == null)
                return;

            if (_active && self != null && spriteBatch != null && IsTrackedModNameText(self))
            {
                DrawLuxcinderMarqueeText(spriteBatch, self);
                return;
            }

            orig(self, spriteBatch);
        }
    }
}
