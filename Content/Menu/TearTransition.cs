using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Terraria;
using Terraria.GameContent;

namespace Luxcinder.Content.Menu
{
    // 通用撕裂过渡（水平中线向两侧裂开）。
    // 设计目标：任意系统在“需要过渡”时调用 Request()，绘制侧调用 Update()+Draw... 消费。
    public static class TearTransition
    {
        public const float DefaultDurationSeconds = 0.43f;

        private const float MaxEdgeJitterPixels = 70f;
        private const int TearBands = 48;
        private const float BandLengthVariancePixels = 320f;

        private static bool _active;
        private static bool _pending;
        private static float _ageSeconds;
        private static float _durationSeconds = DefaultDurationSeconds;

        private static TimeSpan _lastDrawTotalTime;
        private static float _effectTimeSeconds;

        public static bool IsActive => _active;

        // [0, 1]：当前过渡进度；非 active 时恒为 1。
        public static float Progress
        {
            get
            {
                if (!_active)
                    return 1f;

                float t = _durationSeconds > 0f ? MathHelper.Clamp(_ageSeconds / _durationSeconds, 0f, 1f) : 1f;
                // easeOutCubic：更快启动，前几帧肉眼可见
                return 1f - (1f - t) * (1f - t) * (1f - t);
            }
        }

        public static void Request(float? durationSeconds = null, bool restartIfActive = false)
        {
            if (durationSeconds.HasValue && durationSeconds.Value > 0f)
                _durationSeconds = durationSeconds.Value;
            else if (_durationSeconds <= 0f)
                _durationSeconds = DefaultDurationSeconds;

            if (_active && !restartIfActive)
                return;

            _pending = true;
        }

        public static void Reset()
        {
            _active = false;
            _pending = false;
            _ageSeconds = 0f;
            _durationSeconds = DefaultDurationSeconds;
            _lastDrawTotalTime = default;
            _effectTimeSeconds = 0f;
        }

        // 建议在“绘制阶段”每帧调用：推进计时，并在 pending 时开始过渡。
        public static void Update(GameTime gameTime)
        {
            float deltaSeconds = 0f;
            try
            {
                if (_lastDrawTotalTime != default)
                    deltaSeconds = (float)(gameTime.TotalGameTime - _lastDrawTotalTime).TotalSeconds;
                else
                    deltaSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
            }
            catch
            {
                deltaSeconds = 0f;
            }

            _lastDrawTotalTime = gameTime.TotalGameTime;

            if (deltaSeconds < 0f)
                deltaSeconds = 0f;
            if (deltaSeconds > 0.2f)
                deltaSeconds = 0.2f;

            _effectTimeSeconds += deltaSeconds;

            if (_pending)
            {
                _pending = false;
                _active = true;
                _ageSeconds = 0f;
            }

            if (!_active)
                return;

            _ageSeconds += deltaSeconds;
            if (_ageSeconds >= _durationSeconds)
            {
                _ageSeconds = _durationSeconds;
                _active = false;
            }
        }

        public static void DrawTextureReveal(SpriteBatch spriteBatch, Texture2D texture, Rectangle dest, Rectangle screen, Color color)
        {
            float progress = Progress;
            if (progress >= 0.999f)
            {
                spriteBatch.Draw(texture, dest, color);
                return;
            }

            int centerX = screen.Width / 2;
            int revealHalfBase = (int)(screen.Width * 0.5f * progress);
            float jitter = MathHelper.Lerp(MaxEdgeJitterPixels, 0f, progress);

            int bandHeight = Math.Max(1, screen.Height / TearBands);
            float scale = dest.Width / (float)texture.Width;

            for (int band = 0; band < TearBands; band++)
            {
                int y = band * bandHeight;
                int h = (band == TearBands - 1) ? (screen.Height - y) : bandHeight;

                GetBandEdges(band, centerX, revealHalfBase, jitter, progress, out int left, out int right);

                if (right <= left)
                    continue;

                Rectangle clip = new Rectangle(left, y, right - left, h);
                if (!clip.Intersects(dest))
                    continue;

                Rectangle inter = Rectangle.Intersect(clip, dest);

                int srcX = (int)Math.Floor((inter.X - dest.X) / scale);
                int srcY = (int)Math.Floor((inter.Y - dest.Y) / scale);
                int srcW = (int)Math.Ceiling(inter.Width / scale);
                int srcH = (int)Math.Ceiling(inter.Height / scale);

                srcX = Clamp(srcX, 0, texture.Width - 1);
                srcY = Clamp(srcY, 0, texture.Height - 1);
                srcW = Clamp(srcW, 1, texture.Width - srcX);
                srcH = Clamp(srcH, 1, texture.Height - srcY);

                spriteBatch.Draw(texture, inter, new Rectangle(srcX, srcY, srcW, srcH), color);
            }
        }

        // 绘制“隐藏上层图片”的外侧区域：用于退出过渡（中间裂口扩大，逐步露出底层内容）。
        public static void DrawTextureOutsideReveal(SpriteBatch spriteBatch, Texture2D texture, Rectangle dest, Rectangle screen, Color color)
        {
            float progress = Progress;
            if (progress >= 0.999f)
                return;

            int centerX = screen.Width / 2;
            int revealHalfBase = (int)(screen.Width * 0.5f * progress);
            float jitter = MathHelper.Lerp(MaxEdgeJitterPixels, 0f, progress);

            int bandHeight = Math.Max(1, screen.Height / TearBands);
            float scale = dest.Width / (float)texture.Width;

            for (int band = 0; band < TearBands; band++)
            {
                int y = band * bandHeight;
                int h = (band == TearBands - 1) ? (screen.Height - y) : bandHeight;

                GetBandEdges(band, centerX, revealHalfBase, jitter, progress, out int left, out int right);

                // 左侧块
                if (left > 0)
                    DrawTexturePortion(spriteBatch, texture, dest, scale, new Rectangle(0, y, left, h), color);

                // 右侧块
                if (right < screen.Width)
                    DrawTexturePortion(spriteBatch, texture, dest, scale, new Rectangle(right, y, screen.Width - right, h), color);
            }
        }

        // 绘制“揭示底层内容”的遮罩：除撕裂开口外，其余区域覆盖颜色。
        // 用于：从菜单/加载过渡到世界时，让世界从中线向两侧“裂开显现”。
        public static void DrawRevealMask(SpriteBatch spriteBatch, Rectangle screen, Color color)
        {
            float progress = Progress;
            if (progress >= 0.999f)
                return;

            Texture2D pixel = TextureAssets.MagicPixel.Value;

            int centerX = screen.Width / 2;
            int revealHalfBase = (int)(screen.Width * 0.5f * progress);
            float jitter = MathHelper.Lerp(MaxEdgeJitterPixels, 0f, progress);

            int bandHeight = Math.Max(1, screen.Height / TearBands);

            for (int band = 0; band < TearBands; band++)
            {
                int y = band * bandHeight;
                int h = (band == TearBands - 1) ? (screen.Height - y) : bandHeight;

                GetBandEdges(band, centerX, revealHalfBase, jitter, progress, out int left, out int right);

                if (left < 0) left = 0;
                if (right > screen.Width) right = screen.Width;

                if (left > 0)
                    spriteBatch.Draw(pixel, new Rectangle(0, y, left, h), color);
                if (right < screen.Width)
                    spriteBatch.Draw(pixel, new Rectangle(right, y, screen.Width - right, h), color);
            }
        }

        private static void GetBandEdges(int band, int centerX, int revealHalfBase, float jitter, float progress, out int left, out int right)
        {
            float time = _effectTimeSeconds;

            // 让每条“条纹”的长度方差更大：在 revealHalfBase 上叠加一层与 band 相关的长波动，并随 progress 收敛。
            float lenNoise = Noise1D(band * 3.17f + time * 0.9f);
            float lenVar = lenNoise * BandLengthVariancePixels * (1f - progress);
            int revealHalf = revealHalfBase + (int)lenVar;
            if (revealHalf < 0) revealHalf = 0;

            float n1 = Noise1D(band * 12.31f + time * 1.3f);
            float n2 = Noise1D(band * 9.77f + time * 1.1f + 10.0f);

            left = (int)(centerX - revealHalf + n1 * jitter);
            right = (int)(centerX + revealHalf + n2 * jitter);
        }

        private static void DrawTexturePortion(SpriteBatch spriteBatch, Texture2D texture, Rectangle dest, float scale, Rectangle clip, Color color)
        {
            if (!clip.Intersects(dest))
                return;

            Rectangle inter = Rectangle.Intersect(clip, dest);

            int srcX = (int)Math.Floor((inter.X - dest.X) / scale);
            int srcY = (int)Math.Floor((inter.Y - dest.Y) / scale);
            int srcW = (int)Math.Ceiling(inter.Width / scale);
            int srcH = (int)Math.Ceiling(inter.Height / scale);

            srcX = Clamp(srcX, 0, texture.Width - 1);
            srcY = Clamp(srcY, 0, texture.Height - 1);
            srcW = Clamp(srcW, 1, texture.Width - srcX);
            srcH = Clamp(srcH, 1, texture.Height - srcY);

            spriteBatch.Draw(texture, inter, new Rectangle(srcX, srcY, srcW, srcH), color);
        }

        private static float Noise1D(float x)
        {
            float a = (float)Math.Sin(x);
            float b = (float)Math.Sin(x * 0.73f + 1.234f);
            float c = (float)Math.Sin(x * 1.91f + 4.321f);
            return (a + 0.6f * b + 0.4f * c) / 2.0f;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
