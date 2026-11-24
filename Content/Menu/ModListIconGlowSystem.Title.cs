using System.Runtime.CompilerServices;
using ReLogic.Graphics;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;

namespace Luxcinder.Content.Menu
{
    public sealed partial class ModListIconGlowSystem
    {
        private static Dictionary<UIText, long> _trackedModNameTexts;
        private static Dictionary<UIText, float> _trackedModNameTextIntensity;

        private static long _lastTrackedCleanupFrame;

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

        private sealed class ReferenceEqualityComparer<T> : IEqualityComparer<T>
            where T : class
        {
            public static readonly ReferenceEqualityComparer<T> Instance = new();

            public bool Equals(T x, T y) => ReferenceEquals(x, y);

            public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }
}
