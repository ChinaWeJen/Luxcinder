using Microsoft.Xna.Framework.Input;
using Terraria.GameContent;
using Terraria.UI;

namespace Luxcinder.Content.Menu
{
    public sealed partial class ModListIconGlowSystem
    {
        // 调试：按住 LeftShift 显示识别框 + 输出一次性日志（默认关闭，避免误触/闪烁）
        private static bool DebugActionButtons = false;

        private static Dictionary<UIElement, long> _debugRectsFrame;
        private static Dictionary<UIElement, DebugRects> _debugRects;
        private static long _lastDebugLogFrame;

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
    }
}
