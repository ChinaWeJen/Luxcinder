using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Engine.Systems.IntroAnimation
{
    /// <summary>
    /// 入场动画使用示例和扩展方法
    /// </summary>
    public static class IntroAnimationExample
    {
        /// <summary>
        /// 手动触发入场动画（用于测试或特殊情况）
        /// </summary>
        public static void TriggerIntroAnimation()
        {
            var animSystem = ModContent.GetInstance<IntroAnimationSystem>();
            if (animSystem != null && !animSystem.IsAnimationPlaying)
            {
                // 重置状态以允许重新播放
                var field = typeof(IntroAnimationSystem).GetField("_hasPlayedIntroThisSession", 
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                field?.SetValue(animSystem, false);
                
                Main.NewText("手动触发入场动画", Color.Yellow);
            }
        }

        /// <summary>
        /// 检查动画是否正在播放
        /// </summary>
        public static bool IsAnimationActive()
        {
            var animSystem = ModContent.GetInstance<IntroAnimationSystem>();
            return animSystem?.IsAnimationPlaying ?? false;
        }

        /// <summary>
        /// 获取当前动画进度
        /// </summary>
        public static float GetCurrentProgress()
        {
            var animSystem = ModContent.GetInstance<IntroAnimationSystem>();
            return animSystem?.GetAnimationProgress() ?? 0f;
        }

        /// <summary>
        /// 创建自定义动画配置
        /// </summary>
        public static IntroAnimationConfig CreateCustomConfig()
        {
            var config = new IntroAnimationConfig();
            
            // 示例：创建一个快速动画配置
            config.AnimationDuration = 3f; // 3秒
            config.WelcomeText = "自定义欢迎文本";
            config.SubtitleText = "自定义副标题";
            config.TextColor = Color.Cyan;
            config.ShowParticleEffects = true;
            config.EnableLogoRotation = true;
            config.BackgroundOpacity = 0.9f;
            
            return config;
        }

        /// <summary>
        /// 应用预设配置
        /// </summary>
        public static void ApplyPresetConfig(PresetType preset)
        {
            var config = ModContent.GetInstance<IntroAnimationConfig>();
            if (config == null) return;

            switch (preset)
            {
                case PresetType.Minimal:
                    config.AnimationDuration = 2f;
                    config.ShowParticleEffects = false;
                    config.EnableLogoRotation = false;
                    config.BackgroundOpacity = 0.5f;
                    config.WelcomeText = "Luxcinder";
                    config.SubtitleText = "";
                    break;

                case PresetType.Cinematic:
                    config.AnimationDuration = 8f;
                    config.ShowParticleEffects = true;
                    config.EnableLogoRotation = true;
                    config.BackgroundOpacity = 1f;
                    config.WelcomeText = "欢迎来到 Luxcinder 的奇幻世界";
                    config.SubtitleText = "准备开始你的冒险之旅...";
                    config.TextColor = Color.Gold;
                    break;

                case PresetType.Gaming:
                    config.AnimationDuration = 4f;
                    config.ShowParticleEffects = true;
                    config.EnableLogoRotation = true;
                    config.BackgroundOpacity = 0.8f;
                    config.WelcomeText = "LUXCINDER";
                    config.SubtitleText = "LOADING GAME...";
                    config.TextColor = Color.LimeGreen;
                    break;

                case PresetType.Elegant:
                    config.AnimationDuration = 6f;
                    config.ShowParticleEffects = false;
                    config.EnableLogoRotation = false;
                    config.BackgroundOpacity = 0.7f;
                    config.WelcomeText = "Luxcinder";
                    config.SubtitleText = "A Terraria Modification";
                    config.TextColor = Color.Silver;
                    break;
            }
        }

        /// <summary>
        /// 动画事件处理示例
        /// </summary>
        public static void SetupAnimationEvents()
        {
            // 注意：这只是示例代码，实际实现需要在IntroAnimationSystem中添加事件
            /*
            var animSystem = ModContent.GetInstance<IntroAnimationSystem>();
            
            animSystem.OnAnimationStart += () =>
            {
                Main.NewText("动画开始！", Color.Green);
            };
            
            animSystem.OnAnimationEnd += () =>
            {
                Main.NewText("动画结束！", Color.Red);
            };
            
            animSystem.OnAnimationProgress += (progress) =>
            {
                if (progress >= 0.5f && progress < 0.51f) // 大约在中点时
                {
                    Main.NewText("动画进行到一半了！", Color.Yellow);
                }
            };
            */
        }
    }

    /// <summary>
    /// 预设配置类型
    /// </summary>
    public enum PresetType
    {
        /// <summary>
        /// 最小化 - 简单快速的动画
        /// </summary>
        Minimal,
        
        /// <summary>
        /// 电影级 - 完整的视觉体验
        /// </summary>
        Cinematic,
        
        /// <summary>
        /// 游戏风格 - 现代游戏启动风格
        /// </summary>
        Gaming,
        
        /// <summary>
        /// 优雅 - 简洁优雅的风格
        /// </summary>
        Elegant
    }
}
