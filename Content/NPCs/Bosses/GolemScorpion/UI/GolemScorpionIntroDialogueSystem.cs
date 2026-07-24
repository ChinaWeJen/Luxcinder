using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion.UI;

internal sealed class GolemScorpionIntroDialogueSystem : ModSystem
{
    private sealed class Popup
    {
        public int NpcWhoAmI;
        public int NpcType;

        public float WorldX;
        public float WorldY;

        public string FullText = string.Empty;
        public int DisplayedChars;
        public float TypewriterRemainder;

        public int AgeTicks;
        public int HoldTicks;
        public int FadeOutTicks;

        public int SoundCooldownTicks;

        public float TextScale = 1f;
        public float TremblePixels = 0f;
    }

    private static Popup _active;
    private static readonly Queue<Popup> _queue = new();

    private const string FrameTexturePath = "Luxcinder/Content/NPCs/Bosses/GolemScorpion/Dialogue/DialogueBar";
    private const string AvatarTexturePath = "Luxcinder/Content/NPCs/Bosses/GolemScorpion/Dialogue/DialogueBarAvatar";

    private static Asset<Texture2D> _frameAsset;
    private static Asset<Texture2D> _avatarAsset;

    private const int CornerPixels = 10;
    private const float CharsPerSecond = 4.8f;
    private const int HoldAfterDoneTicks = 120;
    private const int FadeInTicks = 14;
    private const int FadeOutTicks = 28;

    // UI-space controls for the complete dialogue group.
    private const float LeftMarginPixels = 24f;
    private const float BottomMarginPixels = 72f;
    private const float DialogueScale = 0.75f;

    // 位置使用 UI 坐标；修改 LeftMarginPixels 和 BottomMarginPixels 即可调整落点。
    // 头像位置微调（相对头像默认锚点）。
    private const int AvatarOffsetX = -14; // 左(-)右(+)
    private const int AvatarOffsetY = -100; // 上(-)下(+)

    public static void RequestLine(NPC npc, string text, bool interrupt = false, float textScale = 1f, float tremblePixels = 0f)
    {
        if (npc == null || !npc.active)
            return;

        if (Main.dedServ || Main.netMode == NetmodeID.Server)
            return;

        if (string.IsNullOrWhiteSpace(text))
            return;

        if (_active != null &&
            _active.NpcWhoAmI == npc.whoAmI &&
            _active.NpcType == npc.type &&
            _active.FullText == text)
        {
            return;
        }

        if (_queue.Count > 0)
        {
            Popup last = _queue.Last();
            if (last.NpcWhoAmI == npc.whoAmI && last.NpcType == npc.type && last.FullText == text)
                return;
        }

        textScale = MathHelper.Clamp(textScale, 0.85f, 1.6f);
        tremblePixels = MathHelper.Clamp(tremblePixels, 0f, 8f);

        Popup popup = new Popup
        {
            NpcWhoAmI = npc.whoAmI,
            NpcType = npc.type,
            WorldX = npc.Center.X,
            WorldY = npc.Center.Y,
            FullText = text,
            DisplayedChars = 0,
            TypewriterRemainder = 0f,
            AgeTicks = 0,
            HoldTicks = 0,
            FadeOutTicks = 0,
            SoundCooldownTicks = 0,
            TextScale = textScale,
            TremblePixels = tremblePixels,
        };

        if (interrupt)
        {
            _queue.Clear();
            _active = popup;
            return;
        }

        if (_active == null)
        {
            _active = popup;
            return;
        }

        if (_queue.Count >= 6)
            return;

        _queue.Enqueue(popup);
    }

    public static void RequestIntro(NPC npc)
    {
        const string key = "Mods.Luxcinder.Bosses.GolemScorpion.IntroLine";
        bool isZh = Language.ActiveCulture.Name.StartsWith("zh");
        string line = Language.GetTextValue(key);
        if (string.IsNullOrWhiteSpace(line) || string.Equals(line, key, StringComparison.Ordinal))
            line = isZh ? "你不能这么做……咔咔……你得离开这里。" : "You cannot do that... krrk... you must leave this place.";
        RequestLine(npc, line);
    }

    public override void Unload()
    {
        _active = null;
        _queue.Clear();
        _frameAsset = null;
        _avatarAsset = null;
    }

    public override void Load()
    {
        if (Main.dedServ)
            return;

        _frameAsset = ModContent.Request<Texture2D>(FrameTexturePath, AssetRequestMode.ImmediateLoad);
        _avatarAsset = ModContent.Request<Texture2D>(AvatarTexturePath, AssetRequestMode.ImmediateLoad);
    }

    public override void PostUpdateNPCs()
    {
        if (_active == null)
            return;

        NPC npc = ResolveNpc(_active);
        if (npc != null && npc.active)
        {
            _active.WorldX = npc.Center.X;
            _active.WorldY = npc.Center.Y;
        }

        _active.AgeTicks++;

        if (_active.DisplayedChars < _active.FullText.Length)
        {
            _active.TypewriterRemainder += CharsPerSecond / 60f;
            int before = _active.DisplayedChars;
            while (_active.TypewriterRemainder >= 1f && _active.DisplayedChars < _active.FullText.Length)
            {
                _active.TypewriterRemainder -= 1f;
                _active.DisplayedChars++;
            }

            if (_active.SoundCooldownTicks > 0)
                _active.SoundCooldownTicks--;

            if (_active.DisplayedChars > before && _active.SoundCooldownTicks <= 0)
            {
                _active.SoundCooldownTicks = 4;
                PlayStoneTypewriterSound();
            }

            return;
        }

        if (_active.HoldTicks < HoldAfterDoneTicks)
        {
            _active.HoldTicks++;
            return;
        }

        _active.FadeOutTicks++;
        if (_active.FadeOutTicks >= FadeOutTicks)
        {
            _active = null;
            if (_queue.Count > 0)
                _active = _queue.Dequeue();
        }
    }

    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        if (_active == null)
            return;

        float alpha = ComputeAlpha(_active);
        if (alpha <= 0.001f)
            return;

        Texture2D frame = (_frameAsset ??= ModContent.Request<Texture2D>(FrameTexturePath, AssetRequestMode.ImmediateLoad)).Value;
        Texture2D avatar = (_avatarAsset ??= ModContent.Request<Texture2D>(AvatarTexturePath, AssetRequestMode.ImmediateLoad)).Value;

        float uiScale = Math.Max(0.5f, Main.UIScale);
        Vector2 uiScreen = new Vector2(Main.screenWidth, Main.screenHeight) / uiScale;

        int w = (int)MathF.Round(520f * DialogueScale);
        int h = (int)MathF.Round(112f * DialogueScale);
        int x = (int)MathF.Round(LeftMarginPixels);
        int y = (int)MathF.Round(uiScreen.Y - BottomMarginPixels - h);
        x = (int)MathHelper.Clamp(x, 12, uiScreen.X - w - 12);
        y = (int)MathHelper.Clamp(y, 12, uiScreen.Y - h - 12);
        Rectangle dest = new(x, y, w, h);

        DrawNineSlice(
            spriteBatch,
            frame,
            dest,
            CornerPixels,
            Math.Max(1, (int)MathF.Round(CornerPixels * DialogueScale)),
            new Color(255, 255, 255, (byte)(255 * alpha)));

        Vector2 avatarPos = new(
            dest.X + (14 + AvatarOffsetX) * DialogueScale,
            dest.Y + (12 + AvatarOffsetY) * DialogueScale);
        spriteBatch.Draw(avatar, avatarPos, null, Color.White * alpha, 0f, Vector2.Zero, DialogueScale, SpriteEffects.None, 0f);

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        string drawText = _active.FullText;
        if (_active.DisplayedChars >= 0 && _active.DisplayedChars < drawText.Length)
            drawText = drawText.Substring(0, _active.DisplayedChars);

        Vector2 textPos = new(dest.X + 76 * DialogueScale, dest.Y + 26 * DialogueScale);
        float textScale = MathHelper.Clamp(_active.TextScale, 0.85f, 1.6f) * DialogueScale;
        float maxWidth = (dest.Width - 92 * DialogueScale) / textScale;

        Vector2 tremble = Vector2.Zero;
        if (_active.TremblePixels > 0.01f)
        {
            float phase = _active.AgeTicks * 0.65f + _active.DisplayedChars * 0.25f + _active.NpcWhoAmI * 1.73f;
            tremble = new Vector2((float)Math.Sin(phase * 4.6f) + 0.35f * (float)Math.Sin(phase * 9.4f), (float)Math.Cos(phase * 3.9f) + 0.30f * (float)Math.Cos(phase * 8.1f));
            tremble *= (_active.TremblePixels * alpha);
        }

        textPos += tremble;
        string wrapped = font.CreateWrappedText(drawText, maxWidth);

        Color textColor = new Color(214, 214, 214) * alpha;
        Color shadow = new Color(0, 0, 0, (byte)(200 * alpha));

        TextSnippet[] snippets = ChatManager.ParseMessage(wrapped, textColor).ToArray();
        ChatManager.ConvertNormalSnippets(snippets);

        Vector2 scale = Vector2.One * textScale;
        ChatManager.DrawColorCodedStringShadow(
            spriteBatch,
            font,
            snippets,
            textPos,
            shadow,
            0f,
            Vector2.Zero,
            scale,
            -1f,
            1.5f);

        ChatManager.DrawColorCodedString(
            spriteBatch,
            font,
            snippets,
            textPos,
            textColor,
            0f,
            Vector2.Zero,
            scale,
            out _,
            -1f);
    }

    private static float ComputeAlpha(Popup popup)
    {
        float aIn = MathHelper.Clamp(popup.AgeTicks / (float)Math.Max(1, FadeInTicks), 0f, 1f);
        float fadeIn = SmootherStep01(aIn);

        if (popup.FadeOutTicks <= 0)
            return fadeIn;

        float aOut = MathHelper.Clamp(popup.FadeOutTicks / (float)Math.Max(1, FadeOutTicks), 0f, 1f);
        float fadeOut = 1f - SmootherStep01(aOut);
        return fadeIn * fadeOut;
    }

    private static float SmootherStep01(float x)
    {
        x = MathHelper.Clamp(x, 0f, 1f);
        return x * x * x * (x * (x * 6f - 15f) + 10f);
    }

    private static void PlayStoneTypewriterSound()
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        // 清脆一点：用更“敲击感”的音色 + 略高的 Pitch
        float pitch = 0.15f + Main.rand.NextFloat(-0.08f, 0.08f);
        float volume = 0.30f + Main.rand.NextFloat(-0.04f, 0.03f);
        SoundEngine.PlaySound(SoundID.Tink with { Volume = volume, Pitch = pitch });
    }

    private static NPC ResolveNpc(Popup popup)
    {
        if ((uint)popup.NpcWhoAmI < (uint)Main.maxNPCs)
        {
            NPC n = Main.npc[popup.NpcWhoAmI];
            if (n != null && n.active && n.type == popup.NpcType)
                return n;
        }
        return null;
    }

    private static void DrawNineSlice(SpriteBatch sb, Texture2D tex, Rectangle dest, int sourceCorner, int destinationCorner, Color color)
    {
        if (tex == null || dest.Width <= 0 || dest.Height <= 0)
            return;

        int w = tex.Width;
        int h = tex.Height;

        int maxCorner = Math.Min(w / 2, h / 2);
        if (maxCorner <= 0)
        {
            // 资源缺失/未加载时 tML 可能返回 1x1 的占位贴图；九宫格在这种情况下无法成立，直接拉伸绘制即可。
            sb.Draw(tex, dest, color);
            return;
        }

        int c = Math.Clamp(sourceCorner, 1, maxCorner);
        int dc = Math.Clamp(destinationCorner, 1, Math.Min(dest.Width, dest.Height) / 2);
        int midW = w - c * 2;
        int midH = h - c * 2;

        int dw = Math.Max(2 * c + 1, dest.Width);
        int dh = Math.Max(2 * c + 1, dest.Height);
        Rectangle d = new(dest.X, dest.Y, dw, dh);

        Rectangle srcTL = new(0, 0, c, c);
        Rectangle srcTR = new(w - c, 0, c, c);
        Rectangle srcBL = new(0, h - c, c, c);
        Rectangle srcBR = new(w - c, h - c, c, c);

        Rectangle srcT = new(c, 0, midW, c);
        Rectangle srcB = new(c, h - c, midW, c);
        Rectangle srcL = new(0, c, c, midH);
        Rectangle srcR = new(w - c, c, c, midH);
        Rectangle srcC = new(c, c, midW, midH);

        Rectangle dstTL = new(d.X, d.Y, dc, dc);
        Rectangle dstTR = new(d.Right - dc, d.Y, dc, dc);
        Rectangle dstBL = new(d.X, d.Bottom - dc, dc, dc);
        Rectangle dstBR = new(d.Right - dc, d.Bottom - dc, dc, dc);

        Rectangle dstT = new(d.X + dc, d.Y, d.Width - 2 * dc, dc);
        Rectangle dstB = new(d.X + dc, d.Bottom - dc, d.Width - 2 * dc, dc);
        Rectangle dstL = new(d.X, d.Y + dc, dc, d.Height - 2 * dc);
        Rectangle dstR = new(d.Right - dc, d.Y + dc, dc, d.Height - 2 * dc);
        Rectangle dstC = new(d.X + dc, d.Y + dc, d.Width - 2 * dc, d.Height - 2 * dc);

        sb.Draw(tex, dstTL, srcTL, color);
        sb.Draw(tex, dstTR, srcTR, color);
        sb.Draw(tex, dstBL, srcBL, color);
        sb.Draw(tex, dstBR, srcBR, color);

        sb.Draw(tex, dstT, srcT, color);
        sb.Draw(tex, dstB, srcB, color);
        sb.Draw(tex, dstL, srcL, color);
        sb.Draw(tex, dstR, srcR, color);

        sb.Draw(tex, dstC, srcC, color);
    }
}
