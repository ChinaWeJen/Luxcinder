using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Luxcinder.Engine.Systems.UI;

namespace Luxcinder.Engine.Systems.IntroAnimation
{
    /// <summary>
    /// 入场动画UI层 - 负责绘制动画效果
    /// </summary>
    public class IntroAnimationUI : LuxcinderUILayer
    {
        private Asset<Texture2D> _logoTexture;
        private Asset<Texture2D> _backgroundTexture;
        private Asset<Texture2D> _particleTexture;

        private float _fadeAlpha = 1.0f;
        private float _logoScale = 0.5f;
        private float _logoRotation = 0f;
        private Vector2 _logoPosition;

        private readonly Color _backgroundColor = new Color(20, 20, 30);
        private IntroAnimationConfig _config => ModContent.GetInstance<IntroAnimationConfig>();

        public override string InterfaceLayerName => "Luxcinder: Intro Animation Layer";

        public override void Initialize()
        {
            // 加载动画资源
            LoadAnimationAssets();

            // 计算Logo位置（屏幕中心）
            _logoPosition = new Vector2(Main.screenWidth / 2f, Main.screenHeight / 2f);
        }

        private void LoadAnimationAssets()
        {
            try
            {
                // 尝试加载自定义Logo，如果没有则使用默认
                string logoPath = "Content/Menu/标题";
                if (ModContent.HasAsset(logoPath))
                {
                    _logoTexture = ModContent.Request<Texture2D>(logoPath);
                }
                else
                {
                    // 使用游戏默认Logo作为备用
                    _logoTexture = Main.Assets.Request<Texture2D>("Images/UI/Logo");
                }

                // 加载背景纹理
                string bgPath = "Content/Menu/Intro";
                if (ModContent.HasAsset(bgPath))
                {
                    _backgroundTexture = ModContent.Request<Texture2D>(bgPath);
                }

                // 加载粒子纹理
                string particlePath = "Content/Menu/粒子";
                if (ModContent.HasAsset(particlePath))
                {
                    _particleTexture = ModContent.Request<Texture2D>(particlePath);
                }
            }
            catch (System.Exception ex)
            {
                Mod.Logger.Error($"加载入场动画资源时出错: {ex.Message}");
            }
        }

        public override void Update(GameTime gameTime)
        {
            if (!IsActive)
                return;

            // 获取动画系统的进度
            var animSystem = ModContent.GetInstance<IntroAnimationSystem>();
            float progress = animSystem.GetAnimationProgress();

            // 更新动画参数
            UpdateAnimationParameters(progress);
        }

        private void UpdateAnimationParameters(float progress)
        {
            // 阶段1: 淡入 (0-0.3)
            if (progress <= 0.3f)
            {
                float fadeProgress = progress / 0.3f;
                _fadeAlpha = fadeProgress;
                _logoScale = 0.5f + fadeProgress * 0.5f; // 从0.5缩放到1.0
            }
            // 阶段2: 保持 (0.3-0.7)
            else if (progress <= 0.7f)
            {
                _fadeAlpha = 1.0f;
                _logoScale = 1.0f;
                if (_config.EnableLogoRotation)
                {
                    _logoRotation += 0.01f; // 轻微旋转
                }
            }
            // 阶段3: 淡出 (0.7-1.0)
            else
            {
                float fadeOutProgress = (progress - 0.7f) / 0.3f;
                _fadeAlpha = 1.0f - fadeOutProgress;
                _logoScale = 1.0f + fadeOutProgress * 0.2f; // 轻微放大
            }
        }

        public override void Draw(SpriteBatch spriteBatch)
        {
            if (!IsActive)
                return;

            // 绘制全屏背景
            DrawBackground(spriteBatch);

            // 绘制Logo
            DrawLogo(spriteBatch);

            // 绘制文本
            DrawText(spriteBatch);

            // 绘制粒子效果
            DrawParticles(spriteBatch);
        }

        private void DrawBackground(SpriteBatch spriteBatch)
        {
            // 绘制纯色背景
            Rectangle screenRect = new Rectangle(0, 0, Main.screenWidth, Main.screenHeight);
            Color bgColor = _backgroundColor * (_fadeAlpha * _config.BackgroundOpacity);

            if (_backgroundTexture?.IsLoaded == true)
            {
                spriteBatch.Draw(_backgroundTexture.Value, screenRect, bgColor);
            }
            else
            {
                // 使用纯色背景作为备用
                Texture2D pixel = Main.Assets.Request<Texture2D>("Images/UI/CharCreation/CategoryPanelHighlight").Value;
                spriteBatch.Draw(pixel, screenRect, bgColor);
            }
        }

        private void DrawLogo(SpriteBatch spriteBatch)
        {
            if (_logoTexture?.IsLoaded != true)
                return;

            Vector2 origin = _logoTexture.Value.Size() * 0.5f;
            Color logoColor = Color.White * _fadeAlpha;

            spriteBatch.Draw(
                _logoTexture.Value,
                _logoPosition,
                null,
                logoColor,
                _logoRotation,
                origin,
                _logoScale,
                SpriteEffects.None,
                0f
            );
        }

        private void DrawText(SpriteBatch spriteBatch)
        {
            string welcomeText = _config.WelcomeText;
            string subText = _config.SubtitleText;

            Vector2 textSize = FontAssets.MouseText.Value.MeasureString(welcomeText);
            Vector2 subTextSize = FontAssets.MouseText.Value.MeasureString(subText);

            Vector2 textPos = new Vector2(
                Main.screenWidth / 2f - textSize.X / 2f,
                _logoPosition.Y + 100f
            );

            Vector2 subTextPos = new Vector2(
                Main.screenWidth / 2f - subTextSize.X / 2f,
                textPos.Y + 30f
            );

            Color textColor = _config.TextColor * _fadeAlpha;

            Utils.DrawBorderString(spriteBatch, welcomeText, textPos, textColor);
            Utils.DrawBorderString(spriteBatch, subText, subTextPos, textColor * 0.8f);
        }

        private void DrawParticles(SpriteBatch spriteBatch)
        {
            if (!_config.ShowParticleEffects || _particleTexture?.IsLoaded != true)
                return;

            // 简单的粒子效果
            for (int i = 0; i < 10; i++)
            {
                float angle = (Main.GameUpdateCount + i * 36) * 0.02f;
                Vector2 particlePos = _logoPosition + new Vector2(
                    (float)System.Math.Cos(angle) * (100 + i * 10),
                    (float)System.Math.Sin(angle) * (100 + i * 10)
                );

                Color particleColor = Color.Gold * (_fadeAlpha * 0.5f);
                float particleScale = 0.3f + (float)System.Math.Sin(angle) * 0.1f;

                spriteBatch.Draw(
                    _particleTexture.Value,
                    particlePos,
                    null,
                    particleColor,
                    angle,
                    _particleTexture.Value.Size() * 0.5f,
                    particleScale,
                    SpriteEffects.None,
                    0f
                );
            }
        }

        public override void OnActivate()
        {
            IsActive = true;
            _fadeAlpha = 0f;
            _logoScale = 0.5f;
            _logoRotation = 0f;
        }

        public override void OnDeactivate()
        {
            IsActive = false;
        }
    }
}
