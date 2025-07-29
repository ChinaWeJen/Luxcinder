using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace Luxcinder.Engine.Systems.IntroAnimation
{
    /// <summary>
    /// 入场动画配置类 - 允许玩家自定义动画设置
    /// </summary>
    public class IntroAnimationConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ClientSide;

        [Header("动画设置")]

        [Label("启用入场动画")]
        [Tooltip("是否在进入世界时播放入场动画")]
        [DefaultValue(true)]
        public bool EnableIntroAnimation { get; set; }

        [Label("动画持续时间")]
        [Tooltip("入场动画的持续时间（秒）")]
        [Range(1f, 10f)]
        [DefaultValue(5f)]
        [Increment(0.5f)]
        public float AnimationDuration { get; set; }

        [Label("仅首次播放")]
        [Tooltip("是否只在首次进入世界时播放动画")]
        [DefaultValue(false)]
        public bool PlayOnlyOnFirstEntry { get; set; }

        [Header("视觉效果")]

        [Label("显示粒子效果")]
        [Tooltip("是否显示围绕Logo的粒子效果")]
        [DefaultValue(true)]
        public bool ShowParticleEffects { get; set; }

        [Label("Logo旋转效果")]
        [Tooltip("是否启用Logo的轻微旋转效果")]
        [DefaultValue(true)]
        public bool EnableLogoRotation { get; set; }

        [Label("背景透明度")]
        [Tooltip("动画背景的透明度")]
        [Range(0f, 1f)]
        [DefaultValue(0.8f)]
        [Increment(0.1f)]
        public float BackgroundOpacity { get; set; }

        [Header("音效设置")]

        [Label("播放音效")]
        [Tooltip("是否在动画开始时播放音效")]
        [DefaultValue(true)]
        public bool PlaySoundEffect { get; set; }

        [Label("音效音量")]
        [Tooltip("动画音效的音量")]
        [Range(0f, 1f)]
        [DefaultValue(0.5f)]
        [Increment(0.1f)]
        public float SoundVolume { get; set; }

        [Header("文本设置")]

        [Label("欢迎文本")]
        [Tooltip("动画中显示的主要欢迎文本")]
        [DefaultValue("欢迎来到 Luxcinder 的世界")]
        public string WelcomeText { get; set; }

        [Label("副标题文本")]
        [Tooltip("动画中显示的副标题文本")]
        [DefaultValue("正在加载模组内容...")]
        public string SubtitleText { get; set; }

        [Label("文本颜色")]
        [Tooltip("文本的颜色")]
        [DefaultValue(typeof(Microsoft.Xna.Framework.Color), "255, 215, 0, 255")] // Gold
        public Microsoft.Xna.Framework.Color TextColor { get; set; }

        [Header("高级设置")]

        [Label("跳过按键")]
        [Tooltip("按下此键可跳过动画")]
        [DefaultValue("Escape")]
        public string SkipKey { get; set; }

        [Label("允许跳过")]
        [Tooltip("是否允许玩家跳过动画")]
        [DefaultValue(true)]
        public bool AllowSkip { get; set; }

        /// <summary>
        /// 获取动画持续时间（以游戏帧为单位）
        /// </summary>
        public int GetAnimationDurationInTicks()
        {
            return (int)(AnimationDuration * 60f); // 60 FPS
        }

        /// <summary>
        /// 重置为默认设置
        /// </summary>
        public void ResetToDefaults()
        {
            EnableIntroAnimation = true;
            AnimationDuration = 5f;
            PlayOnlyOnFirstEntry = false;
            ShowParticleEffects = true;
            EnableLogoRotation = true;
            BackgroundOpacity = 0.8f;
            PlaySoundEffect = true;
            SoundVolume = 0.5f;
            WelcomeText = "欢迎来到 Luxcinder 的世界";
            SubtitleText = "正在加载模组内容...";
            TextColor = Microsoft.Xna.Framework.Color.Gold;
            SkipKey = "Escape";
            AllowSkip = true;
        }
    }
}
