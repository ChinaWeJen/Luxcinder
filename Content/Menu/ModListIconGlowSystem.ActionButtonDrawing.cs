using ReLogic.Content;
using ReLogic.Graphics;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.Menu
{
    public sealed partial class ModListIconGlowSystem
    {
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

        private static Asset<Texture2D> _helpIconAsset;
        private static Asset<Texture2D> _modEnabledToggleAsset;
        private static Asset<Texture2D> _modDisabledToggleAsset;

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
            }

            if ((icon == null || icon.IsDisposed) && elementForFallback != null && TryGetElementTexture(elementForFallback, out Texture2D fallback))
                icon = fallback;

            return (icon != null && !icon.IsDisposed) ? icon : null;
        }
    }
}
