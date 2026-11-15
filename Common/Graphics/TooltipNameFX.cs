using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace Luxcinder.Common.Graphics
{
    /// <summary>
    /// Mission 物品名字特效公共管线（从 FrozenRarity/SourceSpiritRarity 的复制品收敛而来，
    /// 不再挂在某个稀有度名下——"Frozen/Gold"只是各家配色，画法是同一套）。
    /// 用法：物品在 PreDrawTooltipLine 里自管批体操；描边/字面必须 Immediate → Apply → 画
    /// （Deferred + Begin 传 effect 未验证有效，禁用）。
    /// </summary>
    public static class TooltipNameFX
    {
        /// <summary>8 方向偏移拷贝描边（DrawColorCodedString × 8）。</summary>
        public static void DrawNeonOutline(SpriteBatch sb, DrawableTooltipLine line, Vector2 pos, Color color, float radius)
        {
            for (int k = 0; k < 8; k++)
            {
                float ang = k * MathHelper.PiOver4;
                Vector2 off = new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * radius;
                ChatManager.DrawColorCodedString(sb, line.Font, line.Text, pos + off, color, line.Rotation, Vector2.Zero, Vector2.One, -1);
            }
        }

        /// <summary>字面：不传色 = 白（vanilla 习惯）；职业联动色由调用方算好传入。</summary>
        public static void DrawFace(SpriteBatch sb, DrawableTooltipLine line, Vector2 pos, Color? color = null)
        {
            ChatManager.DrawColorCodedString(sb, line.Font, line.Text, pos, color ?? Color.White, line.Rotation, Vector2.Zero, Vector2.One, -1);
        }

        /// <summary>
        /// 真实着墨框的竖直范围（语言无关）。返回 (Top, Height)：Top = 相对 <paramref name="pos"/>.Y 的
        /// 字墨上沿，Height = 字墨高度。
        /// <para>
        /// 为什么不能用 <see cref="DynamicSpriteFont.MeasureString"/> 的 Y：它的值 =
        /// <c>max(LineSpacing, 最高字形 Padding.Height)</c>，而 CJK 字体的 LineSpacing 远大于字高
        /// （实测：20px 字墨 ↔ 测量高度约 50px），且 DrawString 把字形画在 <c>Padding.Y</c> 处。
        /// 拿测量高度居中，特效就会被压到字下面；换语言（英文/日文/俄文）字体不同、偏移量也不同，
        /// 所以固定像素补偿是错的，必须按字形 Padding 求真实着墨范围。
        /// </para>
        /// </summary>
        public static (float Top, float Height) GetInkVerticalBounds(DynamicSpriteFont font, string text)
        {
            Rectangle ink = GetInkBounds(font, text);
            if (ink.Width <= 0 || ink.Height <= 0)
                return (0f, font?.LineSpacing ?? 0f);
            return (ink.Top, ink.Height);
        }

        /// <summary>
        /// 渲染探针兜底：字体贴图是 DXT 压缩时 <see cref="Texture2D.GetData(int, Rectangle?, Color[], int, int)"/> 会被 FNA 拒绝
        /// （"GetData with compressed textures unsupported!"），此时把整串字画进一张 RenderTarget（RT 永远是未压缩 Color）
        /// 再回读 alpha 求着墨框。结果与 <see cref="GetInkBounds"/> 共用缓存，只做一次。
        /// <para>
        /// <b>不要在绘制阶段直接调</b>（会闪一帧黑屏：SetRenderTarget 会把 Viewport 改成 RT 尺寸）——
        /// 走 <see cref="RequestInkBounds"/> 排队，由 <see cref="TooltipInkProbeSystem"/> 在 Update 里统一跑。
        /// </para>
        /// <para>调用前必须已 <c>SpriteBatch.End()</c>（本方法自己 Begin/End，并负责还原渲染目标 / Viewport / 裁剪区）。</para>
        /// </summary>
        public static Rectangle ProbeInkBounds(SpriteBatch sb, DynamicSpriteFont font, string text)
        {
            if (font is null || string.IsNullOrEmpty(text) || sb is null)
                return Rectangle.Empty;

            if (_textInkCache.TryGetValue((font, text), out Rectangle cached) && cached.Width > 0)
                return cached;

            const int Pad = 6;

            GraphicsDevice gd = Main.instance.GraphicsDevice;
            RenderTargetBinding[] previous = gd.GetRenderTargets();
            Viewport previousViewport = gd.Viewport;
            Rectangle previousScissor = gd.ScissorRectangle;
            bool batchOpen = false;

            try
            {
                var size = font.MeasureString(text);
                int w = Math.Max(8, (int)MathF.Ceiling(size.X) + Pad * 2);
                int h = Math.Max(8, (int)MathF.Ceiling(size.Y) + Pad * 2);

                using RenderTarget2D rt = new(gd, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);

                gd.SetRenderTarget(rt);
                gd.Clear(Color.Transparent);

                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
                batchOpen = true;
                ChatManager.DrawColorCodedString(sb, font, text, new Vector2(Pad, Pad), Color.White, 0f, Vector2.Zero, Vector2.One, -1);
                sb.End();
                batchOpen = false;

                var pixels = new Color[w * h];
                rt.GetData(pixels);

                int l = int.MaxValue, t = int.MaxValue, r = int.MinValue, b = int.MinValue;
                for (int y = 0; y < h; y++)
                {
                    int row = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        if (pixels[row + x].A <= 8)
                            continue;
                        if (x < l) l = x;
                        if (x > r) r = x;
                        if (y < t) t = y;
                        if (y > b) b = y;
                    }
                }

                if (r >= l && b >= t)
                {
                    Rectangle ink = new(l - Pad, t - Pad, r - l + 1, b - t + 1);
                    _textInkCache[(font, text)] = ink;
                    return ink;
                }
            }
            catch
            {
                // RT 回读也失败：返回 Empty，交给调用方用测量尺寸兜底
            }
            finally
            {
                // 渲染目标 / Viewport / 裁剪区 / 批次必须全部还原：
                // SetRenderTarget 会把 Viewport 重置成 RT 尺寸，漏还原就是"整整一帧黑屏"（本项目实测）
                if (batchOpen)
                {
                    try { sb.End(); } catch { /* 批次已坏就丢 */ }
                }

                if (previous.Length > 0)
                    gd.SetRenderTargets(previous);
                else
                    gd.SetRenderTarget(null);

                gd.Viewport = previousViewport;
                gd.ScissorRectangle = previousScissor;
            }

            return Rectangle.Empty;
        }

        private static readonly HashSet<(DynamicSpriteFont Font, string Text)> _pendingProbes = new();
        private static readonly HashSet<(DynamicSpriteFont Font, string Text)> _failedProbes = new();

        internal static bool HasPendingProbes => _pendingProbes.Count > 0;

        /// <summary>
        /// 工具提示专用的**延迟**探针：命中缓存直接返回；否则排队（本帧返回 <see cref="Rectangle.Empty"/>，
        /// 调用方用 MeasureString 兜一帧），由 <see cref="TooltipInkProbeSystem"/> 在 Update 里做 GPU 回读。
        /// 这样做是为了避免"绘制中途切渲染目标 → 1 帧黑屏"。
        /// </summary>
        public static Rectangle RequestInkBounds(DynamicSpriteFont font, string text)
        {
            if (font is null || string.IsNullOrEmpty(text))
                return Rectangle.Empty;

            if (_textInkCache.TryGetValue((font, text), out Rectangle cached))
                return cached;

            var key = (font, text);
            if (!_failedProbes.Contains(key))
                _pendingProbes.Add(key);

            return Rectangle.Empty;
        }

        /// <summary>把排队的探针全部跑掉。必须在非绘制阶段（SpriteBatch 未开批、GPU 空闲）调用。</summary>
        internal static void RunPendingProbes(SpriteBatch sb)
        {
            if (_pendingProbes.Count == 0 || sb is null)
                return;

            var batch = new List<(DynamicSpriteFont Font, string Text)>(_pendingProbes);
            _pendingProbes.Clear();

            foreach (var (font, text) in batch)
            {
                Rectangle ink = ProbeInkBounds(sb, font, text);
                if (ink.Width <= 0 || ink.Height <= 0)
                    _failedProbes.Add((font, text));   // 探针确实做不了：别每帧重建 RT 死磕
            }
        }

        private static readonly Dictionary<(Texture2D Tex, Rectangle Glyph), Rectangle> _glyphInkCache = new();
        private static readonly Dictionary<(DynamicSpriteFont Font, string Text), Rectangle> _textInkCache = new();

        /// <summary>
        /// 真实着墨框（相对 <c>pos</c> 的矩形，X/Y = 左/上沿偏移，Width/Height = 字墨尺寸），语言无关。
        /// <para>
        /// 为什么不能只用 font.SpriteCharacters[c].Padding：那个矩形是**字形贴图整格**（实测 CJK 字格高 32，
        /// 可见笔画只有 ~18px，其余是透明留白），拿它居中仍会偏。所以这里读字形贴图的 alpha 通道求真实笔画范围，
        /// 再按 DynamicSpriteFont.InternalDraw 的排版规则（padding 偏移 + kerning 推进）拼出整串的着墨框。
        /// 字形级结果按 (贴图, 源矩形) 缓存，只做一次 GPU 回读。
        /// </para>
        /// </summary>
        public static Rectangle GetInkBounds(DynamicSpriteFont font, string text)
        {
            if (font is null || string.IsNullOrEmpty(text))
                return Rectangle.Empty;

            if (_textInkCache.TryGetValue((font, text), out Rectangle cachedText))
                return cachedText;

            int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
            float penX = 0f;
            bool first = true;
            bool anyGlyph = false;

            foreach (char c in text)
            {
                if (c is '\n' or '\r')
                    continue;

                DynamicSpriteFont.SpriteCharacterData data =
                    font.SpriteCharacters is not null && font.SpriteCharacters.TryGetValue(c, out DynamicSpriteFont.SpriteCharacterData found)
                        ? found
                        : font.DefaultCharacterData;

                if (data.Texture is null || data.Glyph.Width <= 0 || data.Glyph.Height <= 0)
                    continue;

                Rectangle glyphInk = GetGlyphInk(data.Texture, data.Glyph);   // 贴图内像素坐标
                if (glyphInk.Width <= 0)
                    continue;                                                 // 压缩贴图读不了：整体交给 RT 探针

                anyGlyph = true;
                Vector3 ker = data.Kerning;

                if (first)
                    penX += MathF.Max(ker.X, 0f);
                else
                    penX += font.CharacterSpacing + ker.X;

                float drawX = penX + data.Padding.X;
                float drawY = data.Padding.Y;

                left = Math.Min(left, (int)MathF.Round(drawX + glyphInk.Left));
                right = Math.Max(right, (int)MathF.Round(drawX + glyphInk.Right));
                top = Math.Min(top, (int)drawY + glyphInk.Top);
                bottom = Math.Max(bottom, (int)drawY + glyphInk.Bottom);

                penX += ker.Y + ker.Z;
                first = false;
            }

            if (!anyGlyph || right <= left || bottom <= top)
                return Rectangle.Empty;

            Rectangle ink = new(left, top, right - left, bottom - top);
            _textInkCache[(font, text)] = ink;
            return ink;
        }

        /// <summary>字形贴图里的真实笔画范围（像素坐标，Bottom/Right 为开区间）；不可读时返回空矩形。</summary>
        private static Rectangle GetGlyphInk(Texture2D texture, Rectangle glyph)
        {
            if (_glyphInkCache.TryGetValue((texture, glyph), out Rectangle cached))
                return cached;

            // 压缩格式（tML 的 .xnb 常用 DXT）：FNA 的 GetData 直接报错，别去撞。
            // SurfaceFormat 在各 FNA 版本里 DXT 变体名字不统一（Dxt1/Dxt1SRgb/Dxt1a…），按前缀判断最稳。
            if (texture.Format.ToString().StartsWith("Dxt", StringComparison.OrdinalIgnoreCase))
                return Rectangle.Empty;

            Rectangle result = new(0, 0, glyph.Width, glyph.Height);

            try
            {
                Color[] pixels = new Color[glyph.Width * glyph.Height];
                texture.GetData(0, glyph, pixels, 0, pixels.Length);

                int l = int.MaxValue, t = int.MaxValue, r = int.MinValue, b = int.MinValue;
                for (int y = 0; y < glyph.Height; y++)
                {
                    int row = y * glyph.Width;
                    for (int x = 0; x < glyph.Width; x++)
                    {
                        if (pixels[row + x].A <= 8)
                            continue;
                        if (x < l) l = x;
                        if (x > r) r = x;
                        if (y < t) t = y;
                        if (y > b) b = y;
                    }
                }

                if (b >= t && r >= l)
                    result = new Rectangle(l, t, r - l + 1, b - t + 1);
            }
            catch
            {
                // 贴图不可回读（极少见）时保留整格
            }

            _glyphInkCache[(texture, glyph)] = result;
            return result;
        }
    }
}
