using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Engine.Systems.IntroAnimation
{
    /// <summary>
    /// 入场动画调试命令
    /// </summary>
    public class IntroAnimationCommand : ModCommand
    {
        public override string Command => "luxintro";

        public override CommandType Type => CommandType.Chat;

        public override string Usage => "/luxintro [play|stop|status|preset <type>|config]";

        public override string Description => "控制Luxcinder入场动画系统";

        public override void Action(CommandCaller caller, string input, string[] args)
        {
            if (args.Length == 0)
            {
                ShowHelp(caller);
                return;
            }

            var animSystem = ModContent.GetInstance<IntroAnimationSystem>();
            var config = ModContent.GetInstance<IntroAnimationConfig>();

            switch (args[0].ToLower())
            {
                case "play":
                    PlayAnimation(caller, animSystem);
                    break;

                case "stop":
                    StopAnimation(caller, animSystem);
                    break;

                case "status":
                    ShowStatus(caller, animSystem, config);
                    break;

                case "preset":
                    if (args.Length > 1)
                    {
                        ApplyPreset(caller, args[1]);
                    }
                    else
                    {
                        ShowPresets(caller);
                    }
                    break;

                case "config":
                    ShowConfig(caller, config);
                    break;

                case "help":
                default:
                    ShowHelp(caller);
                    break;
            }
        }

        private void PlayAnimation(CommandCaller caller, IntroAnimationSystem animSystem)
        {
            if (animSystem == null)
            {
                caller.Reply("动画系统未找到！", Color.Red);
                return;
            }

            if (animSystem.IsAnimationPlaying)
            {
                caller.Reply("动画已在播放中！", Color.Yellow);
                return;
            }

            // 使用反射重置状态以允许重新播放
            try
            {
                var field = typeof(IntroAnimationSystem).GetField("_hasPlayedIntroThisSession", 
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                field?.SetValue(animSystem, false);
                
                caller.Reply("入场动画已触发！", Color.Green);
            }
            catch (System.Exception ex)
            {
                caller.Reply($"触发动画失败: {ex.Message}", Color.Red);
            }
        }

        private void StopAnimation(CommandCaller caller, IntroAnimationSystem animSystem)
        {
            if (animSystem == null)
            {
                caller.Reply("动画系统未找到！", Color.Red);
                return;
            }

            if (!animSystem.IsAnimationPlaying)
            {
                caller.Reply("当前没有动画在播放！", Color.Yellow);
                return;
            }

            // 使用反射强制结束动画
            try
            {
                var method = typeof(IntroAnimationSystem).GetMethod("EndIntroAnimation", 
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                method?.Invoke(animSystem, null);
                
                caller.Reply("动画已停止！", Color.Green);
            }
            catch (System.Exception ex)
            {
                caller.Reply($"停止动画失败: {ex.Message}", Color.Red);
            }
        }

        private void ShowStatus(CommandCaller caller, IntroAnimationSystem animSystem, IntroAnimationConfig config)
        {
            if (animSystem == null || config == null)
            {
                caller.Reply("系统未找到！", Color.Red);
                return;
            }

            caller.Reply("=== Luxcinder 入场动画状态 ===", Color.Cyan);
            caller.Reply($"动画启用: {(config.EnableIntroAnimation ? "是" : "否")}", Color.White);
            caller.Reply($"正在播放: {(animSystem.IsAnimationPlaying ? "是" : "否")}", Color.White);
            
            if (animSystem.IsAnimationPlaying)
            {
                float progress = animSystem.GetAnimationProgress();
                caller.Reply($"播放进度: {progress:P1}", Color.Yellow);
            }
            
            caller.Reply($"动画时长: {config.AnimationDuration}秒", Color.White);
            caller.Reply($"粒子效果: {(config.ShowParticleEffects ? "启用" : "禁用")}", Color.White);
            caller.Reply($"Logo旋转: {(config.EnableLogoRotation ? "启用" : "禁用")}", Color.White);
        }

        private void ApplyPreset(CommandCaller caller, string presetName)
        {
            try
            {
                if (System.Enum.TryParse<PresetType>(presetName, true, out var preset))
                {
                    IntroAnimationExample.ApplyPresetConfig(preset);
                    caller.Reply($"已应用预设: {preset}", Color.Green);
                }
                else
                {
                    caller.Reply($"未知预设: {presetName}", Color.Red);
                    ShowPresets(caller);
                }
            }
            catch (System.Exception ex)
            {
                caller.Reply($"应用预设失败: {ex.Message}", Color.Red);
            }
        }

        private void ShowPresets(CommandCaller caller)
        {
            caller.Reply("=== 可用预设 ===", Color.Cyan);
            caller.Reply("minimal - 最小化动画", Color.White);
            caller.Reply("cinematic - 电影级动画", Color.White);
            caller.Reply("gaming - 游戏风格动画", Color.White);
            caller.Reply("elegant - 优雅动画", Color.White);
            caller.Reply("用法: /luxintro preset <预设名>", Color.Gray);
        }

        private void ShowConfig(CommandCaller caller, IntroAnimationConfig config)
        {
            if (config == null)
            {
                caller.Reply("配置未找到！", Color.Red);
                return;
            }

            caller.Reply("=== 当前配置 ===", Color.Cyan);
            caller.Reply($"启用动画: {config.EnableIntroAnimation}", Color.White);
            caller.Reply($"动画时长: {config.AnimationDuration}秒", Color.White);
            caller.Reply($"欢迎文本: {config.WelcomeText}", Color.White);
            caller.Reply($"副标题: {config.SubtitleText}", Color.White);
            caller.Reply($"粒子效果: {config.ShowParticleEffects}", Color.White);
            caller.Reply($"Logo旋转: {config.EnableLogoRotation}", Color.White);
            caller.Reply($"背景透明度: {config.BackgroundOpacity:P0}", Color.White);
            caller.Reply($"允许跳过: {config.AllowSkip}", Color.White);
        }

        private void ShowHelp(CommandCaller caller)
        {
            caller.Reply("=== Luxcinder 入场动画命令帮助 ===", Color.Cyan);
            caller.Reply("/luxintro play - 播放动画", Color.White);
            caller.Reply("/luxintro stop - 停止动画", Color.White);
            caller.Reply("/luxintro status - 显示状态", Color.White);
            caller.Reply("/luxintro preset <type> - 应用预设", Color.White);
            caller.Reply("/luxintro config - 显示配置", Color.White);
            caller.Reply("/luxintro help - 显示帮助", Color.White);
        }
    }
}
