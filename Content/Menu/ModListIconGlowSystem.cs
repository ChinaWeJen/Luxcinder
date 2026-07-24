using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Luxcinder.Common.Hooking;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.Menu
{
    public sealed class ModListIconGlowSystem : ModSystem
    {
        private const string TargetModName = "Luxcinder";
        private const float TimeScale = 0.5f;
        // 调试：按住 LeftShift 显示识别框 + 输出一次性日志（默认关闭，避免误触/闪烁）
        private static bool DebugActionButtons = false;
        private const float EnableToggleGlobalScale = 1.01f; // 手调：按钮贴图 + 文本同时缩放（1.05 = +5%）
        private const float EnableToggleDrawScale = 0.70f;
        private const float EnableToggleOffsetXFraction = -0.02f; // 手调：负数往左、正数往右（相对按钮原始宽度）
        private const float EnableToggleLabelOffsetYFraction = 0.30f; // 手调：文本往下偏移（相对按钮高度）
        private const float EnableToggleLabelOffsetYPixels = -2f; // 手调：文本像素级 Y 偏移（负数上移）
        private const float EnableToggleLabelScaleMultiplier = 1.45f; // 手调：文本大小倍率（1.2 = +20%）
        private const float EnableToggleLabelExtraScale = 1.10f; // 手调：额外缩放（1.10 = +10%）
        private const float EnableToggleBaseXFactor = 0.80f; // fallback 推算按钮位置：越小越靠左

        private const float HelpButtonFillAlphaMultiplier = 0f; // 手调：帮助按钮底色强度（越小越不黑）
        private const float HelpIconOffsetXPixels = 7f; // 手调：帮助贴图向右（像素）
        private const float HelpIconOffsetYPixels = 16f; // 手调：帮助贴图向下（像素）
        private const float HelpIconScaleMultiplier = 1f; // 手调：帮助贴图缩放（1.10 = +10%）

        private const string EnableToggleLabelActiveKey = "Mods.Luxcinder.UI.ModManagement.Active";
        private const string EnableToggleLabelInactiveKey = "Mods.Luxcinder.UI.ModManagement.Inactive";

        private const int DustCount = 220;
        private const int StarCount = 52;
        private const int GalaxyCount = 10;

        private const int NebulaTextureWidth = 384;
        private const int NebulaTextureHeight = 192;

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

        private static FieldInfo _uiElementElementsField;
        private static PropertyInfo _uiElementElementsProperty;

        private static Type _uiModItemType;
        private static PropertyInfo _uiModItemModNameProperty;
        private static FieldInfo _uiModItemLocalModField;
        private static PropertyInfo _localModNameProperty;
        private static FieldInfo _localModNameField;
        private static PropertyInfo _localModEnabledProperty;
        private static FieldInfo _localModEnabledField;

        private static Type _uiModDownloadItemType;
        private static FieldInfo _uiModDownloadItemModDownloadField;
        private static FieldInfo _modDownloadItemModNameField;

        private static MethodInfo _uiTextGetTextMethod;
        private static PropertyInfo _uiTextTextProperty;
        private static FieldInfo _uiTextTextField;
        private static PropertyInfo _uiTextScaleProperty;
        private static FieldInfo _uiTextScaleField;
        private static PropertyInfo _uiTextIsLargeProperty;
        private static FieldInfo _uiTextIsLargeField;

        private static Texture2D _softParticleTexture;
        private static Texture2D _nebulaTexture;
        private static Texture2D _galaxyTexture;
        private static Texture2D[] _cornerMaskTextures;
        private static GraphicsDevice _generatedTextureDevice;
        private static Asset<Texture2D> _helpIconAsset;
        private static Asset<Texture2D> _modEnabledToggleAsset;
        private static Asset<Texture2D> _modDisabledToggleAsset;

        private static Dictionary<UIText, long> _trackedModNameTexts;
        private static Dictionary<UIText, float> _trackedModNameTextIntensity;
        private static Dictionary<UIPanel, long> _trackedBackgroundPanels;
        private static Dictionary<UIPanel, float> _trackedBackgroundPanelIntensity;
        private static Dictionary<UIElement, long> _trackedActionButtons;
        private static Dictionary<UIElement, float> _trackedActionButtonIntensity;
        private static Dictionary<UIElement, ActionButtonKind> _trackedActionButtonKind;
        private static Dictionary<UIElement, bool> _trackedEnableToggleState;
        private static long _lastTrackedCleanupFrame;

        private static Dictionary<UIElement, long> _debugRectsFrame;
        private static Dictionary<UIElement, DebugRects> _debugRects;
        private static long _lastDebugLogFrame;

        private static readonly Color BrandGold = new(255, 214, 90);
        private static readonly Color BrandInk = new(18, 14, 20);
        private static readonly Color BrandLavender = new(201, 184, 232);
        private static readonly Color BrandPhantom = new(154, 149, 232);

        private enum ActionButtonKind : byte
        {
            EnableToggle = 0,
            Generic = 1,
            Help = 2,
        }

        private readonly struct DebugRects
        {
            public readonly Rectangle Root;
            public readonly Rectangle Enable;
            public readonly Rectangle Help;
            public readonly bool HasEnable;
            public readonly bool HasHelp;
            public readonly string EnableType;
            public readonly string HelpType;

            public DebugRects(Rectangle root, Rectangle enable, Rectangle help, bool hasEnable, bool hasHelp, string enableType, string helpType)
            {
                Root = root;
                Enable = enable;
                Help = help;
                HasEnable = hasEnable;
                HasHelp = hasHelp;
                EnableType = enableType;
                HelpType = helpType;
            }
        }

        public override void OnModLoad()
        {
            if (Main.dedServ)
                return;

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

        private static UIPanel FindLikelyBackgroundPanel(UIElement root)
        {
            if (root == null)
                return null;

            if (root is UIPanel rootPanel)
                return rootPanel;

            CalculatedStyle rootStyle = root.GetDimensions();
            Rectangle rootRect = ToInsetRectangle(rootStyle, inset: 0);
            if (rootRect.Width <= 2 || rootRect.Height <= 2)
                return null;

            UIPanel best = null;
            float bestScore = float.PositiveInfinity;
            int bestArea = 0;

            var stack = new Stack<UIElement>();
            stack.Push(root);

            while (stack.Count > 0)
            {
                UIElement cur = stack.Pop();

                if (cur is UIPanel p && !ReferenceEquals(p, root))
                {
                    CalculatedStyle s = p.GetDimensions();
                    Rectangle r = ToInsetRectangle(s, inset: 0);
                    if (r.Width > 2 && r.Height > 2)
                    {
                        float wRatio = r.Width / (float)rootRect.Width;
                        float hRatio = r.Height / (float)rootRect.Height;

                        // 背景面板通常几乎等宽/等高；按钮/开关通常小很多，直接剔除
                        if (wRatio >= 0.80f && hRatio >= 0.80f)
                        {
                            float score = MathF.Abs(r.Width - rootRect.Width) + MathF.Abs(r.Height - rootRect.Height);
                            int area = r.Width * r.Height;

                            if (score < bestScore || (MathF.Abs(score - bestScore) < 0.01f && area > bestArea))
                            {
                                best = p;
                                bestScore = score;
                                bestArea = area;
                            }
                        }
                    }
                }

                foreach (UIElement child in EnumerateChildren(cur))
                    stack.Push(child);
            }

            return best;
        }

        private static UIPanel FindLikelyBackgroundPanelByOverlap(UIElement root)
        {
            if (root == null)
                return null;

            if (root is UIPanel rootPanel)
                return rootPanel;

            Rectangle rootRect = ToInsetRectangle(root.GetDimensions(), inset: 0);
            if (rootRect.Width <= 2 || rootRect.Height <= 2)
                return null;

            int rootArea = Math.Max(1, rootRect.Width * rootRect.Height);
            int minInterArea = (int)MathF.Round(rootArea * 0.30f);
            int minHeight = (int)MathF.Round(rootRect.Height * 0.55f);

            UIPanel best = null;
            int bestInterArea = 0;
            int bestArea = 0;

            var stack = new Stack<UIElement>();
            stack.Push(root);

            while (stack.Count > 0)
            {
                UIElement cur = stack.Pop();

                if (cur is UIPanel panel && !ReferenceEquals(panel, root))
                {
                    Rectangle r = ToInsetRectangle(panel.GetDimensions(), inset: 0);
                    if (r.Width > 2 && r.Height > 2 && r.Height >= minHeight)
                    {
                        Rectangle inter = Rectangle.Intersect(rootRect, r);
                        int interArea = Math.Max(0, inter.Width) * Math.Max(0, inter.Height);
                        if (interArea >= minInterArea)
                        {
                            int area = r.Width * r.Height;

                            if (interArea > bestInterArea || (interArea == bestInterArea && area > bestArea))
                            {
                                best = panel;
                                bestInterArea = interArea;
                                bestArea = area;
                            }
                        }
                    }
                }

                foreach (UIElement child in EnumerateChildren(cur))
                    stack.Push(child);
            }

            return best;
        }

        private static void TrackBackgroundPanel(UIPanel panel, float intensityScale)
        {
            if (panel == null)
                return;

            long frame = (long)Main.GameUpdateCount;
            _trackedBackgroundPanels ??= new Dictionary<UIPanel, long>(ReferenceEqualityComparer<UIPanel>.Instance);
            _trackedBackgroundPanels[panel] = frame;

            _trackedBackgroundPanelIntensity ??= new Dictionary<UIPanel, float>(ReferenceEqualityComparer<UIPanel>.Instance);
            _trackedBackgroundPanelIntensity[panel] = intensityScale;

            if (frame - _lastTrackedCleanupFrame > 240)
            {
                CleanupTrackedTexts(frame);
                _lastTrackedCleanupFrame = frame;
            }
        }

        private static bool IsTrackedBackgroundPanel(UIPanel panel, out float intensityScale)
        {
            intensityScale = 1f;

            if (panel == null || _trackedBackgroundPanels == null)
                return false;

            if (!_trackedBackgroundPanels.TryGetValue(panel, out long frame))
                return false;

            long now = (long)Main.GameUpdateCount;
            if (Math.Abs(now - frame) > 1)
                return false;

            if (_trackedBackgroundPanelIntensity != null && _trackedBackgroundPanelIntensity.TryGetValue(panel, out float v))
                intensityScale = MathHelper.Clamp(v, 0.8f, 1.35f);

            return true;
        }

        private static bool TryGetLuxcinderModListItem(UIElement element, out float extraIntensity)
        {
            extraIntensity = 1f;
            if (element == null)
                return false;

            if (_uiModItemType != null && _uiModItemType.IsInstanceOfType(element))
            {
                string modName = GetModNameFromModItem(element);
                if (!string.Equals(modName, TargetModName, StringComparison.OrdinalIgnoreCase))
                    return false;

                extraIntensity = element.IsMouseHovering ? 1.25f : 1f;
                return true;
            }

            if (_uiModDownloadItemType != null && _uiModDownloadItemType.IsInstanceOfType(element))
            {
                string modName = GetModNameFromDownloadItem(element);
                if (!string.Equals(modName, TargetModName, StringComparison.OrdinalIgnoreCase))
                    return false;

                extraIntensity = element.IsMouseHovering ? 1.25f : 1f;
                return true;
            }

            return false;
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

        private static string GetModNameFromModItem(object modItem)
        {
            try
            {
                string modName = (string)_uiModItemModNameProperty?.GetValue(modItem);
                if (!string.IsNullOrWhiteSpace(modName))
                    return modName;

                object localMod = _uiModItemLocalModField?.GetValue(modItem);
                if (localMod == null)
                    return null;

                modName = (string)_localModNameProperty?.GetValue(localMod);
                if (!string.IsNullOrWhiteSpace(modName))
                    return modName;

                return (string)_localModNameField?.GetValue(localMod);
            }
            catch
            {
                return null;
            }
        }

        private static bool TryGetLuxcinderLocalModEnabled(object modItem, out bool enabled)
        {
            enabled = false;

            try
            {
                object localMod = _uiModItemLocalModField?.GetValue(modItem);
                if (localMod == null)
                    return false;

                object v = _localModEnabledProperty?.GetValue(localMod);
                if (v is bool b)
                {
                    enabled = b;
                    return true;
                }

                v = _localModEnabledField?.GetValue(localMod);
                if (v is bool bb)
                {
                    enabled = bb;
                    return true;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        private static string GetModNameFromDownloadItem(object downloadItem)
        {
            try
            {
                object modDownload = _uiModDownloadItemModDownloadField?.GetValue(downloadItem);
                return (string)_modDownloadItemModNameField?.GetValue(modDownload);
            }
            catch
            {
                return null;
            }
        }

        private static void TrackModNameUIText(UIElement root, float intensityScale)
        {
            if (root == null)
                return;

            long frame = (long)Main.GameUpdateCount;
            _trackedModNameTexts ??= new Dictionary<UIText, long>(ReferenceEqualityComparer<UIText>.Instance);
            _trackedModNameTextIntensity ??= new Dictionary<UIText, float>(ReferenceEqualityComparer<UIText>.Instance);

            bool any = false;
            var stack = new Stack<UIElement>();
            stack.Push(root);

            while (stack.Count > 0)
            {
                UIElement current = stack.Pop();
                if (current is UIText text)
                {
                    string s = SafeGetUIText(text);
                    if (!string.IsNullOrWhiteSpace(s) && s.IndexOf(TargetModName, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _trackedModNameTexts[text] = frame;
                        _trackedModNameTextIntensity[text] = intensityScale;
                        any = true;
                    }
                }

                foreach (UIElement child in EnumerateChildren(current))
                    stack.Push(child);
            }

            if (!any)
                return;

            if (frame - _lastTrackedCleanupFrame > 240)
            {
                CleanupTrackedTexts(frame);
                _lastTrackedCleanupFrame = frame;
            }
        }

        private static bool IsTrackedModNameText(UIText text)
        {
            if (text == null || _trackedModNameTexts == null)
                return false;

            if (!_trackedModNameTexts.TryGetValue(text, out long frame))
                return false;

            return Math.Abs((long)Main.GameUpdateCount - frame) <= 1;
        }

        private static float GetTrackedTextIntensity(UIText text)
        {
            if (text == null || _trackedModNameTextIntensity == null)
                return 1f;

            return _trackedModNameTextIntensity.TryGetValue(text, out float v) ? MathHelper.Clamp(v, 0.8f, 1.35f) : 1f;
        }

        private static void CleanupTrackedTexts(long nowFrame)
        {
            if (_trackedModNameTexts == null || _trackedModNameTexts.Count == 0)
            {
                CleanupTrackedPanels(nowFrame);
                CleanupTrackedButtons(nowFrame);
                return;
            }

            const long ttl = 30;
            List<UIText> remove = null;
            foreach (var kv in _trackedModNameTexts)
            {
                if (nowFrame - kv.Value > ttl)
                {
                    remove ??= new List<UIText>();
                    remove.Add(kv.Key);
                }
            }

            if (remove == null)
                return;

            for (int i = 0; i < remove.Count; i++)
            {
                UIText t = remove[i];
                _trackedModNameTexts.Remove(t);
                _trackedModNameTextIntensity?.Remove(t);
            }

            CleanupTrackedPanels(nowFrame);
            CleanupTrackedButtons(nowFrame);
        }

        private static void CleanupTrackedPanels(long nowFrame)
        {
            if (_trackedBackgroundPanels == null || _trackedBackgroundPanels.Count == 0)
                return;

            const long ttl = 30;
            List<UIPanel> remove = null;
            foreach (var kv in _trackedBackgroundPanels)
            {
                if (nowFrame - kv.Value > ttl)
                {
                    remove ??= new List<UIPanel>();
                    remove.Add(kv.Key);
                }
            }

            if (remove == null)
                return;

            for (int i = 0; i < remove.Count; i++)
            {
                UIPanel p = remove[i];
                _trackedBackgroundPanels.Remove(p);
                _trackedBackgroundPanelIntensity?.Remove(p);
            }
        }

        private static void TrackModListActionButtons(UIElement root, float intensityScale)
        {
            if (root == null)
                return;

            CalculatedStyle rootStyle = root.GetDimensions();
            Rectangle rootRect = ToInsetRectangle(rootStyle, inset: 0);
            if (rootRect.Width <= 8 || rootRect.Height <= 8)
                return;

            long frame = (long)Main.GameUpdateCount;

            var stack = new Stack<UIElement>();
            stack.Push(root);

            Texture2D refEnableTex = _modEnabledToggleAsset?.Value ?? _modDisabledToggleAsset?.Value;
            Rectangle expectedEnable = ComputeEnableToggleRect(rootRect, refEnableTex);
            Rectangle expectedHelp = ComputeHelpButtonRect(rootRect);

            UIElement bestHelp = null;
            int bestHelpArea = 0;
            Rectangle bestHelpRect = default;
            string bestHelpType = null;

            UIElement bestHelpByOverlap = null;
            float bestHelpOverlap = 0f;
            float bestHelpOverlapExpected = 0f;
            float bestHelpOverlapCandidate = 0f;
            int bestHelpOverlapArea = int.MaxValue;
            float bestHelpOverlapSizeDelta = float.MaxValue;
            Rectangle bestHelpOverlapRect = default;
            string bestHelpOverlapType = null;

            UIElement bestEnable = null;
            int bestEnableArea = 0;
            bool bestEnableState = false;
            bool bestEnableStateKnown = false;
            Rectangle bestEnableRect = default;
            string bestEnableType = null;

            UIElement bestEnableByOverlap = null;
            float bestEnableOverlap = 0f;
            int bestEnableOverlapArea = int.MaxValue;
            Rectangle bestEnableOverlapRect = default;
            string bestEnableOverlapType = null;

            while (stack.Count > 0)
            {
                UIElement current = stack.Pop();

                foreach (UIElement child in EnumerateChildren(current))
                    stack.Push(child);

                if (ReferenceEquals(current, root))
                    continue;

                Rectangle r = ToInsetRectangle(current.GetDimensions(), inset: 0);
                if (r.Width <= 0 || r.Height <= 0)
                    continue;

                if (!rootRect.Intersects(r))
                    continue;

                // 如果我们能推算出“期望按钮位置”，优先用 overlap 锁定真正的按钮元素（跨版本布局更稳）
                if (expectedEnable.Width > 0 && expectedEnable.Height > 0)
                {
                    float overlap = GetIntersectionRatio(r, expectedEnable);
                    if (overlap > bestEnableOverlap + 0.001f || (Math.Abs(overlap - bestEnableOverlap) <= 0.001f && (r.Width * r.Height) < bestEnableOverlapArea))
                    {
                        bestEnableOverlap = overlap;
                        bestEnableByOverlap = current;
                        bestEnableOverlapArea = r.Width * r.Height;
                        bestEnableOverlapRect = r;
                        bestEnableOverlapType = current.GetType().FullName;
                    }
                }

                if (expectedHelp.Width > 0 && expectedHelp.Height > 0)
                {
                    float overlapExpected = GetIntersectionRatio(r, expectedHelp);
                    float overlapCandidate = GetIntersectionRatioOverCandidate(r, expectedHelp);
                    float sizeDelta = MathF.Abs(r.Width - expectedHelp.Width) + MathF.Abs(r.Height - expectedHelp.Height);

                    // 对“背景面板/容器”降权：它们往往能 100% 覆盖 expected，但自身面积远大，overlapCandidate 会很低
                    bool sizeClose = sizeDelta <= (expectedHelp.Width + expectedHelp.Height) * 0.55f;
                    float score = (overlapCandidate * 1.20f) + (overlapExpected * 0.30f) - (sizeDelta / Math.Max(1f, expectedHelp.Width + expectedHelp.Height));

                    if (sizeClose && (score > bestHelpOverlap + 0.001f ||
                        (Math.Abs(score - bestHelpOverlap) <= 0.001f && (sizeDelta < bestHelpOverlapSizeDelta - 0.01f ||
                        (Math.Abs(sizeDelta - bestHelpOverlapSizeDelta) <= 0.01f && (r.Width * r.Height) < bestHelpOverlapArea)))))
                    {
                        bestHelpOverlap = score;
                        bestHelpOverlapExpected = overlapExpected;
                        bestHelpOverlapCandidate = overlapCandidate;
                        bestHelpByOverlap = current;
                        bestHelpOverlapArea = r.Width * r.Height;
                        bestHelpOverlapSizeDelta = sizeDelta;
                        bestHelpOverlapRect = r;
                        bestHelpOverlapType = current.GetType().FullName;
                    }
                }

                // 排除“几乎覆盖整条”的大面板，避免误判到整个条目容器
                if (r.Width >= rootRect.Width * 0.78f && r.Height >= rootRect.Height * 0.70f)
                    continue;

                float x01 = (r.Center.X - rootRect.X) / Math.Max(1f, rootRect.Width);
                float y01 = (r.Center.Y - rootRect.Y) / Math.Max(1f, rootRect.Height);
                if (y01 < 0.18f || y01 > 0.82f)
                    continue;

                int area = r.Width * r.Height;

                // 左侧“已启用/已禁用”按钮：优先用“外形 + 内部文本信号”锁定容器元素（不要选到 UIText 本身）
                if (IsEnableToggleContainerCandidate(current, r, rootRect, x01, out bool stateFromText))
                {
                    if (area > bestEnableArea)
                    {
                        bestEnable = current;
                        bestEnableArea = area;
                        bestEnableState = stateFromText;
                        bestEnableStateKnown = true;
                        bestEnableRect = r;
                        bestEnableType = current.GetType().FullName;
                    }

                    continue;
                }

                // 右侧“？”帮助按钮：大方块，靠最右侧（排除顶部那排小图标）
                if (x01 >= 0.82f)
                {
                    float aspect = r.Width / Math.Max(1f, r.Height);
                    bool squareish = aspect >= 0.72f && aspect <= 1.38f;
                    bool tallEnough = r.Height >= rootRect.Height * 0.44f;
                    bool notTooHuge = r.Height <= rootRect.Height * 0.92f && r.Width <= rootRect.Height * 1.10f;
                    bool sizeClose = expectedHelp.Width > 0 ?
                        (MathF.Abs(r.Width - expectedHelp.Width) <= expectedHelp.Width * 0.40f &&
                         MathF.Abs(r.Height - expectedHelp.Height) <= expectedHelp.Height * 0.40f) :
                        true;

                    if (squareish && tallEnough && notTooHuge && sizeClose && area > bestHelpArea)
                    {
                        bestHelp = current;
                        bestHelpArea = area;
                        bestHelpRect = r;
                        bestHelpType = current.GetType().FullName;
                    }

                    continue;
                }

                // 左侧“已启用/开关”按钮：宽矩形，靠左侧
                if (x01 <= 0.52f)
                {
                    float aspect = r.Width / Math.Max(1f, r.Height);
                    bool wide = aspect >= 1.55f;
                    bool heightOk = r.Height >= rootRect.Height * 0.26f && r.Height <= rootRect.Height * 0.72f;
                    bool widthOk = r.Width >= rootRect.Width * 0.12f && r.Width <= rootRect.Width * 0.42f;

                    if (wide && heightOk && widthOk && area > bestEnableArea)
                    {
                        bestEnable = current;
                        bestEnableArea = area;
                        bestEnableStateKnown = false;
                        bestEnableRect = r;
                        bestEnableType = current.GetType().FullName;
                    }
                }
            }

            if (bestEnable == null && bestEnableByOverlap != null && bestEnableOverlap >= 0.30f)
            {
                bestEnable = bestEnableByOverlap;
                bestEnableArea = bestEnableOverlapArea;
                bestEnableStateKnown = false;
                bestEnableRect = bestEnableOverlapRect;
                bestEnableType = bestEnableOverlapType;
            }

            // overlapCandidate 足够高意味着“这个元素本身”就是那个按钮，而不是覆盖它的背景面板
            if (bestHelp == null && bestHelpByOverlap != null && bestHelpOverlapCandidate >= 0.62f)
            {
                bestHelp = bestHelpByOverlap;
                bestHelpArea = bestHelpOverlapArea;
                bestHelpRect = bestHelpOverlapRect;
                bestHelpType = bestHelpOverlapType;
            }

            if (bestEnable != null)
            {
                TrackActionButton(bestEnable, ActionButtonKind.EnableToggle, frame, intensityScale);

                bool enabled;
                bool enabledKnown = TryGetLuxcinderLocalModEnabled(root, out enabled);
                if (!enabledKnown && bestEnableStateKnown)
                {
                    enabledKnown = true;
                    enabled = bestEnableState;
                }

                if (enabledKnown)
                {
                    _trackedEnableToggleState ??= new Dictionary<UIElement, bool>(ReferenceEqualityComparer<UIElement>.Instance);
                    _trackedEnableToggleState[bestEnable] = enabled;
                }
            }

            if (bestHelp != null)
                TrackActionButton(bestHelp, ActionButtonKind.Help, frame, intensityScale);

            if (DebugActionButtons)
            {
                TrackDebugRects(root, frame, rootRect, bestEnableRect, bestHelpRect, bestEnable != null, bestHelp != null, bestEnableType, bestHelpType);

                if (IsDebugHotkeyDown())
                    DebugLogActionButtonScan(root, rootRect, expectedEnable, expectedHelp, bestEnable, bestEnableRect, bestEnableOverlap, bestEnableType, bestHelp, bestHelpRect, bestHelpOverlap, bestHelpType);
            }

            if (frame - _lastTrackedCleanupFrame > 240)
            {
                CleanupTrackedTexts(frame);
                _lastTrackedCleanupFrame = frame;
            }
        }

        private static void TrackActionButton(UIElement element, ActionButtonKind kind, long frame, float intensityScale)
        {
            if (element == null)
                return;

            _trackedActionButtons ??= new Dictionary<UIElement, long>(ReferenceEqualityComparer<UIElement>.Instance);
            _trackedActionButtonIntensity ??= new Dictionary<UIElement, float>(ReferenceEqualityComparer<UIElement>.Instance);
            _trackedActionButtonKind ??= new Dictionary<UIElement, ActionButtonKind>(ReferenceEqualityComparer<UIElement>.Instance);

            float hoverBoost = element.IsMouseHovering ? 1.25f : 1f;
            _trackedActionButtons[element] = frame;
            _trackedActionButtonIntensity[element] = intensityScale * hoverBoost;
            _trackedActionButtonKind[element] = kind;
        }

        private static bool IsTrackedActionButton(UIElement element, out ActionButtonKind kind)
        {
            kind = ActionButtonKind.Generic;

            if (element == null || _trackedActionButtons == null)
                return false;

            if (!_trackedActionButtons.TryGetValue(element, out long frame))
                return false;

            if (Math.Abs((long)Main.GameUpdateCount - frame) > 1)
                return false;

            if (_trackedActionButtonKind != null && _trackedActionButtonKind.TryGetValue(element, out ActionButtonKind k))
                kind = k;

            return true;
        }

        private static float GetTrackedActionButtonIntensity(UIElement element)
        {
            if (element == null || _trackedActionButtonIntensity == null)
                return 1f;

            return _trackedActionButtonIntensity.TryGetValue(element, out float v) ? MathHelper.Clamp(v, 0.8f, 1.45f) : 1f;
        }

        private static void CleanupTrackedButtons(long nowFrame)
        {
            if (_trackedActionButtons == null || _trackedActionButtons.Count == 0)
                return;

            const long ttl = 30;
            List<UIElement> remove = null;
            foreach (var kv in _trackedActionButtons)
            {
                if (nowFrame - kv.Value > ttl)
                {
                    remove ??= new List<UIElement>();
                    remove.Add(kv.Key);
                }
            }

            if (remove == null)
                return;

            for (int i = 0; i < remove.Count; i++)
            {
                UIElement element = remove[i];
                _trackedActionButtons.Remove(element);
                _trackedActionButtonIntensity?.Remove(element);
                _trackedActionButtonKind?.Remove(element);
                _trackedEnableToggleState?.Remove(element);
            }

            if (!DebugActionButtons || _debugRectsFrame == null || _debugRectsFrame.Count == 0)
                return;

            List<UIElement> removeDebug = null;
            foreach (var kv in _debugRectsFrame)
            {
                if (nowFrame - kv.Value > ttl)
                {
                    removeDebug ??= new List<UIElement>();
                    removeDebug.Add(kv.Key);
                }
            }

            if (removeDebug == null)
                return;

            for (int i = 0; i < removeDebug.Count; i++)
            {
                UIElement key = removeDebug[i];
                _debugRectsFrame.Remove(key);
                _debugRects?.Remove(key);
            }
        }

        private static void DrawLuxcinderActionButtonOverlay(SpriteBatch sb, UIElement element, ActionButtonKind kind)
        {
            if (sb == null || element == null)
                return;

            EnsureTextures();

            Rectangle rect = ToInsetRectangle(element.GetDimensions(), inset: 0);
            if (rect.Width <= 2 || rect.Height <= 2)
                return;

            float time = Main.GlobalTimeWrappedHourly * TimeScale;
            float intensityScale = GetTrackedActionButtonIntensity(element);

            int radius = Math.Clamp((int)MathF.Round(MathF.Min(rect.Width, rect.Height) * 0.28f), 4, 8);
            radius = Math.Min(radius, Math.Min(rect.Width / 2, rect.Height / 2));

            float baseAlpha = MathHelper.Clamp(0.95f * intensityScale, 0.55f, 1f);
            Color marquee = SampleTriMarquee(BrandGold, BrandInk, BrandLavender, time * 0.95f);
            Color border = Desaturate(marquee, 0.35f) * (0.55f * baseAlpha);

            Texture2D icon = null;
            bool hasIcon = false;

            if (kind == ActionButtonKind.Help)
            {
                icon = GetHelpIconTexture(element);
                hasIcon = icon != null && !icon.IsDisposed;
            }
            else
            {
                if (TryGetElementTexture(element, out Texture2D tex))
                {
                    icon = tex;
                    hasIcon = icon != null && !icon.IsDisposed;
                }
            }

            if (!hasIcon)
            {
                Rectangle outerOnly = ExpandRectangleByPixels(rect, 1);
                int outerOnlyRadius = Math.Min(radius + 1, Math.Min(outerOnly.Width / 2, outerOnly.Height / 2));
                DrawRoundedRectFill(sb, outerOnly, outerOnlyRadius, border * 0.30f);

                Rectangle edgeOnly = InsetRectangle(rect, 1);
                if (edgeOnly.Width > 4 && edgeOnly.Height > 4)
                {
                    Color edgeColor = border * 0.25f;
                    int topH = 1;
                    int sideW = 1;
                    sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(edgeOnly.X + radius, edgeOnly.Y, Math.Max(0, edgeOnly.Width - radius * 2), topH), edgeColor);
                    sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(edgeOnly.X + radius, edgeOnly.Bottom - topH, Math.Max(0, edgeOnly.Width - radius * 2), topH), edgeColor * 0.85f);
                    sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(edgeOnly.X, edgeOnly.Y + radius, sideW, Math.Max(0, edgeOnly.Height - radius * 2)), edgeColor * 0.75f);
                    sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(edgeOnly.Right - sideW, edgeOnly.Y + radius, sideW, Math.Max(0, edgeOnly.Height - radius * 2)), edgeColor * 0.75f);
                }

                return;
            }

            float fillAlphaMul = kind == ActionButtonKind.Help ? HelpButtonFillAlphaMultiplier : 1f;
            Color baseFill = new Color(6, 5, 12) * (baseAlpha * fillAlphaMul);
            Rectangle outer = ExpandRectangleByPixels(rect, 1);
            int outerRadius = Math.Min(radius + 1, Math.Min(outer.Width / 2, outer.Height / 2));

            DrawRoundedRectFill(sb, outer, outerRadius, border * 0.42f);
            DrawRoundedRectFill(sb, rect, radius, baseFill);

            Rectangle inner = InsetRectangle(rect, Math.Max(2, (int)MathF.Round(radius * 0.35f)));
            if (inner.Width > 2 && inner.Height > 2 && _nebulaTexture != null && !_nebulaTexture.IsDisposed)
            {
                float hScale = inner.Height / (float)_nebulaTexture.Height;
                float scale = hScale * 0.65f;
                Color nebulaTint = Color.Lerp(BrandLavender, BrandGold, 0.35f + 0.65f * (0.5f + 0.5f * MathF.Sin(time * 1.10f + rect.X * 0.03f)));
                nebulaTint = Desaturate(nebulaTint, 0.40f) * (0.20f * baseAlpha);
                DrawTiledClipped(sb, _nebulaTexture, inner, new Vector2(time * 14f, 0f), scale, nebulaTint);
            }

            int edgeThickness = 2;
            int innerInset = Math.Max(1, (int)MathF.Round(edgeThickness * 0.65f));
            Rectangle edge = InsetRectangle(rect, innerInset);
            if (edge.Width > 4 && edge.Height > 4)
            {
                Color edgeColor = border * 0.32f;
                int topH = Math.Min(edgeThickness, edge.Height);
                int sideW = Math.Min(edgeThickness, edge.Width);
                sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(edge.X + radius, edge.Y, Math.Max(0, edge.Width - radius * 2), topH), edgeColor);
                sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(edge.X + radius, edge.Bottom - topH, Math.Max(0, edge.Width - radius * 2), topH), edgeColor * 0.85f);
                sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(edge.X, edge.Y + radius, sideW, Math.Max(0, edge.Height - radius * 2)), edgeColor * 0.75f);
                sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(edge.Right - sideW, edge.Y + radius, sideW, Math.Max(0, edge.Height - radius * 2)), edgeColor * 0.75f);
            }

            if (_softParticleTexture != null && !_softParticleTexture.IsDisposed)
            {
                Vector2 center = new Vector2(rect.Center.X, rect.Center.Y);
                Vector2 origin = new Vector2(_softParticleTexture.Width * 0.5f, _softParticleTexture.Height * 0.5f);
                float s = (MathF.Min(rect.Width, rect.Height) / Math.Max(1f, _softParticleTexture.Height)) * 1.25f;
                Color glow = Color.Lerp(BrandPhantom, BrandGold, 0.45f) * (0.10f * baseAlpha);
                sb.Draw(_softParticleTexture, center, null, glow, 0f, origin, s, SpriteEffects.None, 0f);
            }

            Color iconColor = Color.White * (0.92f * baseAlpha);

            if (kind == ActionButtonKind.Help)
                iconColor = Color.White * (0.95f * baseAlpha);
            else
                iconColor = Color.White * (0.88f * baseAlpha);

            Rectangle iconRect = InsetRectangle(rect, (int)MathF.Round(MathF.Min(rect.Width, rect.Height) * 0.24f));
            if (iconRect.Width <= 0 || iconRect.Height <= 0)
                return;

            if (kind == ActionButtonKind.Help)
                DrawCenteredIconAdjusted(sb, icon, iconRect, iconColor, phantomAlpha: 0.30f * baseAlpha, offsetX: HelpIconOffsetXPixels, offsetY: HelpIconOffsetYPixels, scaleMultiplier: HelpIconScaleMultiplier);
            else
                DrawCenteredIcon(sb, icon, iconRect, iconColor, phantomAlpha: 0.30f * baseAlpha);
        }

        private static Rectangle LayoutEnableToggleRectLocal(Rectangle outerRect)
        {
            if (outerRect.Width <= 2 || outerRect.Height <= 2)
                return outerRect;

            float scale = EnableToggleDrawScale * EnableToggleGlobalScale;
            scale = MathHelper.Clamp(scale, 0.05f, 4f);

            int w = Math.Max(1, (int)MathF.Round(outerRect.Width * scale));
            int h = Math.Max(1, (int)MathF.Round(outerRect.Height * scale));

            int x = outerRect.X + (outerRect.Width - w) / 2;
            int y = outerRect.Y + (outerRect.Height - h) / 2;

            int dx = (int)MathF.Round(outerRect.Width * EnableToggleOffsetXFraction);
            x += dx;

            if (x < outerRect.Left) x = outerRect.Left;
            if (y < outerRect.Top) y = outerRect.Top;
            if (x + w > outerRect.Right) x = outerRect.Right - w;
            if (y + h > outerRect.Bottom) y = outerRect.Bottom - h;

            return new Rectangle(x, y, w, h);
        }

        private static void DrawLuxcinderEnableToggleOverlay(SpriteBatch sb, UIElement element)
        {
            if (sb == null || element == null)
                return;

            EnsureTextures();

            Rectangle rect = ToInsetRectangle(element.GetDimensions(), inset: 0);
            if (rect.Width <= 2 || rect.Height <= 2)
                return;

            Rectangle outerRect = rect;
            Rectangle drawRect = LayoutEnableToggleRectLocal(outerRect);
            if (drawRect.Width <= 2 || drawRect.Height <= 2)
                return;

            bool enabled = false;
            if (_trackedEnableToggleState != null && _trackedEnableToggleState.TryGetValue(element, out bool tracked))
            {
                enabled = tracked;
            }
            else
            {
                enabled = GuessEnableToggleStateFromText(element);
            }

            Texture2D tex = GetEnableToggleTexture(enabled);
            if (tex == null || tex.IsDisposed)
                return;

            float intensity = GetTrackedActionButtonIntensity(element);
            float alpha = MathHelper.Clamp(0.90f * intensity, 0.60f, 1f);

            rect = drawRect;

            // 先直接盖住原版按钮（保留点击/tooltip），再补一层轻微 hover 光
            sb.Draw(tex, rect, Color.White * alpha);

            DrawEnableToggleLabel(sb, rect, enabled, alpha);

            if (_softParticleTexture != null && !_softParticleTexture.IsDisposed && element.IsMouseHovering)
            {
                Vector2 center = new Vector2(rect.Center.X, rect.Center.Y);
                Vector2 origin = new Vector2(_softParticleTexture.Width * 0.5f, _softParticleTexture.Height * 0.5f);
                float s = (rect.Height / Math.Max(1f, _softParticleTexture.Height)) * 1.10f;
                Color glow = Color.Lerp(BrandPhantom, BrandGold, 0.55f) * (0.10f * alpha);
                sb.Draw(_softParticleTexture, center, null, glow, 0f, origin, s, SpriteEffects.None, 0f);
            }
        }

        private static void DrawLuxcinderHelpIconOverlay(SpriteBatch sb, UIElement element)
        {
            if (sb == null || element == null)
                return;

            Texture2D icon = GetHelpIconTexture(element);
            if (icon == null || icon.IsDisposed)
                return;

            Rectangle rect = ToInsetRectangle(element.GetDimensions(), inset: 0);
            if (rect.Width <= 2 || rect.Height <= 2)
                return;

            float intensity = GetTrackedActionButtonIntensity(element);
            float alpha = MathHelper.Clamp(0.92f * intensity, 0.60f, 1f);

            int inset = Math.Max(1, (int)MathF.Round(MathF.Min(rect.Width, rect.Height) * 0.10f));
            Rectangle iconRect = InsetRectangle(rect, inset);
            if (iconRect.Width <= 0 || iconRect.Height <= 0)
                return;

            DrawCenteredIconAdjusted(
                sb,
                icon,
                iconRect,
                Color.White * alpha,
                phantomAlpha: 0.14f * alpha,
                offsetX: HelpIconOffsetXPixels,
                offsetY: HelpIconOffsetYPixels,
                scaleMultiplier: HelpIconScaleMultiplier);
        }

        private static void DrawEnableToggleLabel(SpriteBatch sb, Rectangle rect, bool enabled, float alpha)
        {
            if (sb == null || rect.Width <= 8 || rect.Height <= 8)
                return;

            DynamicSpriteFont font = FontAssets.MouseText.Value;
            string label = GetEnableToggleLabel(enabled);

            float scale = MathHelper.Clamp(rect.Height / 44f, 0.50f, 0.76f) * EnableToggleLabelScaleMultiplier * EnableToggleLabelExtraScale * EnableToggleGlobalScale;
            scale = MathHelper.Clamp(scale, 0.50f, 0.95f);
            Vector2 size = font.MeasureString(label) * scale;
            if (size.X <= 1f || size.Y <= 1f)
                return;

            Vector2 pos = new Vector2(rect.Center.X, rect.Center.Y) - size * 0.5f;
            pos.Y += rect.Height * EnableToggleLabelOffsetYFraction;
            pos.Y += EnableToggleLabelOffsetYPixels;

            Color c = (enabled ? BrandGold : BrandLavender) * MathHelper.Clamp(alpha, 0f, 1f);
            c = Desaturate(c, 0.18f);

            Color shadow = new Color(0, 0, 0, 200) * (c.A / 255f);
            Terraria.Utils.DrawBorderStringFourWay(sb, font, label, pos.X, pos.Y, c, shadow, Vector2.Zero, scale);
        }

        private static string GetEnableToggleLabel(bool enabled)
        {
            string key = enabled ? EnableToggleLabelActiveKey : EnableToggleLabelInactiveKey;
            string label = Language.GetTextValue(key);
            if (string.IsNullOrWhiteSpace(label) || string.Equals(label, key, StringComparison.Ordinal))
                return enabled ? "Active" : "Inactive";
            return label;
        }

        private static Texture2D GetEnableToggleTexture(bool enabled)
        {
            if (enabled)
            {
                Texture2D tex = _modEnabledToggleAsset?.Value;
                if (tex == null || tex.IsDisposed)
                {
                    const string enabledToggleAssetPath = "Luxcinder/Content/Menu/ModManagementTextures/ModHasBeenEnabled";
                    TryRequestTextureAsset(enabledToggleAssetPath, ref _modEnabledToggleAsset);
                    tex = _modEnabledToggleAsset?.Value;
                }

                return tex;
            }

            {
                Texture2D tex = _modDisabledToggleAsset?.Value;
                if (tex == null || tex.IsDisposed)
                {
                    const string disabledToggleAssetPath = "Luxcinder/Content/Menu/ModManagementTextures/ModHasBeenDisabled";
                    TryRequestTextureAsset(disabledToggleAssetPath, ref _modDisabledToggleAsset);
                    tex = _modDisabledToggleAsset?.Value;
                }

                return tex;
            }
        }

        private static void TryRequestTextureAsset(string assetPath, ref Asset<Texture2D> asset)
        {
            if (asset != null)
                return;

            try
            {
                if (ModContent.HasAsset(assetPath))
                {
                    asset = ModContent.Request<Texture2D>(assetPath, AssetRequestMode.ImmediateLoad);
                    return;
                }

                // 有时 HasAsset 可能在某些加载时机/路径上给出 false；直接尝试请求更稳
                asset = ModContent.Request<Texture2D>(assetPath, AssetRequestMode.ImmediateLoad);
            }
            catch
            {
                asset = null;
            }
        }

        private static bool GuessEnableToggleStateFromText(UIElement element)
        {
            if (element == null)
                return false;

            // fallback：从按钮内部文本猜测（中英都支持一点点）
            var stack = new Stack<UIElement>();
            stack.Push(element);

            while (stack.Count > 0)
            {
                UIElement current = stack.Pop();
                foreach (UIElement child in EnumerateChildren(current))
                    stack.Push(child);

                if (!MightContainText(current))
                    continue;

                string s = SafeGetElementText(current);
                if (string.IsNullOrWhiteSpace(s))
                    continue;

                if (s.Contains("已启用", StringComparison.OrdinalIgnoreCase) || s.Contains("Enabled", StringComparison.OrdinalIgnoreCase))
                    return true;

                if (s.Contains("已禁用", StringComparison.OrdinalIgnoreCase) || s.Contains("Disabled", StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return false;
        }

        private static bool TryGetEnableToggleStateFromElement(UIElement element, out bool enabled)
        {
            enabled = false;
            if (element == null)
                return false;

            // 只用文本信号判定：命中“已启用/已禁用”才返回 true，避免误判其它按钮
            var stack = new Stack<UIElement>();
            stack.Push(element);

            while (stack.Count > 0)
            {
                UIElement current = stack.Pop();
                foreach (UIElement child in EnumerateChildren(current))
                    stack.Push(child);

                if (!MightContainText(current))
                    continue;

                string s = SafeGetElementText(current);
                if (string.IsNullOrWhiteSpace(s))
                    continue;

                if (s.Contains("已启用", StringComparison.OrdinalIgnoreCase) || s.Contains("Enabled", StringComparison.OrdinalIgnoreCase))
                {
                    enabled = true;
                    return true;
                }

                if (s.Contains("已禁用", StringComparison.OrdinalIgnoreCase) || s.Contains("Disabled", StringComparison.OrdinalIgnoreCase))
                {
                    enabled = false;
                    return true;
                }
            }

            return false;
        }

        private static bool MightContainText(UIElement element)
        {
            if (element == null)
                return false;

            if (element is UIText)
                return true;

            string name = element.GetType().Name;
            return name.IndexOf("Text", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string SafeGetElementText(UIElement element)
        {
            try
            {
                if (element == null)
                    return null;

                if (element is UIText uiText)
                    return SafeGetUIText(uiText);

                Type t = element.GetType();

                // 常见：UITextPanel<T> / UITextPanel<string> / 一些自定义文本面板
                PropertyInfo textProp = t.GetProperty("Text", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (textProp != null)
                {
                    object v = textProp.GetValue(element);
                    if (TryUnwrapTextValue(v, out string s))
                        return s;
                }

                FieldInfo textField = t.GetField("_text", BindingFlags.Instance | BindingFlags.NonPublic) ?? t.GetField("Text", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (textField != null)
                {
                    object v = textField.GetValue(element);
                    if (TryUnwrapTextValue(v, out string s))
                        return s;
                }

                // 少数情况：LocalizedText 走 Value
                PropertyInfo valueProp = t.GetProperty("Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (valueProp != null && valueProp.PropertyType == typeof(string))
                {
                    string v = valueProp.GetValue(element) as string;
                    if (!string.IsNullOrWhiteSpace(v))
                        return v;
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        private static bool TryUnwrapTextValue(object value, out string text)
        {
            text = null;
            if (value == null)
                return false;

            if (value is string s)
            {
                text = s;
                return true;
            }

            // Terraria.Localization.LocalizedText / 其它包装类：尽量只在类型名强相关时 ToString
            string typeName = value.GetType().FullName ?? value.GetType().Name;
            if (typeName.IndexOf("LocalizedText", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                PropertyInfo vProp = value.GetType().GetProperty("Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (vProp != null && vProp.PropertyType == typeof(string))
                {
                    string vv = vProp.GetValue(value) as string;
                    if (!string.IsNullOrWhiteSpace(vv))
                    {
                        text = vv;
                        return true;
                    }
                }

                string ts = value.ToString();
                if (!string.IsNullOrWhiteSpace(ts) && ts != value.GetType().FullName)
                {
                    text = ts;
                    return true;
                }
            }

            return false;
        }

        private static float GetIntersectionRatio(Rectangle candidate, Rectangle expected)
        {
            if (candidate.Width <= 0 || candidate.Height <= 0 || expected.Width <= 0 || expected.Height <= 0)
                return 0f;

            int x1 = Math.Max(candidate.X, expected.X);
            int y1 = Math.Max(candidate.Y, expected.Y);
            int x2 = Math.Min(candidate.Right, expected.Right);
            int y2 = Math.Min(candidate.Bottom, expected.Bottom);
            int w = x2 - x1;
            int h = y2 - y1;
            if (w <= 0 || h <= 0)
                return 0f;

            int interArea = w * h;
            int expectedArea = expected.Width * expected.Height;
            if (expectedArea <= 0)
                return 0f;

            return MathHelper.Clamp(interArea / (float)expectedArea, 0f, 1f);
        }

        private static float GetIntersectionRatioOverCandidate(Rectangle candidate, Rectangle expected)
        {
            if (candidate.Width <= 0 || candidate.Height <= 0 || expected.Width <= 0 || expected.Height <= 0)
                return 0f;

            int x1 = Math.Max(candidate.X, expected.X);
            int y1 = Math.Max(candidate.Y, expected.Y);
            int x2 = Math.Min(candidate.Right, expected.Right);
            int y2 = Math.Min(candidate.Bottom, expected.Bottom);
            int w = x2 - x1;
            int h = y2 - y1;
            if (w <= 0 || h <= 0)
                return 0f;

            int interArea = w * h;
            int candidateArea = candidate.Width * candidate.Height;
            if (candidateArea <= 0)
                return 0f;

            return MathHelper.Clamp(interArea / (float)candidateArea, 0f, 1f);
        }

        private static bool IsDebugHotkeyDown()
        {
            try
            {
                return Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift);
            }
            catch
            {
                return false;
            }
        }

        private static void DebugLogActionButtonScan(
            UIElement root,
            Rectangle rootRect,
            Rectangle expectedEnable,
            Rectangle expectedHelp,
            UIElement enable,
            Rectangle enableRect,
            float enableOverlap,
            string enableType,
            UIElement help,
            Rectangle helpRect,
            float helpOverlap,
            string helpType)
        {
            if (_mod?.Logger == null)
                return;

            long frame = (long)Main.GameUpdateCount;
            if (frame - _lastDebugLogFrame < 90)
                return;

            _lastDebugLogFrame = frame;

            string enableState = TryGetLuxcinderLocalModEnabled(root, out bool enabled) ? (enabled ? "Enabled" : "Disabled") : "Unknown";
            string texOk = (GetEnableToggleTexture(enabled: true) != null && GetEnableToggleTexture(enabled: false) != null) ? "OK" : "Missing";

            _mod.Logger.Info(
                $"[Luxcinder][UI Debug] root={root.GetType().FullName} rect={rootRect} expectedEnable={expectedEnable} expectedHelp={expectedHelp} " +
                $"enable={(enable != null ? enableType : "null")} enableRect={enableRect} enableOverlap={enableOverlap:0.00} state={enableState} tex={texOk} " +
                $"help={(help != null ? helpType : "null")} helpRect={helpRect} helpOverlap={helpOverlap:0.00}");
        }

        private static bool IsEnableToggleContainerCandidate(UIElement element, Rectangle rect, Rectangle rootRect, float x01, out bool enabled)
        {
            enabled = false;

            if (element == null)
                return false;

            // 直接排除：不要把“文字控件本身”当按钮容器
            if (element is UIText)
                return false;

            // 大概率在左侧区域，且是宽矩形
            if (x01 > 0.62f)
                return false;

            float aspect = rect.Width / Math.Max(1f, rect.Height);
            if (aspect < 1.25f)
                return false;

            if (rect.Height < rootRect.Height * 0.22f || rect.Height > rootRect.Height * 0.82f)
                return false;

            if (rect.Width < rootRect.Width * 0.12f || rect.Width > rootRect.Width * 0.55f)
                return false;

            // 最终确认：其子树里必须出现“已启用/已禁用”文本信号
            return TryGetEnableToggleStateFromElement(element, out enabled);
        }

        private static void TrackDebugRects(UIElement root, long frame, Rectangle rootRect, Rectangle enableRect, Rectangle helpRect, bool hasEnable, bool hasHelp, string enableType, string helpType)
        {
            if (!DebugActionButtons || root == null)
                return;

            _debugRectsFrame ??= new Dictionary<UIElement, long>(ReferenceEqualityComparer<UIElement>.Instance);
            _debugRects ??= new Dictionary<UIElement, DebugRects>(ReferenceEqualityComparer<UIElement>.Instance);

            _debugRectsFrame[root] = frame;
            _debugRects[root] = new DebugRects(rootRect, enableRect, helpRect, hasEnable, hasHelp, enableType, helpType);
        }

        private static void DrawDebugRectsIfAny(SpriteBatch sb, UIElement root)
        {
            if (!DebugActionButtons || sb == null || root == null || _debugRectsFrame == null || _debugRects == null)
                return;

            if (!_debugRectsFrame.TryGetValue(root, out long frame))
                return;

            if (Math.Abs((long)Main.GameUpdateCount - frame) > 1)
                return;

            if (!_debugRects.TryGetValue(root, out DebugRects rects))
                return;

            DrawRectOutline(sb, rects.Root, new Color(40, 220, 255) * 0.65f, thickness: 2);
            if (rects.HasEnable)
                DrawRectOutline(sb, rects.Enable, new Color(80, 255, 120) * 0.75f, thickness: 2);
            else
            {
                Texture2D refTex = _modEnabledToggleAsset?.Value ?? _modDisabledToggleAsset?.Value;
                Rectangle fallback = ComputeEnableToggleRect(rects.Root, refTex);
                if (fallback.Width > 0 && fallback.Height > 0)
                    DrawRectOutline(sb, fallback, new Color(255, 220, 80) * 0.85f, thickness: 2);
            }

            if (rects.HasHelp)
                DrawRectOutline(sb, rects.Help, new Color(255, 80, 220) * 0.75f, thickness: 2);
            else
            {
                Rectangle fallback = ComputeHelpButtonRect(rects.Root);
                if (fallback.Width > 0 && fallback.Height > 0)
                    DrawRectOutline(sb, fallback, new Color(255, 140, 60) * 0.85f, thickness: 2);
            }
        }

        private static void DrawRectOutline(SpriteBatch sb, Rectangle rect, Color color, int thickness)
        {
            if (sb == null || rect.Width <= 0 || rect.Height <= 0)
                return;

            thickness = Math.Max(1, thickness);
            Texture2D pixel = TextureAssets.MagicPixel.Value;

            int t = Math.Min(thickness, Math.Min(rect.Width, rect.Height));
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, t), color);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - t, rect.Width, t), color);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, t, rect.Height), color);
            sb.Draw(pixel, new Rectangle(rect.Right - t, rect.Y, t, rect.Height), color);
        }

        private static void DrawEnableToggleOverlayFallback(SpriteBatch sb, UIElement root)
        {
            if (sb == null || root == null)
                return;

            // 如果本帧已经锁定到真实的启用按钮并覆盖绘制过了，就不要再用推算矩形补画一遍（避免“糊两层”）
            if (HasTrackedEnableToggleInSubtree(root))
                return;

            if (!TryGetLuxcinderLocalModEnabled(root, out bool enabled))
                enabled = GuessEnableToggleStateFromText(root);

            Texture2D tex = GetEnableToggleTexture(enabled);
            if (tex == null || tex.IsDisposed)
                return;

            Rectangle rootRect = ToInsetRectangle(root.GetDimensions(), inset: 0);
            if (rootRect.Width <= 2 || rootRect.Height <= 2)
                return;

            Rectangle rect = ComputeEnableToggleRect(rootRect, tex);
            if (rect.Width <= 2 || rect.Height <= 2)
                return;

            float alpha = 0.98f;

            Rectangle outerRect = rect;
            Rectangle drawRect = LayoutEnableToggleRectLocal(outerRect);
            if (drawRect.Width <= 2 || drawRect.Height <= 2)
                return;

            sb.Draw(tex, drawRect, Color.White * alpha);
            DrawEnableToggleLabel(sb, drawRect, enabled, alpha);
        }

        private static void DrawHelpOverlayFallback(SpriteBatch sb, UIElement root, float intensityScale)
        {
            if (sb == null || root == null)
                return;

            // 如果本帧已锁定到真实的帮助按钮并覆盖绘制过了，就不要再用推算矩形补画一遍（避免“糊两层”）
            if (HasTrackedHelpInSubtree(root))
                return;

            Texture2D icon = GetHelpIconTexture(elementForFallback: null);
            if (icon == null || icon.IsDisposed)
                return;

            Rectangle rootRect = ToInsetRectangle(root.GetDimensions(), inset: 0);
            if (rootRect.Width <= 2 || rootRect.Height <= 2)
                return;

            Rectangle rect = ComputeHelpButtonRect(rootRect);
            if (rect.Width <= 2 || rect.Height <= 2)
                return;

            bool hovering = rect.Contains(Main.mouseX, Main.mouseY);
            float intensity = MathHelper.Clamp(intensityScale, 0.8f, 1.45f) * (hovering ? 1.25f : 1f);
            float alpha = MathHelper.Clamp(0.92f * intensity, 0.60f, 1f);

            // 只替换问号图标：不再自绘边框/底座，避免出现“橙黄色闪框”
            int inset = Math.Max(1, (int)MathF.Round(MathF.Min(rect.Width, rect.Height) * 0.10f));
            Rectangle iconRect = InsetRectangle(rect, inset);
            if (iconRect.Width <= 0 || iconRect.Height <= 0)
                return;

            Color iconColor = Color.White * alpha;
            DrawCenteredIconAdjusted(sb, icon, iconRect, iconColor, phantomAlpha: 0.14f * alpha, offsetX: HelpIconOffsetXPixels, offsetY: HelpIconOffsetYPixels, scaleMultiplier: HelpIconScaleMultiplier);
        }

        private static bool HasTrackedEnableToggleInSubtree(UIElement root)
        {
            if (root == null || _trackedActionButtons == null || _trackedActionButtons.Count == 0)
                return false;

            var stack = new Stack<UIElement>();
            stack.Push(root);

            while (stack.Count > 0)
            {
                UIElement current = stack.Pop();
                foreach (UIElement child in EnumerateChildren(current))
                    stack.Push(child);

                if (ReferenceEquals(current, root))
                    continue;

                if (IsTrackedActionButton(current, out ActionButtonKind kind) && kind == ActionButtonKind.EnableToggle)
                    return true;
            }

            return false;
        }

        private static bool HasTrackedHelpInSubtree(UIElement root)
        {
            if (root == null || _trackedActionButtons == null || _trackedActionButtons.Count == 0)
                return false;

            var stack = new Stack<UIElement>();
            stack.Push(root);

            while (stack.Count > 0)
            {
                UIElement current = stack.Pop();
                foreach (UIElement child in EnumerateChildren(current))
                    stack.Push(child);

                if (ReferenceEquals(current, root))
                    continue;

                if (IsTrackedActionButton(current, out ActionButtonKind kind) && kind == ActionButtonKind.Help)
                    return true;
            }

            return false;
        }

        private static Rectangle ComputeEnableToggleRect(Rectangle rootRect, Texture2D referenceTexture)
        {
            float height = MathHelper.Clamp(rootRect.Height * 0.46f, 24f, 52f);
            float ratio = referenceTexture != null ? referenceTexture.Width / Math.Max(1f, referenceTexture.Height) : 2.6f;
            float width = height * ratio;

            width = MathHelper.Clamp(width, rootRect.Width * 0.12f, rootRect.Width * 0.46f);

            int x = rootRect.X + (int)MathF.Round(rootRect.Height * EnableToggleBaseXFactor);
            int centerY = rootRect.Y + (int)MathF.Round(rootRect.Height * 0.64f);

            int w = (int)MathF.Round(width);
            int h = (int)MathF.Round(height);
            int y = centerY - (h / 2);

            // 保底：限制在条目内部，避免盖到图标边框或溢出
            int pad = Math.Max(2, (int)MathF.Round(rootRect.Height * 0.03f));
            int minX = rootRect.X + pad;
            int maxX = rootRect.Right - pad - w;
            int minY = rootRect.Y + pad;
            int maxY = rootRect.Bottom - pad - h;

            x = Math.Clamp(x, minX, Math.Max(minX, maxX));
            y = Math.Clamp(y, minY, Math.Max(minY, maxY));

            return new Rectangle(x, y, w, h);
        }

        private static Rectangle ComputeHelpButtonRect(Rectangle rootRect)
        {
            int size = (int)MathF.Round(MathHelper.Clamp(rootRect.Height * 0.56f, 26f, 52f));
            int pad = Math.Max(2, (int)MathF.Round(rootRect.Height * 0.06f));

            int x = rootRect.Right - pad - size;
            int y = rootRect.Y + (rootRect.Height - size) / 2;

            // 避免顶上的小图标区：稍微往下挪一点点
            y += (int)MathF.Round(rootRect.Height * 0.02f);

            return new Rectangle(x, y, size, size);
        }

        private static void DrawCenteredIcon(SpriteBatch sb, Texture2D texture, Rectangle bounds, Color color, float phantomAlpha)
        {
            if (sb == null || texture == null || texture.IsDisposed)
                return;

            Vector2 center = new Vector2(bounds.Center.X, bounds.Center.Y);
            Vector2 origin = new Vector2(texture.Width * 0.5f, texture.Height * 0.5f);

            float sx = bounds.Width / Math.Max(1f, texture.Width);
            float sy = bounds.Height / Math.Max(1f, texture.Height);
            float s = MathF.Min(sx, sy);

            if (phantomAlpha > 0f)
            {
                Color phantom = BrandPhantom * phantomAlpha;
                sb.Draw(texture, center + new Vector2(1.6f, 1.2f), null, phantom, 0f, origin, s, SpriteEffects.None, 0f);
                sb.Draw(texture, center + new Vector2(-1.2f, 1.0f), null, phantom * 0.65f, 0f, origin, s, SpriteEffects.None, 0f);
            }

            sb.Draw(texture, center, null, color, 0f, origin, s, SpriteEffects.None, 0f);
        }

        private static void DrawCenteredIconAdjusted(SpriteBatch sb, Texture2D texture, Rectangle bounds, Color color, float phantomAlpha, float offsetX, float offsetY, float scaleMultiplier)
        {
            if (sb == null || texture == null || texture.IsDisposed)
                return;

            Vector2 center = new Vector2(bounds.Center.X + offsetX, bounds.Center.Y + offsetY);
            Vector2 origin = new Vector2(texture.Width * 0.5f, texture.Height * 0.5f);

            float sx = bounds.Width / Math.Max(1f, texture.Width);
            float sy = bounds.Height / Math.Max(1f, texture.Height);
            float s = MathF.Min(sx, sy) * MathHelper.Clamp(scaleMultiplier, 0.05f, 10f);

            if (phantomAlpha > 0f)
            {
                Color phantom = BrandPhantom * phantomAlpha;
                sb.Draw(texture, center + new Vector2(1.6f, 1.2f), null, phantom, 0f, origin, s, SpriteEffects.None, 0f);
                sb.Draw(texture, center + new Vector2(-1.2f, 1.0f), null, phantom * 0.65f, 0f, origin, s, SpriteEffects.None, 0f);
            }

            sb.Draw(texture, center, null, color, 0f, origin, s, SpriteEffects.None, 0f);
        }

        private static Texture2D GetHelpIconTexture(UIElement elementForFallback)
        {
            Texture2D icon = _helpIconAsset?.Value;
            if (icon == null || icon.IsDisposed)
            {
                const string helpAssetPath = "Luxcinder/Content/Menu/ModManagementTextures/Help";
                TryRequestTextureAsset(helpAssetPath, ref _helpIconAsset);

                icon = _helpIconAsset?.Value;
                if (icon == null || icon.IsDisposed)
                {
                    const string legacyHelpAssetPath = "Luxcinder/Functions/MissionSystem/Assets/UI/Help";
                    TryRequestTextureAsset(legacyHelpAssetPath, ref _helpIconAsset);
                    icon = _helpIconAsset?.Value;
                }
            }

            if ((icon == null || icon.IsDisposed) && elementForFallback != null && TryGetElementTexture(elementForFallback, out Texture2D fallback))
                icon = fallback;

            return (icon != null && !icon.IsDisposed) ? icon : null;
        }

        private static bool TryGetElementTexture(UIElement element, out Texture2D texture)
        {
            texture = null;
            if (element == null)
                return false;

            object v = null;
            Type t = element.GetType();

            static bool TryUnwrapTexture(object value, out Texture2D tex)
            {
                tex = null;
                if (value == null)
                    return false;

                if (value is Texture2D t2)
                {
                    tex = t2;
                    return true;
                }

                if (value is Asset<Texture2D> a && a.Value != null && !a.Value.IsDisposed)
                {
                    tex = a.Value;
                    return true;
                }

                return false;
            }

            string[] memberNames = new[]
            {
                "Texture",
                "Image",
                "texture",
                "_texture",
                "_image",
                "Tex",
            };

            for (int i = 0; i < memberNames.Length; i++)
            {
                string name = memberNames[i];

                try
                {
                    PropertyInfo p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (p != null)
                    {
                        v = p.GetValue(element);
                        if (TryUnwrapTexture(v, out texture))
                            return true;
                    }
                }
                catch
                {
                }

                try
                {
                    FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (f != null)
                    {
                        v = f.GetValue(element);
                        if (TryUnwrapTexture(v, out texture))
                            return true;
                    }
                }
                catch
                {
                }
            }

            return false;
        }

        private static string SafeGetUIText(UIText text)
        {
            try
            {
                if (text == null)
                    return null;

                if (_uiTextGetTextMethod != null)
                    return _uiTextGetTextMethod.Invoke(text, null) as string;

                if (_uiTextTextProperty != null)
                    return _uiTextTextProperty.GetValue(text) as string;

                if (_uiTextTextField != null)
                    return _uiTextTextField.GetValue(text) as string;

                return null;
            }
            catch
            {
                return null;
            }
        }

        private static float SafeGetUITextScale(UIText text, float fallback)
        {
            try
            {
                if (text == null)
                    return fallback;

                object v = _uiTextScaleProperty?.GetValue(text);
                if (v is float f)
                    return f;

                v = _uiTextScaleField?.GetValue(text);
                if (v is float ff)
                    return ff;

                return fallback;
            }
            catch
            {
                return fallback;
            }
        }

        private static bool SafeGetUITextIsLarge(UIText text)
        {
            try
            {
                if (text == null)
                    return false;

                object v = _uiTextIsLargeProperty?.GetValue(text);
                if (v is bool b)
                    return b;

                v = _uiTextIsLargeField?.GetValue(text);
                if (v is bool bb)
                    return bb;

                return false;
            }
            catch
            {
                return false;
            }
        }

        private static IEnumerable<UIElement> EnumerateChildren(UIElement element)
        {
            if (element == null)
                yield break;

            IEnumerable children = null;
            try
            {
                if (_uiElementElementsProperty != null)
                    children = _uiElementElementsProperty.GetValue(element) as IEnumerable;
            }
            catch
            {
            }

            if (children == null)
            {
                try
                {
                    children = _uiElementElementsField?.GetValue(element) as IEnumerable;
                }
                catch
                {
                }
            }

            if (children == null)
                yield break;

            foreach (object child in children)
            {
                if (child is UIElement uiChild)
                    yield return uiChild;
            }
        }

        private static void DrawLuxcinderMarqueeText(SpriteBatch sb, UIText uiText)
        {
            string text = SafeGetUIText(uiText);
            if (string.IsNullOrEmpty(text))
                return;

            DynamicSpriteFont font = FontAssets.MouseText.Value;
            float scale = SafeGetUITextScale(uiText, fallback: 1f);

            if (SafeGetUITextIsLarge(uiText))
                font = FontAssets.DeathText.Value;

            CalculatedStyle inner = uiText.GetInnerDimensions();
            Vector2 pos = new Vector2(inner.X, inner.Y);

            Vector2 totalSize = font.MeasureString(text) * scale;
            if (totalSize.X <= 1f || totalSize.Y <= 1f)
                return;

            float intensityScale = GetTrackedTextIntensity(uiText);
            float time = Main.GlobalTimeWrappedHourly * 0.35f;
            float speed = 0.65f;

            Vector2 shadowOffset = new Vector2(1.5f, 1.5f);
            Color shadow = new Color(0, 0, 0, 210);

            // 紫色“幻影”尾光：轻微漂移 + 轻微拖影，不抢可读性。
            float ghostT = time * 2.25f;
            Vector2 ghostOffset =
                new Vector2(MathF.Sin(ghostT) * 0.55f, -0.85f + MathF.Cos(ghostT * 0.77f) * 0.25f)
                * (0.75f + 0.20f * intensityScale);

            Color ghostColor = BrandPhantom * MathHelper.Clamp(0.22f * intensityScale, 0.12f, 0.30f);
            Color outlineColor = BrandPhantom * MathHelper.Clamp(0.08f * intensityScale, 0.05f, 0.12f);

            float xCursor = pos.X;
            float startX = pos.X;
            float denom = Math.Max(1f, totalSize.X);

            for (int i = 0; i < text.Length; i++)
            {
                string ch = text[i].ToString();
                Vector2 size = font.MeasureString(ch) * scale;

                float u = (xCursor - startX) / denom;
                Color c = SampleTriMarquee(BrandGold, BrandInk, BrandLavender, u + time * speed);

                Vector2 basePos = new Vector2(xCursor, pos.Y);

                // 幻影拖影（2 段），让字体更“酷”但不糊。
                sb.DrawString(font, ch, basePos + ghostOffset + new Vector2(-1.0f, 0f), ghostColor * 0.55f, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, basePos + ghostOffset + new Vector2(-2.0f, 0f), ghostColor * 0.30f, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);

                // 轻微紫色描边（只画两侧，避免过度模糊）
                sb.DrawString(font, ch, basePos + new Vector2(-1f, 0f), outlineColor, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, basePos + new Vector2(1f, 0f), outlineColor, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);

                sb.DrawString(font, ch, basePos + shadowOffset, shadow, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, basePos, c, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);

                xCursor += size.X;
            }
        }

        private static Color SampleTriMarquee(Color a, Color b, Color c, float t)
        {
            float x = t * MathHelper.TwoPi;

            float w1 = 0.5f + 0.5f * MathF.Sin(x);
            float w2 = 0.5f + 0.5f * MathF.Sin(x + MathHelper.TwoPi / 3f);
            float w3 = 0.5f + 0.5f * MathF.Sin(x + 2f * MathHelper.TwoPi / 3f);

            float sum = Math.Max(0.0001f, w1 + w2 + w3);
            w1 /= sum;
            w2 /= sum;
            w3 /= sum;

            float r = a.R * w1 + b.R * w2 + c.R * w3;
            float g = a.G * w1 + b.G * w2 + c.G * w3;
            float bb = a.B * w1 + b.B * w2 + c.B * w3;
            return new Color((int)r, (int)g, (int)bb);
        }

        private static void DrawWatermark(SpriteBatch sb, CalculatedStyle itemStyle, float intensityScale)
        {
            string text = TargetModName;

            DynamicSpriteFont font = FontAssets.MouseText.Value;
            float scale = 0.92f;

            Vector2 size = font.MeasureString(text) * scale;
            if (size.X <= 1f || size.Y <= 1f)
                return;

            Rectangle itemRect = ToInsetRectangle(itemStyle, inset: 0);
            int pad = 0;
            Rectangle baseRect = ExpandRectangleByPixels(itemRect, pad);

            float time = Main.GlobalTimeWrappedHourly * 0.35f;
            Color c = SampleTriMarquee(BrandGold, BrandInk, BrandLavender, time * 0.65f);
            c *= MathHelper.Clamp(0.22f * intensityScale, 0.10f, 0.32f);

            float reserveRight = MathF.Max(baseRect.Height * 0.82f, 64f);
            float x = baseRect.Right - reserveRight - size.X;
            float leftBound = baseRect.X + baseRect.Width * 0.56f;
            if (x < leftBound)
                return;

            Vector2 pos = new Vector2(x, baseRect.Center.Y - size.Y * 0.45f);

            sb.DrawString(font, text, pos + new Vector2(1.2f, 1.2f), new Color(0, 0, 0, 160) * (c.A / 255f), 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, text, pos, c, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        private static void DrawCosmicBackdrop(SpriteBatch sb, CalculatedStyle itemStyle, float intensityScale)
        {
            float time = Main.GlobalTimeWrappedHourly * TimeScale;

            Color gold = BrandGold;
            Color lavender = new Color(210, 175, 255);

            Rectangle itemRect = ToInsetRectangle(itemStyle, inset: 0);
            if (itemRect.Width <= 2 || itemRect.Height <= 2)
                return;

            // 轻微外扩用于吃掉原版框的 1~2px 漏边，但避免过度扩张导致圆角观感变形
            int pad = 0;
            Rectangle baseRect = ExpandRectangleByPixels(itemRect, pad);
            // 圆角做得更“小”，尽量贴近边缘，避免四角露出原版方角/边框（穿帮）
            int radius = Math.Clamp((int)MathF.Round(itemRect.Height * 0.12f), 6, 10);
            radius = Math.Min(radius, Math.Min(baseRect.Width / 2, baseRect.Height / 2));
            radius = Math.Max(0, radius);

            float baseAlpha = MathHelper.Clamp(1.00f * intensityScale, 0f, 1f);
            DrawRoundedRectFill(sb, baseRect, radius, new Color(5, 4, 10) * baseAlpha);

            int contentInset = Math.Max(3, (int)MathF.Ceiling(radius * 0.34f));
            Rectangle contentRect = InsetRectangle(baseRect, contentInset);
            if (contentRect.Width <= 2 || contentRect.Height <= 2)
                return;

            float hue = 0.5f + 0.5f * MathF.Sin(time * 0.65f);
            Color nebulaA = Color.Lerp(lavender, gold, hue);
            Color nebulaB = Color.Lerp(new Color(110, 80, 190), new Color(255, 180, 90), 0.35f + 0.65f * hue);

            // 中心轻微发光，让“黑底”更有层次与宇宙深度
            DrawSoftCenterGlow(sb, contentRect, time, intensityScale);

            DrawNebula(sb, contentRect, time, nebulaA, nebulaB, intensityScale);
            DrawGalaxies(sb, contentRect, time, intensityScale);
            DrawStardust(sb, contentRect, time, gold, lavender, intensityScale);
            DrawStars(sb, contentRect, time, gold, lavender, intensityScale);
            DrawHorizontalFade(sb, contentRect, intensityScale);
            DrawVerticalFade(sb, contentRect, intensityScale);
        }

        private static void DrawSoftCenterGlow(SpriteBatch sb, Rectangle rect, float time, float intensityScale)
        {
            if (_softParticleTexture == null || _softParticleTexture.IsDisposed)
                return;

            Vector2 center = new Vector2(rect.Center.X, rect.Center.Y);
            Vector2 origin = new Vector2(_softParticleTexture.Width * 0.5f, _softParticleTexture.Height * 0.5f);

            float baseScale = rect.Height / Math.Max(1f, _softParticleTexture.Height);
            float s1 = baseScale * 2.10f;
            float s2 = baseScale * 1.35f;

            float pulse = 0.92f + 0.08f * (0.5f + 0.5f * MathF.Sin(time * 1.15f));
            Color glowA = new Color(90, 60, 165) * (0.18f * intensityScale * pulse);
            Color glowB = new Color(255, 190, 120) * (0.08f * intensityScale * pulse);

            sb.Draw(_softParticleTexture, center, null, glowA, 0f, origin, s1, SpriteEffects.None, 0f);
            sb.Draw(_softParticleTexture, center + new Vector2(rect.Width * 0.18f, -rect.Height * 0.10f), null, glowB, 0f, origin, s2, SpriteEffects.None, 0f);
        }

        private static void DrawNebula(SpriteBatch sb, Rectangle rect, float time, Color colorA, Color colorB, float intensityScale)
        {
            if (_nebulaTexture == null || _nebulaTexture.IsDisposed)
                return;

            float speedFarPx = 7.5f;
            float speedNearPx = 14f;
            float speedWispPx = 20f;

            float scrollFar = time * speedFarPx;
            float scrollNear = time * speedNearPx;
            float scrollWisp = time * speedWispPx;

            float hScale = rect.Height / (float)_nebulaTexture.Height;
            float farScale = hScale * 1.65f;
            float nearScale = hScale * 1.10f;
            float wispScale = hScale * 0.80f;

            Color farColor = Color.Lerp(colorA, colorB, 0.20f) * (0.16f * intensityScale);
            Color nearColor = Color.Lerp(colorA, colorB, 0.75f) * (0.20f * intensityScale);
            Color wispColor = Color.Lerp(colorA, colorB, 0.55f) * (0.10f * intensityScale);

            DrawTiledClipped(sb, _nebulaTexture, rect, new Vector2(scrollFar, 0f), farScale, farColor);
            DrawTiledClipped(sb, _nebulaTexture, rect, new Vector2(scrollNear, 0f), nearScale, nearColor);
            DrawTiledClipped(sb, _nebulaTexture, rect, new Vector2(scrollWisp, 0f), wispScale, wispColor);

            DrawGalaxyBand(sb, rect, time, Color.Lerp(colorA, colorB, 0.55f) * (0.18f * intensityScale));
        }

        private static void DrawStardust(SpriteBatch sb, Rectangle rect, float time, Color gold, Color lavender, float intensityScale)
        {
            float baseAlpha = 0.30f * intensityScale;

            for (int i = 0; i < DustCount; i++)
            {
                float x01 = Hash01(10f + i * 1.71f);
                float y01 = Hash01(20f + i * 2.13f);

                float layer = Hash01(30f + i * 7.1f);

                float speedPx = MathHelper.Lerp(10f, 26f, layer);
                float scroll01 = (time * speedPx) / Math.Max(1f, rect.Width);
                float x = rect.X + rect.Width * Frac(x01 + scroll01);
                float y = rect.Y + rect.Height * y01;

                if (x < rect.X + 2 || x > rect.Right - 2 || y < rect.Y + 2 || y > rect.Bottom - 2)
                    continue;

                float twinkle = 0.55f + 0.45f * (0.5f + 0.5f * MathF.Sin(time * (0.9f + 0.6f * layer) + i * 1.9f));
                float a = baseAlpha * twinkle * (0.55f + 0.45f * layer);

                float colorMix = Hash01(40f + i * 3.77f + time * 0.03f);
                Color c = Color.Lerp(lavender, gold, colorMix) * a;

                float sizePx = MathHelper.Lerp(0.7f, 1.9f, Hash01(50f + i * 5.11f));
                DrawSoftDot(sb, new Vector2(x, y), sizePx, c);
            }
        }

        private static void DrawGalaxies(SpriteBatch sb, Rectangle rect, float time, float intensityScale)
        {
            if (_galaxyTexture == null || _galaxyTexture.IsDisposed)
                return;

            float baseAlpha = 0.34f * intensityScale;

            for (int i = 0; i < GalaxyCount; i++)
            {
                float u = Halton01(i + 1, 2);
                float v = Halton01(i + 1, 3);
                float layer = Hash01(3100f + i * 7.13f);

                float speedPx = MathHelper.Lerp(4.5f, 11.5f, layer);
                float scroll01 = (time * speedPx) / Math.Max(1f, rect.Width);

                float x = rect.X + rect.Width * Frac(u + scroll01);
                float y = rect.Y + rect.Height * MathHelper.Lerp(0.12f, 0.88f, v);

                if (x < rect.X + 6 || x > rect.Right - 6 || y < rect.Y + 6 || y > rect.Bottom - 6)
                    continue;

                float sizePx = MathHelper.Lerp(rect.Height * 0.16f, rect.Height * 0.36f, Hash01(3200f + i * 3.77f));
                float aspect = MathHelper.Lerp(1.20f, 2.10f, Hash01(3300f + i * 5.17f));
                float rot = HashSigned(3400f + i * 9.31f) * 0.55f;

                float flicker = 0.86f + 0.14f * StarFlicker01(time * 0.35f, i, layer);

                Color c = Desaturate(GetGalaxyColor(i), 0.42f) * (baseAlpha * (0.60f + 0.40f * (1f - layer)) * flicker);

                float sx = (sizePx * aspect) / Math.Max(1f, _galaxyTexture.Width);
                float sy = sizePx / Math.Max(1f, _galaxyTexture.Height);

                DrawCentered(sb, _galaxyTexture, new Vector2(x, y), rot, new Vector2(sx, sy), c);
                DrawCentered(sb, _galaxyTexture, new Vector2(x, y), rot, new Vector2(sx * 0.55f, sy * 0.55f), Color.White * (c.A / 255f * 0.08f));
            }
        }

        private static void DrawStars(SpriteBatch sb, Rectangle rect, float time, Color gold, Color lavender, float intensityScale)
        {
            float baseAlpha = 0.72f * intensityScale;

            for (int i = 0; i < StarCount; i++)
            {
                float x01 = Hash01(110f + i * 9.17f);
                float y01 = Hash01(120f + i * 8.33f);
                float layer = Hash01(130f + i * 2.29f);

                float speedPx = MathHelper.Lerp(6f, 16f, layer);
                float scroll01 = (time * speedPx) / Math.Max(1f, rect.Width);

                float x = rect.X + rect.Width * Frac(x01 + scroll01);
                float y = rect.Y + rect.Height * y01;

                if (x < rect.X + 2 || x > rect.Right - 2 || y < rect.Y + 2 || y > rect.Bottom - 2)
                    continue;

                float flicker = StarFlicker01(time, i, layer);
                float a = baseAlpha * (0.30f + 0.70f * flicker) * (0.75f + 0.25f * layer);

                float colorMix = Hash01(140f + i * 4.77f + time * 0.04f);
                Color c = Color.Lerp(gold, lavender, colorMix) * a;

                float sizePx = MathHelper.Lerp(1.4f, 3.6f, Hash01(150f + i * 5.97f)) * (0.75f + 0.55f * flicker);
                DrawSoftDot(sb, new Vector2(x, y), sizePx, c);
                DrawSoftDot(sb, new Vector2(x, y), sizePx * 0.55f, Color.White * (a * 0.30f * (0.55f + 0.45f * flicker)));
            }

        }

        private static void DrawCentered(SpriteBatch sb, Texture2D texture, Vector2 center, float rotation, Vector2 scale, Color color)
        {
            Vector2 origin = new Vector2(texture.Width * 0.5f, texture.Height * 0.5f);
            sb.Draw(texture, center, null, color, rotation, origin, scale, SpriteEffects.None, 0f);
        }

        private static void EnsureTextures()
        {
            GraphicsDevice gd = Main.instance?.GraphicsDevice;
            if (gd == null)
                return;

            if (!ReferenceEquals(_generatedTextureDevice, gd))
            {
                DisposeGeneratedTextures();
                _generatedTextureDevice = gd;
            }

            if (IsTextureUsable(_softParticleTexture, gd) &&
                IsTextureUsable(_nebulaTexture, gd) &&
                IsTextureUsable(_galaxyTexture, gd))
                return;

            try
            {
                if (!IsTextureUsable(_softParticleTexture, gd))
                {
                    TryDispose(ref _softParticleTexture);
                    _softParticleTexture = CreateSoftParticleTexture(gd, 96);
                }

                if (!IsTextureUsable(_nebulaTexture, gd))
                {
                    TryDispose(ref _nebulaTexture);
                    _nebulaTexture = CreateNebulaNoiseTexture(gd, NebulaTextureWidth, NebulaTextureHeight);
                }

                if (!IsTextureUsable(_galaxyTexture, gd))
                {
                    TryDispose(ref _galaxyTexture);
                    _galaxyTexture = CreateGalaxyTexture(gd, 256);
                }
            }
            catch
            {
                DisposeGeneratedTextures();
            }

            _cornerMaskTextures ??= new Texture2D[64];
        }

        private static bool IsTextureUsable(Texture2D texture, GraphicsDevice device)
        {
            if (texture == null || device == null)
                return false;

            try
            {
                return !texture.IsDisposed && ReferenceEquals(texture.GraphicsDevice, device);
            }
            catch
            {
                return false;
            }
        }

        private static Texture2D CreateSoftParticleTexture(GraphicsDevice gd, int size)
        {
            var texture = new Texture2D(gd, size, size, false, SurfaceFormat.Color);
            var data = new Color[size * size];

            float cx = (size - 1) * 0.5f;
            float cy = (size - 1) * 0.5f;
            float invR = 1f / (MathF.Min(cx, cy) + 0.0001f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - cx) * invR;
                    float dy = (y - cy) * invR;
                    float r = MathF.Sqrt(dx * dx + dy * dy);

                    float core = Gaussian(r, mean: 0.0f, sigma: 0.23f);
                    float halo = 0.75f * Gaussian(r, mean: 0.45f, sigma: 0.20f);
                    float outer = 0.35f * Gaussian(r, mean: 0.78f, sigma: 0.17f);
                    float a = MathF.Min(1f, core + halo + outer);

                    byte v = (byte)(a * 255f);
                    data[y * size + x] = new Color(v, v, v, v);
                }
            }

            return UploadTexture(texture, data);
        }

        private static Texture2D CreateNebulaNoiseTexture(GraphicsDevice gd, int width, int height)
        {
            var texture = new Texture2D(gd, width, height, false, SurfaceFormat.Color);
            var data = new Color[width * height];

            const int seed = 9311;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)width;
                    float v = y / (float)height;

                    float warpX = (FbmPeriodic01(u, v, octaves: 3, seed: seed + 17) - 0.5f) * 0.20f;
                    float warpY = (FbmPeriodic01(u, v, octaves: 3, seed: seed + 29) - 0.5f) * 0.18f;

                    float n = FbmPeriodic01(Frac(u + warpX), Frac(v + warpY), octaves: 5, seed: seed);
                    float ridged = 1f - MathF.Abs(2f * n - 1f);

                    float clouds = MathF.Pow(MathF.Max(0f, ridged), 1.55f);
                    float wisps = 0.55f * MathF.Pow(MathF.Max(0f, n), 2.35f);

                    float a = MathHelper.Clamp(clouds * 0.90f + wisps, 0f, 1f);
                    a *= a;

                    byte b = (byte)(a * 255f);
                    data[y * width + x] = new Color(b, b, b, b);
                }
            }

            return UploadTexture(texture, data);
        }

        private static Texture2D CreateGalaxyTexture(GraphicsDevice gd, int size)
        {
            var texture = new Texture2D(gd, size, size, false, SurfaceFormat.Color);
            var data = new Color[size * size];

            float cx = (size - 1) * 0.5f;
            float cy = (size - 1) * 0.5f;
            float invCx = 1f / (cx + 0.0001f);
            float invCy = 1f / (cy + 0.0001f);

            const int seed = 17713;
            const float arms = 3.0f;
            const float twist = 8.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x - cx) * invCx;
                    float py = (y - cy) * invCy;

                    float r = MathF.Sqrt(px * px + py * py);
                    if (r >= 1.18f)
                    {
                        data[y * size + x] = Color.Transparent;
                        continue;
                    }

                    float theta = MathF.Atan2(py, px);

                    float warp = (Fbm01(px * 1.65f, py * 1.65f, octaves: 3, seed: seed + 11) - 0.5f) * 0.55f;
                    float rr = MathF.Max(0.0001f, r);
                    float armPhase = arms * (theta + warp * 0.45f) + twist * MathF.Log(rr + 0.055f);
                    float arm = 0.5f + 0.5f * MathF.Cos(armPhase);
                    arm = MathF.Pow(MathHelper.Clamp(arm, 0f, 1f), 7.0f);

                    float core = MathF.Exp(-r * r * 11.5f);
                    float bulge = MathF.Exp(-r * 6.2f);
                    float disk = MathF.Exp(-r * 2.35f);

                    float mottle = 0.75f + 0.35f * (Fbm01(px * 2.6f, py * 2.6f, octaves: 4, seed: seed + 29) - 0.5f);
                    float dustN = Fbm01(px * 3.6f, py * 3.6f, octaves: 3, seed: seed + 47);
                    float dust = MathF.Pow(MathHelper.Clamp(dustN, 0f, 1f), 2.2f) * disk;
                    dust *= 0.30f + 0.70f * (1f - arm);

                    float armsBright = disk * (0.08f + 0.62f * arm) * mottle;
                    float brightness = core * 1.05f + bulge * 0.55f + armsBright;
                    brightness -= dust * 0.55f;

                    float outer = SmoothStep01((1.05f - r) / 0.18f);
                    brightness *= outer;

                    brightness = MathHelper.Clamp(brightness, 0f, 1f);
                    byte v = (byte)(brightness * 255f);
                    data[y * size + x] = new Color(v, v, v, v);
                }
            }

            return UploadTexture(texture, data);
        }

        private static float Frac(float v)
        {
            return v - MathF.Floor(v);
        }

        private static float Hash01(float v)
        {
            float s = MathF.Sin(v * 12.9898f) * 43758.5453f;
            return Frac(s);
        }

        private static float ValueNoise01(float x, float y, int seed)
        {
            int x0 = (int)MathF.Floor(x);
            int y0 = (int)MathF.Floor(y);
            int x1 = x0 + 1;
            int y1 = y0 + 1;

            float fx = x - x0;
            float fy = y - y0;

            float v00 = Hash2To01(x0, y0, seed);
            float v10 = Hash2To01(x1, y0, seed);
            float v01 = Hash2To01(x0, y1, seed);
            float v11 = Hash2To01(x1, y1, seed);

            float u = SmoothStep01(fx);
            float v = SmoothStep01(fy);

            float a = MathHelper.Lerp(v00, v10, u);
            float b = MathHelper.Lerp(v01, v11, u);
            return MathHelper.Lerp(a, b, v);
        }

        private static float Fbm01(float x, float y, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 0.52f;
            float norm = 0f;

            int maxOctaves = Math.Max(1, Math.Min(8, octaves));
            for (int o = 0; o < maxOctaves; o++)
            {
                float freq = 1 << o;
                float n = ValueNoise01(x * freq, y * freq, seed + o * 1013);
                sum += n * amp;
                norm += amp;
                amp *= 0.58f;
            }

            return norm > 0f ? sum / norm : 0f;
        }

        private static float Halton01(int index, int b)
        {
            float f = 1f;
            float r = 0f;
            int i = Math.Max(1, index);

            while (i > 0)
            {
                f /= b;
                r += f * (i % b);
                i /= b;
            }

            return r;
        }

        private static float ValueNoisePeriodic01(float x01, float y01, int frequency, int seed)
        {
            if (frequency <= 0)
                return 0f;

            float x = x01 * frequency;
            float y = y01 * frequency;

            int x0 = (int)MathF.Floor(x);
            int y0 = (int)MathF.Floor(y);
            int x1 = x0 + 1;
            int y1 = y0 + 1;

            float fx = x - x0;
            float fy = y - y0;

            x0 = PositiveMod(x0, frequency);
            y0 = PositiveMod(y0, frequency);
            x1 = PositiveMod(x1, frequency);
            y1 = PositiveMod(y1, frequency);

            float v00 = Hash2To01(x0, y0, seed);
            float v10 = Hash2To01(x1, y0, seed);
            float v01 = Hash2To01(x0, y1, seed);
            float v11 = Hash2To01(x1, y1, seed);

            float u = SmoothStep01(fx);
            float v = SmoothStep01(fy);

            float a = MathHelper.Lerp(v00, v10, u);
            float b = MathHelper.Lerp(v01, v11, u);
            return MathHelper.Lerp(a, b, v);
        }

        private static float FbmPeriodic01(float x01, float y01, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 0.55f;
            float norm = 0f;

            int maxOctaves = Math.Max(1, Math.Min(8, octaves));
            for (int o = 0; o < maxOctaves; o++)
            {
                int freq = 1 << o;
                float n = ValueNoisePeriodic01(x01, y01, freq, seed + o * 1013);
                sum += n * amp;
                norm += amp;
                amp *= 0.58f;
            }

            return norm > 0f ? sum / norm : 0f;
        }

        private static float Hash2To01(int x, int y, int seed)
        {
            unchecked
            {
                int h = seed;
                h ^= x * 374761393;
                h = (h << 13) ^ h;
                h ^= y * 668265263;
                h = (h << 15) ^ h;
                h *= 1274126177;
                return (h & 0x7fffffff) / 2147483647f;
            }
        }

        private static float SmoothStep01(float t)
        {
            t = MathHelper.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        private static int PositiveMod(int x, int m)
        {
            int r = x % m;
            return r < 0 ? r + m : r;
        }

        private static float HashSigned(float v)
        {
            return Hash01(v) * 2f - 1f;
        }

        private static float Noise1D01(float t, int seed)
        {
            float x = t;
            int x0 = (int)MathF.Floor(x);
            int x1 = x0 + 1;
            float f = x - x0;

            float n0 = Hash2To01(x0, 0, seed);
            float n1 = Hash2To01(x1, 0, seed);
            return MathHelper.Lerp(n0, n1, SmoothStep01(f));
        }

        private static float StarFlicker01(float time, int i, float layer)
        {
            float freq = MathHelper.Lerp(1.1f, 2.9f, layer);
            float phase = Hash01(6000f + i * 9.31f) * MathHelper.TwoPi;

            float baseWave = 0.5f + 0.5f * MathF.Sin(time * freq + phase);
            float noise = Noise1D01(time * (0.45f + 0.70f * layer) + i * 0.17f, 8000 + i * 13);

            float burst = SmoothStep01(MathHelper.Clamp((noise - 0.55f) / 0.35f, 0f, 1f));
            float flicker = MathHelper.Lerp(baseWave, 1f, burst * 0.65f);
            return MathHelper.Clamp(flicker, 0f, 1f);
        }

        private static float Gaussian(float x, float mean, float sigma)
        {
            float d = (x - mean) / (sigma + 0.000001f);
            return MathF.Exp(-0.5f * d * d);
        }

        private static Color Desaturate(Color c, float amount01)
        {
            float a = MathHelper.Clamp(amount01, 0f, 1f);
            byte lum = (byte)((c.R * 0.299f) + (c.G * 0.587f) + (c.B * 0.114f));
            var gray = new Color(lum, lum, lum, c.A);
            return Color.Lerp(c, gray, a);
        }

        private static Color GetGalaxyColor(int i)
        {
            int idx = (int)(Hash01(5000f + i * 3.77f) * 4f) & 3;
            return idx switch
            {
                0 => new Color(140, 180, 255),
                1 => new Color(205, 165, 255),
                2 => new Color(255, 212, 150),
                _ => new Color(255, 165, 150),
            };
        }

        private static void DrawSoftDot(SpriteBatch sb, Vector2 pos, float sizePx, Color color)
        {
            float scale = sizePx / Math.Max(1f, _softParticleTexture.Width);
            Vector2 origin = new Vector2(_softParticleTexture.Width * 0.5f, _softParticleTexture.Height * 0.5f);
            sb.Draw(_softParticleTexture, pos, null, color, 0f, origin, scale, SpriteEffects.None, 0f);
        }

        private static void DrawRect(SpriteBatch sb, Rectangle rect, Color color)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.Draw(pixel, rect, color);
        }

        private static void DrawRoundedRectFill(SpriteBatch sb, Rectangle rect, int radius, Color color)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            radius = Math.Max(0, Math.Min(radius, Math.Min(rect.Width / 2, rect.Height / 2)));
            if (radius <= 0)
            {
                DrawRect(sb, rect, color);
                return;
            }

            Texture2D pixel = TextureAssets.MagicPixel.Value;

            int innerW = rect.Width - radius * 2;
            int innerH = rect.Height - radius * 2;

            if (innerW > 0)
                sb.Draw(pixel, new Rectangle(rect.X + radius, rect.Y, innerW, rect.Height), color);

            if (innerH > 0)
            {
                sb.Draw(pixel, new Rectangle(rect.X, rect.Y + radius, radius, innerH), color);
                sb.Draw(pixel, new Rectangle(rect.Right - radius, rect.Y + radius, radius, innerH), color);
            }

            Texture2D cornerMask = GetCornerMaskTexture(radius);
            if (cornerMask == null || cornerMask.IsDisposed)
                return;

            var src = new Rectangle(0, 0, cornerMask.Width, cornerMask.Height);

            // 四个角严格复用同一张 mask + 翻转，保证完全对称一致
            sb.Draw(cornerMask, new Rectangle(rect.X, rect.Y, radius, radius), src, color, 0f, Vector2.Zero, SpriteEffects.None, 0f);
            sb.Draw(cornerMask, new Rectangle(rect.Right - radius, rect.Y, radius, radius), src, color, 0f, Vector2.Zero, SpriteEffects.FlipHorizontally, 0f);
            sb.Draw(cornerMask, new Rectangle(rect.X, rect.Bottom - radius, radius, radius), src, color, 0f, Vector2.Zero, SpriteEffects.FlipVertically, 0f);
            sb.Draw(cornerMask, new Rectangle(rect.Right - radius, rect.Bottom - radius, radius, radius), src, color, 0f, Vector2.Zero, SpriteEffects.FlipHorizontally | SpriteEffects.FlipVertically, 0f);
        }

        private static Texture2D GetCornerMaskTexture(int radius)
        {
            if (radius <= 0)
                return null;

            _cornerMaskTextures ??= new Texture2D[64];
            if (radius >= _cornerMaskTextures.Length)
                return null;

            Texture2D existing = _cornerMaskTextures[radius];
            GraphicsDevice gd = Main.instance?.GraphicsDevice;
            if (gd == null)
                return null;

            if (IsTextureUsable(existing, gd))
                return existing;

            TryDispose(ref existing);
            try
            {
                existing = CreateCornerMaskTexture(gd, radius);
            }
            catch
            {
                existing = null;
            }

            _cornerMaskTextures[radius] = existing;
            return existing;
        }

        private static Texture2D CreateCornerMaskTexture(GraphicsDevice gd, int radius)
        {
            int size = Math.Max(2, radius);
            var texture = new Texture2D(gd, size, size, false, SurfaceFormat.Color);
            var data = new Color[size * size];

            // 生成左上角 1/4 圆的覆盖率 mask：圆内 alpha=1，圆外 alpha=0，边界 1px 平滑
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = radius - (x + 0.5f);
                    float dy = radius - (y + 0.5f);
                    float dist = MathF.Sqrt(dx * dx + dy * dy);

                    float edge = radius - dist;
                    // 稍微“向外吃”一点，减少 1px 级半透明带导致的露底（穿帮）观感
                    float a = MathHelper.Clamp(edge + 0.85f, 0f, 1f);
                    a = a * a * (3f - 2f * a);

                    byte alpha = (byte)(a * 255f);
                    data[y * size + x] = new Color(255, 255, 255, alpha);
                }
            }

            return UploadTexture(texture, data);
        }

        private static Texture2D UploadTexture(Texture2D texture, Color[] data)
        {
            try
            {
                texture.SetData(data);
                return texture;
            }
            catch
            {
                TryDispose(ref texture);
                throw;
            }
        }

        private static void DisposeGeneratedTextures()
        {
            _generatedTextureDevice = null;
            var textures = new List<Texture2D>();
            CollectTexture(ref _softParticleTexture, textures);
            CollectTexture(ref _nebulaTexture, textures);
            CollectTexture(ref _galaxyTexture, textures);

            if (_cornerMaskTextures != null)
            {
                for (int i = 0; i < _cornerMaskTextures.Length; i++)
                    CollectTexture(ref _cornerMaskTextures[i], textures);
            }

            _cornerMaskTextures = null;
            if (textures.Count == 0)
                return;

            try
            {
                Main.RunOnMainThread(() => DisposeTextures(textures)).GetAwaiter().GetResult();
            }
            catch
            {
                // 图形设备不可用时交由进程回收；禁止在工作线程强行释放 FNA 资源。
            }
        }

        private static void CollectTexture(ref Texture2D texture, List<Texture2D> textures)
        {
            Texture2D value = texture;
            texture = null;
            if (value != null)
                textures.Add(value);
        }

        private static void DisposeTextures(List<Texture2D> textures)
        {
            foreach (Texture2D texture in textures)
            {
                try
                {
                    if (!texture.IsDisposed)
                        texture.Dispose();
                }
                catch
                {
                }
            }
        }

        private static void TryDispose(ref Texture2D texture)
        {
            Texture2D value = texture;
            texture = null;
            if (value == null)
                return;

            try
            {
                if (!value.IsDisposed)
                    value.Dispose();
            }
            catch
            {
            }
        }

        private static void DrawHorizontalFade(SpriteBatch sb, Rectangle rect, float intensityScale)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            float fadeWidth = MathHelper.Clamp(rect.Width * 0.18f, 12f, 72f);
            fadeWidth = MathF.Min(fadeWidth, rect.Width * 0.30f);
            int steps = Math.Max(1, Math.Min(14, (int)MathF.Ceiling(fadeWidth)));

            float maxA = 0.72f * MathHelper.Clamp(intensityScale, 0f, 1.25f);
            if (maxA <= 0f || fadeWidth <= 0f)
                return;

            int w = Math.Max(1, (int)MathF.Ceiling(fadeWidth / steps));
            for (int s = 0; s < steps; s++)
            {
                float t = steps <= 1 ? 1f : s / (float)(steps - 1);
                float a = maxA * MathF.Pow(1f - SmoothStep01(t), 1.55f);
                if (a <= 0f)
                    continue;

                var c = new Color(0, 0, 0) * a;
                sb.Draw(pixel, new Rectangle(rect.X + s * w, rect.Y, w, rect.Height), c);
                sb.Draw(pixel, new Rectangle(rect.Right - (s + 1) * w, rect.Y, w, rect.Height), c);
            }
        }

        private static void DrawVerticalFade(SpriteBatch sb, Rectangle rect, float intensityScale)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            float fadeHeight = MathHelper.Clamp(rect.Height * 0.22f, 10f, 30f);
            fadeHeight = MathF.Min(fadeHeight, rect.Height * 0.34f);
            int steps = Math.Max(1, Math.Min(12, (int)MathF.Ceiling(fadeHeight)));

            float maxA = 0.62f * MathHelper.Clamp(intensityScale, 0f, 1.25f);
            if (maxA <= 0f || fadeHeight <= 0f)
                return;

            int h = Math.Max(1, (int)MathF.Ceiling(fadeHeight / steps));
            for (int s = 0; s < steps; s++)
            {
                float t = steps <= 1 ? 1f : s / (float)(steps - 1);
                float a = maxA * MathF.Pow(1f - SmoothStep01(t), 1.55f);
                if (a <= 0f)
                    continue;

                var c = new Color(0, 0, 0) * a;
                sb.Draw(pixel, new Rectangle(rect.X, rect.Y + s * h, rect.Width, h), c);
                sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - (s + 1) * h, rect.Width, h), c);
            }
        }

        private static void DrawTiledClipped(SpriteBatch sb, Texture2D texture, Rectangle dest, Vector2 scrollPx, float scale, Color color)
        {
            if (dest.Width <= 0 || dest.Height <= 0)
                return;

            int tileW = Math.Max(1, (int)MathF.Ceiling(texture.Width * scale));
            int tileH = Math.Max(1, (int)MathF.Ceiling(texture.Height * scale));

            float sx = scrollPx.X % tileW;
            float sy = scrollPx.Y % tileH;
            if (sx < 0) sx += tileW;
            if (sy < 0) sy += tileH;

            int startX = dest.X - (int)sx;
            int startY = dest.Y - (int)sy;

            for (int y = startY; y < dest.Bottom; y += tileH)
            {
                for (int x = startX; x < dest.Right; x += tileW)
                {
                    Rectangle tileRect = new Rectangle(x, y, tileW, tileH);
                    Rectangle drawRect = Rectangle.Intersect(dest, tileRect);
                    if (drawRect.Width <= 0 || drawRect.Height <= 0)
                        continue;

                    int srcX = (int)MathF.Floor((drawRect.X - tileRect.X) / scale);
                    int srcY = (int)MathF.Floor((drawRect.Y - tileRect.Y) / scale);
                    int srcW = (int)MathF.Ceiling(drawRect.Width / scale);
                    int srcH = (int)MathF.Ceiling(drawRect.Height / scale);

                    if (srcW <= 0 || srcH <= 0)
                        continue;

                    if (srcX < 0) { srcW += srcX; srcX = 0; }
                    if (srcY < 0) { srcH += srcY; srcY = 0; }
                    if (srcX + srcW > texture.Width) srcW = texture.Width - srcX;
                    if (srcY + srcH > texture.Height) srcH = texture.Height - srcY;
                    if (srcW <= 0 || srcH <= 0)
                        continue;

                    sb.Draw(texture, drawRect, new Rectangle(srcX, srcY, srcW, srcH), color);
                }
            }
        }

        private static void DrawGalaxyBand(SpriteBatch sb, Rectangle rect, float time, Color color)
        {
            if (_softParticleTexture == null || _softParticleTexture.IsDisposed)
                return;

            float speedPx = 10f;
            float scroll01 = (time * speedPx) / Math.Max(1f, rect.Width);
            float centerX = rect.X + rect.Width * Frac(0.35f + scroll01);
            float centerY = rect.Y + rect.Height * 0.52f;

            float bandLength = rect.Width * 0.95f;
            float bandThickness = rect.Height * 0.85f;
            float scaleX = bandLength / Math.Max(1f, _softParticleTexture.Width);
            float scaleY = bandThickness / Math.Max(1f, _softParticleTexture.Height);

            float rot = -0.11f;
            DrawCentered(sb, _softParticleTexture, new Vector2(centerX, centerY), rot, new Vector2(scaleX, scaleY), color);
            DrawCentered(sb, _softParticleTexture, new Vector2(centerX, centerY), rot, new Vector2(scaleX * 0.78f, scaleY * 0.62f), Color.White * (color.A / 255f * 0.12f));
        }

        private static Rectangle InsetRectangle(Rectangle rect, int inset)
        {
            inset = Math.Max(0, inset);
            int x = rect.X + inset;
            int y = rect.Y + inset;
            int w = rect.Width - inset * 2;
            int h = rect.Height - inset * 2;
            if (w < 0) w = 0;
            if (h < 0) h = 0;
            return new Rectangle(x, y, w, h);
        }

        private static Rectangle ExpandRectangleByPixels(Rectangle rect, int pad)
        {
            pad = Math.Max(0, pad);
            int x = rect.X - pad;
            int y = rect.Y - pad;
            int w = rect.Width + pad * 2;
            int h = rect.Height + pad * 2;
            if (w < 0) w = 0;
            if (h < 0) h = 0;
            return new Rectangle(x, y, w, h);
        }

        private static Rectangle ToInsetRectangle(CalculatedStyle style, int inset)
        {
            int left = (int)MathF.Floor(style.X) + inset;
            int top = (int)MathF.Floor(style.Y) + inset;
            int right = (int)MathF.Ceiling(style.X + style.Width) - inset;
            int bottom = (int)MathF.Ceiling(style.Y + style.Height) - inset;

            int x = left;
            int y = top;
            int w = right - left;
            int h = bottom - top;
            if (w < 0) w = 0;
            if (h < 0) h = 0;
            return new Rectangle(x, y, w, h);
        }

        private sealed class ReferenceEqualityComparer<T> : IEqualityComparer<T>
            where T : class
        {
            public static readonly ReferenceEqualityComparer<T> Instance = new();

            public bool Equals(T x, T y) => ReferenceEquals(x, y);

            public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }
}
