using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Threading;
using System.Threading.Tasks;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Page
{
    public class StorPage : ModSystem
    {
        private Texture2D _wallpaper;
        private bool _isLoaded;
        private volatile bool _isDisposing = false;
        private bool _hasShown = false; // 是否已显示标志
        private float _fadeAlpha = 1f;
        private int _displayTimer = 0;
        private const int FadeDelay = 108; // 1.8秒（60帧/秒）总时长

        public override void OnWorldLoad()
        {
            if (!_hasShown && _isLoaded)
            {
                _displayTimer = 0;
                _hasShown = true;
                _fadeAlpha = 0f; // 强制从透明开始
            }
        }

        public override void Load()
        {
            Task.Run(() => {
                try {
                    _wallpaper = ModContent.Request<Texture2D>("Luxcinder/Content/Page/StorPage01", ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
                    _isLoaded = true;
                } catch (Exception ex) {
                    Mod.Logger.Error("壁纸加载失败", ex);
                }
            });
        }

        public override void Unload()
        {
            if (_isDisposing) return;
            _isDisposing = true;

            try
            {
                if (Main.dedServ || _wallpaper == null || _wallpaper.IsDisposed)
                    return;

                void DisposeAction()
                {
                    try
                    {
                        _wallpaper?.Dispose();
                    }
                    finally
                    {
                        _wallpaper = null;
                        _isLoaded = false;
                        _isDisposing = false;
                        _hasShown = false; // 重置显示状态
                    }
                }

                if (Thread.CurrentThread.ManagedThreadId == 1)
                {
                    DisposeAction();
                }
                else
                {
                    Main.QueueMainThreadAction(DisposeAction);
                }
            }
            catch (Exception ex)
            {
                Mod.Logger.Error("壁纸资源释放异常", ex);
                _isDisposing = false;
            }
        }

        public override void PostDrawInterface(SpriteBatch spriteBatch)
        {
            if (!_isLoaded || _wallpaper == null || _wallpaper.IsDisposed || !_hasShown)
                return;

            // 自适应全屏绘制
            var screenRect = new Rectangle(0, 0, Main.screenWidth, Main.screenHeight);
            spriteBatch.Draw(
                _wallpaper,
                screenRect,
                null,
                Color.White * _fadeAlpha,
                0f,
                Vector2.Zero,
                SpriteEffects.None,
                0f);

            // 计时器控制（仅当壁纸可见时递增）
            if (!Main.gameMenu && _hasShown && _displayTimer < FadeDelay)
                _displayTimer++;
            else if (_displayTimer >= FadeDelay)
                _displayTimer = FadeDelay; // 防止溢出

            // 平滑动画控制
            if (_displayTimer < 18) // 前0.3秒渐显
            {
                _fadeAlpha = MathHelper.SmoothStep(0f, 1f, _displayTimer / 18f);
            }
            else if (_displayTimer >= 90) // 1.5秒后开始渐隐
            {
                _fadeAlpha = MathHelper.SmoothStep(1f, 0f, (_displayTimer - 90) / 18f);
            }
            else // 1.2秒完整显示 (18-90帧)
            {
                _fadeAlpha = 1f;
            }
        }
    }
}