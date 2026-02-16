using System;
using System.Reflection;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UISystem.UICore;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace Luxcinder.Functions.UISystem.UINodes;

/// <summary>
/// 绘制玩家外观的小组件（用于联机任务 UI 显示队友外观）。
///
/// 说明：
/// - 由于 tModLoader / Terraria 不同版本的渲染器 API 可能有差异，这里用反射尝试调用“画玩家头部”的方法。
/// - 如果找不到可用方法，会回退为绘制一个带名字首字母的占位块（至少不空白）。
/// </summary>
public class LuxUIPlayerPortrait : LuxUIContainer
{
    public byte WhoAmI { get; private set; }

    /// <summary>
    /// 头像缩放（相对于控件中心点）
    /// </summary>
    public float PortraitScale { get; set; } = 1f;

    private static bool _searched;
    private static MethodInfo _drawHeadMethod;

    public LuxUIPlayerPortrait(byte whoAmI)
    {
        WhoAmI = whoAmI;
        Width.Set(34, 0f);
        Height.Set(34, 0f);
        IgnoresMouseInteraction = true;
    }

    public void SetPlayer(byte whoAmI) => WhoAmI = whoAmI;

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        var dims = GetDimensions();
        var rect = dims.ToRectangle();
        var sb = spriteBatch.WrappedSpriteBatch;

        if (WhoAmI >= Main.maxPlayers)
        {
            DrawFallback(sb, rect, "?", Color.Gray);
            return;
        }

        var player = Main.player[WhoAmI];
        if (player == null || !player.active)
        {
            DrawFallback(sb, rect, "?", Color.DarkSlateGray);
            return;
        }

        if (!_searched)
        {
            _searched = true;
            _drawHeadMethod = FindDrawPlayerHeadMethod();
        }

        Vector2 center = rect.Center.ToVector2();

        if (_drawHeadMethod != null && TryInvokeDrawHead(sb, player, center))
            return;

        // 回退：至少画个颜色块 + 名字首字母
        string initial = string.IsNullOrWhiteSpace(player.name) ? "?" : player.name.Substring(0, 1);
        DrawFallback(sb, rect, initial, player.hairColor);
    }

    private static MethodInfo FindDrawPlayerHeadMethod()
    {
        try
        {
            object renderer = Main.PlayerRenderer;
            if (renderer == null)
                return null;

            // 优先找名字里带 DrawPlayerHead 的方法
            var methods = renderer.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (var m in methods)
            {
                if (!m.Name.Contains("DrawPlayerHead", StringComparison.OrdinalIgnoreCase))
                    continue;

                var ps = m.GetParameters();
                if (ps.Length < 3)
                    continue;

                bool hasSpriteBatch = false, hasPlayer = false, hasVector2 = false;
                for (int i = 0; i < ps.Length; i++)
                {
                    hasSpriteBatch |= ps[i].ParameterType == typeof(SpriteBatch);
                    hasPlayer |= ps[i].ParameterType == typeof(Player);
                    hasVector2 |= ps[i].ParameterType == typeof(Vector2);
                }

                if (hasSpriteBatch && hasPlayer && hasVector2)
                    return m;
            }
        }
        catch
        {
        }

        return null;
    }

    private bool TryInvokeDrawHead(SpriteBatch sb, Player player, Vector2 position)
    {
        try
        {
            object renderer = Main.PlayerRenderer;
            if (renderer == null)
                return false;

            var ps = _drawHeadMethod.GetParameters();
            object[] args = new object[ps.Length];

            int floatIndex = 0;
            int vectorIndex = 0;
            for (int i = 0; i < ps.Length; i++)
            {
                var t = ps[i].ParameterType;
                if (t == typeof(SpriteBatch))
                {
                    args[i] = sb;
                }
                else if (t == typeof(Player))
                {
                    args[i] = player;
                }
                else if (t == typeof(Vector2))
                {
                    args[i] = vectorIndex == 0 ? position : Vector2.Zero;
                    vectorIndex++;
                }
                else if (t == typeof(float))
                {
                    args[i] = floatIndex == 0 ? PortraitScale : 0f;
                    floatIndex++;
                }
                else if (t == typeof(Color))
                {
                    args[i] = Color.White;
                }
                else if (t == typeof(bool))
                {
                    args[i] = false;
                }
                else if (t == typeof(int))
                {
                    args[i] = 0;
                }
                else if (t.IsEnum)
                {
                    args[i] = Activator.CreateInstance(t);
                }
                else
                {
                    args[i] = t.IsValueType ? Activator.CreateInstance(t) : null;
                }
            }

            _drawHeadMethod.Invoke(renderer, args);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void DrawFallback(SpriteBatch sb, Rectangle rect, string text, Color color)
    {
        sb.Draw(TextureAssets.MagicPixel.Value, rect, color * 0.55f);

        if (string.IsNullOrWhiteSpace(text))
            return;

        var font = FontAssets.MouseText.Value;
        Vector2 size = font.MeasureString(text);
        Vector2 pos = rect.Center.ToVector2() - size * 0.5f;
        Terraria.Utils.DrawBorderStringFourWay(sb, font, text, pos.X, pos.Y, Color.White, Color.Black * 0.7f, Vector2.Zero, 0.9f);
    }
}
