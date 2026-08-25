#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace Luxcinder.Functions.NPCChat2.UI;

/// <summary>
/// 玩家选项发言的“头顶字幕”：点击对话选项时，在玩家头顶弹出文本并柔和淡入淡出。
/// </summary>
internal sealed class PlayerOptionSpeechPopupSystem : ModSystem
{
    private sealed class Popup
    {
        public int WhoAmI;
        public string Text = string.Empty;
        public string WrappedText = string.Empty;
        public int AgeTicks;
        public int TotalTicks;

        public float BaseScale;
        public float MaxWidth;
    }

    // 单例：同一时间只显示一条，避免刷屏遮挡画面。
    private static Popup? _active;

    // 参数：偏“柔和”，且能读完一行短句。
    private const float FadeInSeconds = 0.16f;
    private const float HoldSeconds = 1.90f;
    private const float FadeOutSeconds = 0.52f;

    private const float BaseScale = 1.0f;
    private const float MaxWidthPixels = 320f; // UI 像素宽度（会自动换行）

    // 文本位置：离玩家头顶更近一些（更“低”）
    private const float HeadOffsetWorldPixels = 28f;

    public static void Show(Player player, string text)
    {
        if (player == null || !player.active)
            return;

        text = NormalizeOptionText(text);
        if (string.IsNullOrWhiteSpace(text))
            return;

        int totalTicks = SecondsToTicks(FadeInSeconds + HoldSeconds + FadeOutSeconds);

        _active = new Popup
        {
            WhoAmI = player.whoAmI,
            Text = text,
            WrappedText = Wrap(text, MaxWidthPixels, BaseScale),
            AgeTicks = 0,
            TotalTicks = totalTicks,
            BaseScale = BaseScale,
            MaxWidth = MaxWidthPixels
        };
    }

    public override void PostUpdatePlayers()
    {
        if (_active == null)
            return;

        _active.AgeTicks++;
        if (_active.AgeTicks >= _active.TotalTicks)
            _active = null;
    }

    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        if (_active == null)
            return;

        if (_active.WhoAmI < 0 || _active.WhoAmI >= Main.maxPlayers)
            return;

        Player player = Main.player[_active.WhoAmI];
        if (player == null || !player.active)
            return;

        float t = _active.AgeTicks / 60f;
        float alpha = ComputeAlpha(t, FadeInSeconds, HoldSeconds, FadeOutSeconds);
        if (alpha <= 0.001f)
            return;

        // “蹦一下”：前 0.18s 做一个轻微弹跳 + 轻微放大，之后缓慢上浮一点点。
        float popT = MathF.Min(1f, t / 0.18f);
        float pop01 = SmootherStep01(popT);
        float bounceY = -MathF.Sin(pop01 * MathF.PI) * 8f;
        float driftY = -4f * (t / MathF.Max(0.001f, FadeInSeconds + HoldSeconds + FadeOutSeconds));
        float scale = _active.BaseScale * (1f + 0.06f * MathF.Sin(pop01 * MathF.PI));

        Vector2 worldPos = player.Top + new Vector2(0f, -HeadOffsetWorldPixels);
        Vector2 uiPos = WorldToUi(worldPos);
        uiPos += new Vector2(0f, 2f + bounceY + driftY);

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        string drawText = _active.WrappedText;
        Vector2 size = ChatManager.GetStringSize(font, drawText, Vector2.One) * scale;

        // 基于文本尺寸做“居中 + 贴头顶向上”
        Vector2 pos = uiPos - new Vector2(size.X * 0.5f, size.Y);

        var color = Color.White * alpha;
        var shadow = new Color(0, 0, 0, (byte)(200 * alpha));

        TextSnippet[] snippets = ChatManager.ParseMessage(drawText, color).ToArray();
        ChatManager.ConvertNormalSnippets(snippets);

        ChatManager.DrawColorCodedStringShadow(
            spriteBatch,
            font,
            snippets,
            pos,
            shadow,
            0f,
            Vector2.Zero,
            new Vector2(scale),
            -1f,
            1.5f);

        ChatManager.DrawColorCodedString(
            spriteBatch,
            font,
            snippets,
            pos,
            color,
            0f,
            Vector2.Zero,
            new Vector2(scale),
            out _,
            -1f);
    }

    private static Vector2 WorldToUi(Vector2 worldPos)
    {
        Vector2 screen = worldPos - Main.screenPosition;
        Vector2 zoomed = Vector2.Transform(screen, Main.GameViewMatrix.ZoomMatrix);
        return Vector2.Transform(zoomed, Matrix.Invert(Main.UIScaleMatrix));
    }

    private static float ComputeAlpha(float t, float fadeIn, float hold, float fadeOut)
    {
        if (t < 0f)
            return 0f;

        if (fadeIn > 0f && t < fadeIn)
            return SmootherStep01(t / fadeIn);

        float endHold = fadeIn + hold;
        if (t <= endHold)
            return 1f;

        float end = endHold + fadeOut;
        if (fadeOut > 0f && t < end)
            return 1f - SmootherStep01((t - endHold) / fadeOut);

        return 0f;
    }

    private static float SmootherStep01(float x)
    {
        x = MathHelper.Clamp(x, 0f, 1f);
        return x * x * x * (x * (x * 6f - 15f) + 10f);
    }

    private static int SecondsToTicks(float seconds)
        => (int)MathF.Ceiling(MathF.Max(0f, seconds) * 60f);

    private static string Wrap(string text, float maxWidthPixels, float scale)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float width = MathF.Max(1f, maxWidthPixels / MathF.Max(0.01f, scale));
        return font.CreateWrappedText(text, width);
    }

    private static string NormalizeOptionText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        text = text.Trim();

        // 去掉常见选项前缀：A./B.、A、B、A:、A：等（更像“玩家说的话”，而不是“菜单项”）。
        if (text.Length >= 2 && char.IsLetterOrDigit(text[0]))
        {
            char sep = text[1];
            if (sep == '.' || sep == '．' || sep == '、' || sep == ':' || sep == '：')
            {
                int i = 2;
                while (i < text.Length && char.IsWhiteSpace(text[i]))
                    i++;
                text = text[i..];
            }
        }

        return text.Trim();
    }
}
