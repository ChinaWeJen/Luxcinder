using Terraria.GameContent.UI.Elements;
using Terraria.UI;

namespace Luxcinder.Content.Menu
{
    public sealed partial class ModListIconGlowSystem
    {
        private static Dictionary<UIElement, long> _trackedActionButtons;
        private static Dictionary<UIElement, float> _trackedActionButtonIntensity;
        private static Dictionary<UIElement, ActionButtonKind> _trackedActionButtonKind;
        private static Dictionary<UIElement, bool> _trackedEnableToggleState;

        private enum ActionButtonKind : byte
        {
            EnableToggle = 0,
            Generic = 1,
            Help = 2,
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
    }
}
