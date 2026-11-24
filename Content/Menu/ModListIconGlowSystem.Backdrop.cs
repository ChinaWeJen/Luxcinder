using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using ReLogic.Graphics;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;

namespace Luxcinder.Content.Menu
{
    public sealed partial class ModListIconGlowSystem
    {
        private const int DustCount = 220;
        private const int StarCount = 52;
        private const int GalaxyCount = 10;

        private static Dictionary<UIPanel, long> _trackedBackgroundPanels;
        private static Dictionary<UIPanel, float> _trackedBackgroundPanelIntensity;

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
            UISoftCenterGlowEffect.Draw(
                sb,
                _softParticleTexture,
                contentRect,
                time,
                intensityScale,
                new Color(90, 60, 165),
                new Color(255, 190, 120));

            DrawNebula(sb, contentRect, time, nebulaA, nebulaB, intensityScale);
            DrawGalaxies(sb, contentRect, time, intensityScale);
            DrawStardust(sb, contentRect, time, gold, lavender, intensityScale);
            DrawStars(sb, contentRect, time, gold, lavender, intensityScale);
            float horizontalFadeWidth = MathF.Min(MathHelper.Clamp(contentRect.Width * 0.18f, 12f, 72f), contentRect.Width * 0.3f);
            UIEdgeFadeEffect.DrawHorizontal(sb, contentRect, Color.Black, horizontalFadeWidth, 0.72f * MathHelper.Clamp(intensityScale, 0f, 1.25f));
            float verticalFadeWidth = MathF.Min(MathHelper.Clamp(contentRect.Height * 0.22f, 10f, 30f), contentRect.Height * 0.34f);
            UIEdgeFadeEffect.DrawVertical(sb, contentRect, Color.Black, verticalFadeWidth, 0.62f * MathHelper.Clamp(intensityScale, 0f, 1.25f));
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
            return MathHelper.Lerp(n0, n1, UIEasing.SmoothStep(f));
        }

        private static float StarFlicker01(float time, int i, float layer)
        {
            float freq = MathHelper.Lerp(1.1f, 2.9f, layer);
            float phase = Hash01(6000f + i * 9.31f) * MathHelper.TwoPi;

            float baseWave = 0.5f + 0.5f * MathF.Sin(time * freq + phase);
            float noise = Noise1D01(time * (0.45f + 0.70f * layer) + i * 0.17f, 8000 + i * 13);

            float burst = UIEasing.SmoothStep(MathHelper.Clamp((noise - 0.55f) / 0.35f, 0f, 1f));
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
    }
}
