using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Generic;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.UI;
using Luxcinder.Engine.Systems.UI;

namespace Luxcinder.Engine.Systems.IntroAnimation
{
    /// <summary>
    /// 入场动画系统 - 管理玩家进入游戏时的动画效果
    /// </summary>
    public class IntroAnimationSystem : ModSystem
    {
        private IntroAnimationUI _introUI;
        private bool _isAnimationActive = false;
        private bool _hasPlayedIntroThisSession = false;
        private int _animationTimer = 0;
        private IntroAnimationConfig _config => ModContent.GetInstance<IntroAnimationConfig>();

        public override void Load()
        {
            // 初始化入场动画UI
            _introUI = new IntroAnimationUI();
        }

        public override void OnWorldLoad()
        {
            // 重置动画状态，准备播放入场动画
            _hasPlayedIntroThisSession = false;
            _isAnimationActive = false;
            _animationTimer = 0;
        }

        public override void PostUpdateEverything()
        {
            // 检查配置是否启用动画
            if (!_config.EnableIntroAnimation)
                return;

            // 检查是否需要播放入场动画
            if (!_hasPlayedIntroThisSession && Main.gameMenu == false && Main.LocalPlayer != null && Main.LocalPlayer.active)
            {
                StartIntroAnimation();
            }

            // 更新动画计时器
            if (_isAnimationActive)
            {
                _animationTimer++;

                // 检查跳过按键
                if (_config.AllowSkip && Main.inputText.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Escape))
                {
                    EndIntroAnimation();
                    return;
                }

                if (_animationTimer >= _config.GetAnimationDurationInTicks())
                {
                    EndIntroAnimation();
                }
            }
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            // 在最顶层添加入场动画层
            if (_isAnimationActive && _introUI != null)
            {
                int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text"));
                if (mouseTextIndex != -1)
                {
                    layers.Insert(mouseTextIndex + 1, new LegacyGameInterfaceLayer(
                        "Luxcinder: Intro Animation",
                        delegate ()
                        {
                            _introUI.Update(Main.gameTimeCache);
                            _introUI.Draw(Main.spriteBatch);
                            return true;
                        },
                        InterfaceScaleType.UI)
                    );
                }
            }
        }

        private void StartIntroAnimation()
        {
            _isAnimationActive = true;
            _hasPlayedIntroThisSession = true;
            _animationTimer = 0;

            // 播放入场音效
            if (_config.PlaySoundEffect)
            {
                var sound = SoundID.Item4 with { Volume = _config.SoundVolume };
                SoundEngine.PlaySound(sound);
            }

            // 激活动画UI
            _introUI?.OnActivate();

            Mod.Logger.Info("Luxcinder入场动画开始播放");
        }

        private void EndIntroAnimation()
        {
            _isAnimationActive = false;

            // 停用动画UI
            _introUI?.OnDeactivate();

            Mod.Logger.Info("Luxcinder入场动画播放完毕");
        }

        public override void Unload()
        {
            _introUI = null;
        }

        /// <summary>
        /// 获取动画进度 (0.0 - 1.0)
        /// </summary>
        public float GetAnimationProgress()
        {
            if (!_isAnimationActive)
                return 0f;
            return (float)_animationTimer / _config.GetAnimationDurationInTicks();
        }

        /// <summary>
        /// 检查动画是否正在播放
        /// </summary>
        public bool IsAnimationPlaying => _isAnimationActive;
    }
}
