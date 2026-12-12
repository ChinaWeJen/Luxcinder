using Microsoft.Xna.Framework;
using Luxcinder.Common.Systems;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Reflection;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.States;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.Menu;

public sealed class CharacterCreationNameTipSystem : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    private const string TipKey = "Mods.Luxcinder.UI.CharacterCreation.NameAffectsStory";
    private const string TipPrefixKey = "Mods.Luxcinder.UI.CharacterCreation.NameTipPrefix";
    private const string TipFallbackZh = "您的取名会影响到剧情发展，请认真填写";
    private const string TipFallbackEn = "Your name will affect the story. Please choose carefully.";
    private const string TipPrefixFallbackZh = "Luxcinder 模组：";
    private const string TipPrefixFallbackEn = "Luxcinder Mod: ";

    // 手调：相对“创建”按钮的位置偏移（UI 缩放坐标系下）
    // 负数向左，正数向右
    private const float TipOffsetFromCreateButtonCenterXPixels = -100f;
    // 正数向下，负数向上（以按钮底边为基准）
    private const float TipOffsetFromCreateButtonBottomYPixels = 90f;

    // 手调：整体缩放
    private const float TipScale = 1.05f;

    private static readonly Color TipMainColor = new(210, 205, 255);
    private static readonly Color TipAccentColor = new(154, 149, 232);

    private static readonly FieldInfo SpriteBatchBeginCalledField =
        typeof(SpriteBatch).GetField("beginCalled", BindingFlags.Instance | BindingFlags.NonPublic) ??
        typeof(SpriteBatch).GetField("_beginCalled", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo UIElementElementsField =
        typeof(UIElement).GetField("_elements", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly PropertyInfo UIElementElementsProperty =
        typeof(UIElement).GetProperty("Elements", BindingFlags.Instance | BindingFlags.Public);

    private static readonly Type UiTextType =
        typeof(ModLoader).Assembly.GetType("Terraria.GameContent.UI.Elements.UIText", throwOnError: false);

    private static readonly MethodInfo UiTextGetTextMethod =
        UiTextType?.GetMethod("GetText", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, binder: null, types: Type.EmptyTypes, modifiers: null);

    private static readonly PropertyInfo UiTextTextProperty =
        UiTextType?.GetProperty("Text", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static readonly FieldInfo UiTextTextField =
        UiTextType?.GetField("_text", BindingFlags.Instance | BindingFlags.NonPublic) ??
        UiTextType?.GetField("Text", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    public override void OnModLoad()
    {
        if (Main.dedServ)
            return;

        On_Main.DrawMenu += On_Main_DrawMenu;
    }

    public override void OnModUnload()
    {
        if (Main.dedServ)
            return;

        On_Main.DrawMenu -= On_Main_DrawMenu;
    }

    private void On_Main_DrawMenu(On_Main.orig_DrawMenu orig, Main self, GameTime gameTime)
    {
        orig(self, gameTime);

        if (!Main.gameMenu)
            return;

        if (Main.MenuUI?.CurrentState is not UICharacterCreation)
            return;

        string tip = GetLocalizedOrFallback(TipKey, TipFallbackZh, TipFallbackEn);
        string prefix = GetLocalizedOrFallback(TipPrefixKey, TipPrefixFallbackZh, TipPrefixFallbackEn);

        tip = $"{prefix}{tip}";
        TryDrawTip(Main.spriteBatch, (UICharacterCreation)Main.MenuUI.CurrentState, tip);
    }

    private static string GetLocalizedOrFallback(string key, string zhFallback, string enFallback)
    {
        string value = Language.GetTextValue(key);
        if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
            return LuxcinderLanguageSystem.CultureName.StartsWith("zh") ? zhFallback : enFallback;

        return value;
    }

    private static void TryDrawTip(SpriteBatch spriteBatch, UICharacterCreation state, string tip)
    {
        if (spriteBatch == null)
            return;

        bool beginCalled = false;
        try
        {
            if (SpriteBatchBeginCalledField != null)
                beginCalled = (bool)SpriteBatchBeginCalledField.GetValue(spriteBatch);
        }
        catch { }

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
        }

        var font = FontAssets.MouseText.Value;

        float t = Main.GlobalTimeWrappedHourly;
        float floatY = UIPulseEffect.Sample(t, -2.5f, 2.5f, MathHelper.TwoPi / 2.6f);
        float shimmer = UIPulseEffect.Sample(t, 0f, 1f, MathHelper.TwoPi / 2.2f);

        Color main = TipMainColor * 0.95f;
        Color shadow = Color.Black * 0.55f;

        // 轻微紫色幻影：在主文字后面做一个很弱的偏移描边
        Color phantom = TipAccentColor * (0.12f + 0.10f * shimmer);

        Vector2 pos = ComputeTipPosition(state);
        pos.Y += floatY;
        Vector2 origin = font.MeasureString(tip) * 0.5f;

        Utils.DrawBorderStringFourWay(spriteBatch, font, tip, pos.X + 1f, pos.Y + 1f, phantom, Color.Transparent, origin, TipScale);
        Utils.DrawBorderStringFourWay(spriteBatch, font, tip, pos.X, pos.Y, main, shadow, origin, TipScale);

        if (!beginCalled)
            spriteBatch.End();
    }

    private static Vector2 ComputeTipPosition(UICharacterCreation state)
    {
        // 默认锚点：屏幕底部偏下（兜底）
        float fallbackY = Math.Max(0f, Main.screenHeight - 80f);
        Vector2 fallback = new Vector2(Main.screenWidth * 0.5f, fallbackY);

        if (state == null)
            return fallback;

        if (!TryFindCreateButtonBounds(state, out CalculatedStyle bounds))
            return fallback;

        float x = bounds.X + bounds.Width * 0.5f;
        float y = bounds.Y + bounds.Height;

        x += TipOffsetFromCreateButtonCenterXPixels;
        y += TipOffsetFromCreateButtonBottomYPixels;

        // 防止跑出屏幕
        x = MathHelper.Clamp(x, 40f, Main.screenWidth - 40f);
        y = MathHelper.Clamp(y, 20f, Main.screenHeight - 20f);

        return new Vector2(x, y);
    }

    private static bool TryFindCreateButtonBounds(UICharacterCreation state, out CalculatedStyle bounds)
    {
        bounds = default;

        // 方案 1：反射找“create”相关字段（最稳，避免受语言影响）
        try
        {
            FieldInfo[] fields = state.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            UIElement best = null;
            float bestScore = float.NegativeInfinity;

            foreach (FieldInfo f in fields)
            {
                if (!typeof(UIElement).IsAssignableFrom(f.FieldType))
                    continue;

                var elem = f.GetValue(state) as UIElement;
                if (elem == null)
                    continue;

                string name = f.Name ?? "";
                bool nameHintsCreate = name.IndexOf("create", StringComparison.OrdinalIgnoreCase) >= 0;

                CalculatedStyle d;
                try { d = elem.GetDimensions(); }
                catch { continue; }

                if (d.Width <= 0f || d.Height <= 0f)
                    continue;

                // 打分：字段名包含 create + 靠近右下角 + 尺寸像按钮
                float score = 0f;
                if (nameHintsCreate)
                    score += 1000f;

                score += (d.X / Math.Max(1f, Main.screenWidth)) * 10f;
                score += (d.Y / Math.Max(1f, Main.screenHeight)) * 10f;

                if (d.Width >= 140f && d.Height >= 40f)
                    score += 50f;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = elem;
                }
            }

            if (best != null)
            {
                bounds = best.GetDimensions();
                return true;
            }
        }
        catch { }

        // 方案 2：遍历 UI 树，找文本等于“创建/Create”的按钮文本，再取其父级面板
        string createLabel = Language.GetTextValue("UI.Create");
        if (string.IsNullOrWhiteSpace(createLabel))
            createLabel = "Create";

        UIElement found = FindFirst(state, e =>
        {
            if (UiTextType == null || !UiTextType.IsInstanceOfType(e))
                return false;
            string text = GetUITextText(e);
            return NormalizeForCompare(text) == NormalizeForCompare(createLabel);
        });

        if (found != null)
        {
            UIElement button = found.Parent ?? found;
            try { bounds = button.GetDimensions(); return true; } catch { }
        }

        return false;
    }

    private static string GetUITextText(UIElement element)
    {
        if (element == null || UiTextType == null)
            return "";

        try
        {
            if (UiTextGetTextMethod != null)
                return (string)(UiTextGetTextMethod.Invoke(element, parameters: null) ?? "");
        }
        catch { }

        try
        {
            if (UiTextTextProperty != null)
                return (string)(UiTextTextProperty.GetValue(element) ?? "");
        }
        catch { }

        try
        {
            if (UiTextTextField != null)
                return (string)(UiTextTextField.GetValue(element) ?? "");
        }
        catch { }

        return "";
    }

    private static UIElement FindFirst(UIElement root, Func<UIElement, bool> predicate)
    {
        if (root == null || predicate == null)
            return null;

        if (predicate(root))
            return root;

        foreach (UIElement child in EnumerateChildren(root))
        {
            UIElement hit = FindFirst(child, predicate);
            if (hit != null)
                return hit;
        }

        return null;
    }

    private static IEnumerable<UIElement> EnumerateChildren(UIElement element)
    {
        if (element == null)
            yield break;

        object childrenObj = null;
        try
        {
            if (UIElementElementsProperty != null)
                childrenObj = UIElementElementsProperty.GetValue(element);
            else if (UIElementElementsField != null)
                childrenObj = UIElementElementsField.GetValue(element);
        }
        catch { }

        if (childrenObj is System.Collections.IEnumerable enumerable)
        {
            foreach (object obj in enumerable)
            {
                if (obj is UIElement child)
                    yield return child;
            }
        }
    }

    private static string NormalizeForCompare(string s)
    {
        if (string.IsNullOrEmpty(s))
            return "";

        // 去空白 + 统一全角冒号，尽量提升跨语言/字体兼容性
        s = s.Replace("：", ":");
        Span<char> buffer = s.Length <= 256 ? stackalloc char[s.Length] : new char[s.Length];
        int n = 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c))
                continue;
            buffer[n++] = char.ToLowerInvariant(c);
        }
        return new string(buffer.Slice(0, n));
    }
}
