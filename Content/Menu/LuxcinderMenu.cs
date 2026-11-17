using System;
using Terraria;
using Terraria.Audio;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.OS;

using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Graphics.Effects;
using Terraria.GameContent;
using ReLogic.Graphics;
using Terraria.UI;
using Terraria.GameContent.UI.Elements;
using Terraria.Localization;
using Luxcinder.Assets.Register;

namespace Luxcinder.Content.Menu
{
    [Autoload(true)]
    public class LuxcinderModMenu : ModMenu
    {
        // 动态壁纸参数

        // 极光效果参数
        private Vector2[] _auroraPoints = new Vector2[8];
        private Color[] _auroraColors = {
            new Color(80, 120, 255, 80),  // 浅蓝
            new Color(160, 100, 255, 100), // 紫
            new Color(100, 200, 255, 120)  // 青
        };
        // 背景贴图数组
        private Asset<Texture2D>[] _backgroundTextures;
        // 标题贴图数组
        private Asset<Texture2D>[] _logoTextures;

        private const string CreatorTextKey = "Mods.Luxcinder.Menu.CreatorTag";
        private const string CreatorTextFallbackZh = "Lux出品";
        private const string CreatorTextFallbackEn = "Luxcinder Presents";
        private const string TeamThanksTextKey = "Mods.Luxcinder.Menu.TeamThanks";
        private const string TeamThanksFallbackZh = "感谢支持Luxcinder模组\n感兴趣可以进QQ群了解更多实况和更新动态\n我们正在努力变得更好！\n---Luxcinder制作组";
        private const string TeamThanksFallbackEn = "Thanks for supporting Luxcinder.\nJoin our QQ group for updates and playthroughs.\nWe're working hard to get better!\n---Luxcinder Team";
        private const string QQGroupTextKey = "Mods.Luxcinder.Menu.QQGroup";
        private const string QQGroupHintKey = "Mods.Luxcinder.Menu.QQGroupHint";
        private const string QQGroupTextFallbackZh = "QQ群646872537";
        private const string QQGroupTextFallbackEn = "QQ Group 646872537";
        private const string QQGroupHintFallbackZh = "左键复制群号，在QQ中搜索加入";
        private const string QQGroupHintFallbackEn = "Left-click to copy the group number";
        private const string QQGroupNumber = "646872537";
        private const float VersionOffsetX = 150f;
        private const float VersionOffsetY = 72f;
        private const float VersionTextScale = 0.72f;
        private const float VersionMinimumRotationDegrees = -12f;
        private const float VersionMaximumRotationDegrees = -24f;
        private const float VersionMinimumPulseScale = 1f;
        private const float VersionMaximumPulseScale = 2f;
        private const float VersionMotionHalfCycleSeconds = 2.1f;
        private const float VersionSpringStrength = 22f;
        private const float VersionSpringDamping = 5.5f;
        private static readonly string[] MenuMusicPaths =
        {
            "Assets/Music/Menu/TheDeepSea",
            "Assets/Music/Menu/ElysianLament",
            "Assets/Music/Menu/Homesick",
            "Assets/Music/Menu/Sadness"
        };

        private const string StartupMusicPath = "Assets/Music/Menu/StartupTheme";
        // 新增：记录上一帧的鼠标位置
        private Vector2 lastMousePosition = Vector2.Zero;
        private bool _qqGroupLinkWasDown;
        private bool _versionMotionInitialized;
        private bool _versionMotionTowardMaximum = true;
        private float _versionMotionProgress;
        private float _versionMotionVelocity;
        private float _versionMotionTimer;
        private float _versionMotionLastUpdateTime;
        private int _currentMusicIndex;
        
        private MenuThemeTransitionSystem _themeTransitionSystem;
        // 新增：粒子生成计数器
        private int particleCooldown = 0;
        private const int particleCooldownMax = 2; // 控制粒子生成速度

        public class Cinder
        {
            public int Time;
            public int Lifetime;
            public int IdentityIndex;
            public float Scale;
            public float Depth;
            public Color DrawColor;
            public Vector2 Velocity;
            public Vector2 Center;
            public Color TargetColor;
            public int ColorTransitionStartTime;

            public Cinder(int lifetime, int identity, float depth, Color color, Vector2 startingPosition, Vector2 startingVelocity)
            { 
                Lifetime = lifetime;
                IdentityIndex = identity;
                Depth = depth;
                // 调整为淡紫色偏雪花白
                DrawColor = new Color(220, 180, 255, 220);
                Center = startingPosition;
                Velocity = startingVelocity;
                TargetColor = Color.White;
                ColorTransitionStartTime = (int)(lifetime * 0.4f);
                Scale = 1.5f; // 初始大小150%
            }

            public void Update()
            {
                Time++;
                Center += Velocity;
                
                // 大小变化：从150%缩小到100%
                if (Time < Lifetime * 0.5f)
                {
                    Scale = MathHelper.Lerp(1.5f, 1f, (float)Time / (Lifetime * 0.5f));
                }
                
                // 颜色过渡逻辑
                if (Time >= ColorTransitionStartTime)
                {
                    float progress = (float)(Time - ColorTransitionStartTime) / (Lifetime - ColorTransitionStartTime);
                    DrawColor = Color.Lerp(DrawColor, TargetColor, progress * 0.2f); // 更快的颜色过渡
                }
                
                // 淡出效果（生命周期最后20%）
                if (Time > Lifetime * 0.8f)
                {
                    DrawColor *= 0.95f; // 逐渐透明
                }
            }
        }

        public class SmokeParticle
    {
        public bool ShouldDestroy => Lifetime <= 0;
        
            public int Time;
            public int Lifetime;
            public float Scale;
            public Color DrawColor;
            public Vector2 Velocity;
            public Vector2 Center;

            public SmokeParticle(int lifetime, Color color, Vector2 startingPosition, Vector2 startingVelocity)
            {
                Lifetime = lifetime;
                DrawColor = color;
                Center = startingPosition;
                Velocity = startingVelocity;
                Scale = Main.rand.NextFloat(0.5f, 1.5f);
            }
        }

        public static List<Cinder> Cinders
        {
            get;
            internal set;
        } = new();

        public static List<SmokeParticle> SmokeParticles
        {
            get;
            internal set;
        } = new();

        public override string DisplayName => "Luxcinder";

        public override Asset<Texture2D> Logo => _themeTransitionSystem?.CurrentLogo ?? _logoTextures[0];
        public override Asset<Texture2D> SunTexture => LuxTexture.InvisAsset.Texture;
        public override Asset<Texture2D> MoonTexture => LuxTexture.InvisAsset.Texture;

        public override ModSurfaceBackgroundStyle MenuBackgroundStyle => ModContent.GetInstance<NullSurfaceBackground>();
        public override void OnSelected()
        {
            _themeTransitionSystem ??= new MenuThemeTransitionSystem(_backgroundTextures, _logoTextures, 180);
            
            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Menu/MainMenuSwitching"), Main.screenPosition + new Vector2(Main.screenWidth / 2f, Main.screenHeight / 2f)); 
        }

        internal bool IsThemeTransitioning => _themeTransitionSystem?.IsTransitioning == true;

        internal bool TrySwitchTheme()
        {
            if (_themeTransitionSystem == null || !_themeTransitionSystem.RequestNextTheme())
                return false;

            SoundEngine.PlaySound(SoundID.MenuTick);
            return true;
        }

        internal void SwitchMusic()
        {
            _currentMusicIndex = (_currentMusicIndex + 1) % MenuMusicPaths.Length;
            Main.newMusic = Music;
            SoundEngine.PlaySound(SoundID.MenuTick);
        }

        public override int Music
        {
            get
            {
                // 配置开关：启动/标题音乐固定用 StartupTheme（splash 加载完成后自动接管）
                if (Configs.LuxcinderClientConfig.Instance.UseStartupMenuMusic)
                    return MusicLoader.GetMusicSlot(Mod, StartupMusicPath);

                return MusicLoader.GetMusicSlot(Mod, MenuMusicPaths[_currentMusicIndex]);
            }
        }
        

        // 设置音乐音量 (1.0f是最大音量)


        private Asset<Texture2D> _cinderDustTexture;
        private Asset<Texture2D> _smokeTexture;
        
        private sealed class MenuThemeTransitionSystem
        {
            private readonly Asset<Texture2D>[] _backgrounds;
            private readonly Asset<Texture2D>[] _logos;
            private int _currentIndex;
            private int _nextIndex;
            private float _transitionProgress;
            private readonly float _transitionDuration;
            private bool _isTransitioning;

            public MenuThemeTransitionSystem(
                Asset<Texture2D>[] backgrounds,
                Asset<Texture2D>[] logos,
                float transitionDuration)
            {
                _backgrounds = backgrounds;
                _logos = logos;
                _transitionDuration = Math.Max(1f, transitionDuration);
                _currentIndex = 0;
                _nextIndex = 0;
                _transitionProgress = 0f;
            }

            public bool IsTransitioning => _isTransitioning;
            public Asset<Texture2D> CurrentLogo => _logos[_currentIndex % _logos.Length];

            public bool RequestNextTheme()
            {
                int themeCount = Math.Max(_backgrounds.Length, _logos.Length);
                if (_isTransitioning || themeCount <= 1)
                    return false;

                _nextIndex = (_currentIndex + 1) % themeCount;
                _transitionProgress = 0f;
                _isTransitioning = true;
                return true;
            }

            public void Update()
            {
                if (!_isTransitioning)
                    return;

                _transitionProgress += 1f / _transitionDuration;
                if (_transitionProgress >= 1f)
                {
                    _currentIndex = _nextIndex;
                    _transitionProgress = 0f;
                    _isTransitioning = false;
                }
            }

            public void DrawBackground(SpriteBatch spriteBatch)
            {
                float progress = SmoothStep(_transitionProgress);
                DrawFullscreen(spriteBatch, _backgrounds[_currentIndex % _backgrounds.Length].Value, 1f - progress);
                if (_isTransitioning)
                    DrawFullscreen(spriteBatch, _backgrounds[_nextIndex % _backgrounds.Length].Value, progress);
            }

            public void DrawLogo(SpriteBatch spriteBatch, Vector2 center, float rotation, float scale, Color color)
            {
                float progress = SmoothStep(_transitionProgress);
                DrawFittedLogo(spriteBatch, _logos[_currentIndex % _logos.Length].Value, center, rotation, scale, color * (1f - progress));
                if (_isTransitioning)
                    DrawFittedLogo(spriteBatch, _logos[_nextIndex % _logos.Length].Value, center, rotation, scale, color * progress);
            }

            private static void DrawFittedLogo(
                SpriteBatch spriteBatch,
                Texture2D texture,
                Vector2 center,
                float rotation,
                float scale,
                Color color)
            {
                const float baseLogoScale = 1.6f;
                float maximumWidth = Math.Min(720f, Main.screenWidth * 0.70f);
                float maximumHeight = Math.Min(320f, Main.screenHeight * 0.30f);
                float fitMultiplier = Math.Min(
                    1f,
                    Math.Min(
                        maximumWidth / (texture.Width * baseLogoScale),
                        maximumHeight / (texture.Height * baseLogoScale)));
                float fittedScale = scale * fitMultiplier;
                DrawCentered(spriteBatch, texture, center, rotation, fittedScale, color);
            }

            private static float SmoothStep(float value)
            {
                value = MathHelper.Clamp(value, 0f, 1f);
                return value * value * (3f - 2f * value);
            }

            private static void DrawFullscreen(SpriteBatch spriteBatch, Texture2D texture, float opacity)
            {
                float scale = Math.Max(
                    (float)Main.screenWidth / texture.Width,
                    (float)Main.screenHeight / texture.Height);
                Vector2 size = texture.Size() * scale;
                Vector2 position = new((Main.screenWidth - size.X) * 0.5f, (Main.screenHeight - size.Y) * 0.5f);
                spriteBatch.Draw(texture, position, null, Color.White * opacity, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }

            private static void DrawCentered(SpriteBatch spriteBatch, Texture2D texture, Vector2 center, float rotation, float scale, Color color)
            {
                spriteBatch.Draw(texture, center, null, color, rotation, texture.Size() * 0.5f, scale, SpriteEffects.None, 0f);
            }
        }

        public override void Load()
        {
            // 预加载纹理
            // 支持切换的背景贴图数组
            _backgroundTextures = new Asset<Texture2D>[]
            {
                this.RequestModRelativeTexture("MenuBackground1"),
                this.RequestModRelativeTexture("MenuBackground2")
            };
            
            _logoTextures = new Asset<Texture2D>[]
            {
                this.RequestModRelativeTexture("MenuTitle"),
                this.RequestModRelativeTexture("MenuTitle2"),
                this.RequestModRelativeTexture("MenuTitle3")
            };
            _cinderDustTexture = this.RequestModRelativeTexture("MenuParticle1");
            _smokeTexture = this.RequestModRelativeTexture("MenuSmoke");
      }

        public override bool PreDrawLogo(SpriteBatch spriteBatch, ref Vector2 logoDrawCenter, ref float logoRotation, ref float logoScale, ref Color drawColor)
        {
            _themeTransitionSystem ??= new MenuThemeTransitionSystem(_backgroundTextures, _logoTextures, 180);
            _themeTransitionSystem.Update();

            // 绘制背景
            _themeTransitionSystem.DrawBackground(spriteBatch);

            // 在鼠标位置生成红色粒子 (优化性能)
            if (Main.MouseScreen != lastMousePosition) // 检测鼠标是否移动
            {
                // 限制粒子生成速度，避免过多粒子
                if (particleCooldown <= 0)
                {
                    // 计算鼠标移动速度，速度越快生成的粒子越多
                    float moveSpeed = Vector2.Distance(Main.MouseScreen, lastMousePosition);
                    var particleCount = Math.Min(5, Math.Max(1, (int)(moveSpeed * 0.05f))); // 限制最大粒子数为5

                    for (int i = 0; i < particleCount; i++)
                    {
                        int lifetime = Main.rand.Next(30, 80); // 缩短生命周期
                        float depth = Main.rand.NextFloat(1f, 2f); // 减少深度范围
                        Vector2 startingPosition = Main.MouseScreen + new Vector2(Main.rand.NextFloat(-3f, 3f), Main.rand.NextFloat(-3f, 3f)); // 缩小随机范围
                        Vector2 mouseDirection = (Main.MouseScreen - lastMousePosition).SafeNormalize(Vector2.Zero);
                        Vector2 startingVelocity = mouseDirection * Main.rand.NextFloat(0.3f, 1.5f); // 降低速度范围

                        // 生成渐变红色粒子
                        Color redColor = Color.Lerp(Color.Red, Color.Orange, Main.rand.NextFloat());
                        Cinders.Add(new Cinder(lifetime, Cinders.Count, depth, redColor, startingPosition, startingVelocity));
                    }

                    particleCooldown = particleCooldownMax;
                }
                else
                {
                    particleCooldown--;
                }

                lastMousePosition = Main.MouseScreen; // 更新上一帧鼠标位置
            }

			// 底粒子效果（生命周期颜色渐变）
			for (int i = 0; i < 1; i++)
            {
                if (Main.rand.NextBool(8))
                {
                    int lifetime = Main.rand.Next(250, 350);
                    float depth = Main.rand.NextFloat(1.5f, 3f);
                    Vector2 startingPosition = new Vector2(Main.screenWidth * Main.rand.NextFloat(-0.1f, 1.1f), Main.screenHeight * 1.05f);
                    Vector2 startingVelocity = -Vector2.UnitY.RotatedBy(Main.rand.NextFloat(-0.6f, 0.6f)) * 3f;
                    
                    // 初始随机颜色：淡紫或淡蓝
                    Color startColor = Main.rand.NextBool() ? 
                        new Color(200, 180, 255, 220) : // 淡紫
                        new Color(180, 220, 255, 220);   // 淡蓝
                    
                    Cinder cinder = new Cinder(lifetime, Cinders.Count, depth, startColor, startingPosition, startingVelocity);
                    cinder.Scale = Main.rand.NextFloat(2f, 4f);
                    cinder.TargetColor = Color.White; // 目标白色
                    cinder.ColorTransitionStartTime = (int)(lifetime * 0.4f); // 40%生命周期后开始过渡
                    Cinders.Add(cinder);
                }
            }

            // 生成烟雾粒子（减少数量）


            // 极光风格粒子效果
            if (Main.mouseLeft)
            {
                for (int i = 0; i < 2; i++) // 减少粒子数量40%
                {
                    int lifetime = Main.rand.Next(50, 100); // 延长生命周期
                    float depth = Main.rand.NextFloat(0.5f, 2f);
                    Vector2 startingPosition = Main.MouseScreen + new Vector2(Main.rand.NextFloat(-15f, 15f), Main.rand.NextFloat(-15f, 15f));
                    
                    // 极光色系：蓝紫到粉渐变
                    Color auroraColor = Color.Lerp(
                        new Color(100, 150, 255, 180), 
                        new Color(255, 100, 200, 150),
                        Main.rand.NextFloat()
                    );
                    
                    // 柔和运动轨迹
                    Vector2 startingVelocity = new Vector2(
                        Main.rand.NextFloat(-0.8f, 0.8f), 
                        Main.rand.NextFloat(-1.5f, -0.5f)
                    );
                    
                    // 添加粒子旋转效果
                    Cinder cinder = new Cinder(lifetime, Cinders.Count, depth, auroraColor, startingPosition, startingVelocity);
                    cinder.Scale = Main.rand.NextFloat(1.5f, 3f); // 增大初始尺寸
                    Cinders.Add(cinder);
                }
            }

            // 更新粒子
            for (int i = 0; i < Cinders.Count; i++)
            {
                Cinders[i].Scale = Terraria.Utils.GetLerpValue(Cinders[i].Lifetime, Cinders[i].Lifetime / 3, Cinders[i].Time, true);
                Cinders[i].Scale *= MathHelper.Lerp(0.6f, 0.9f, Cinders[i].IdentityIndex % 6f / 6f);
                if (Cinders[i].IdentityIndex % 13 == 12)
                    Cinders[i].Scale *= 2f;
                Cinders[i].Scale *= 1f; // 增大粒子尺寸

                float flySpeed = MathHelper.Lerp(3.2f, 14f, Cinders[i].IdentityIndex % 21f / 21f);
                Vector2 idealVelocity = -Vector2.UnitY.RotatedBy(MathHelper.Lerp(-0.44f, 0.44f, (float)Math.Sin(Cinders[i].Time / 16f + Cinders[i].IdentityIndex) * 0.5f + 0.5f));
                idealVelocity = (idealVelocity + Vector2.UnitX).SafeNormalize(Vector2.UnitY) * flySpeed;

                float movementInterpolant = MathHelper.Lerp(0.01f, 0.08f, Terraria.Utils.GetLerpValue(45f, 145f, Cinders[i].Time, true));
                Cinders[i].Velocity = Vector2.Lerp(Cinders[i].Velocity, idealVelocity, movementInterpolant);

                Cinders[i].Time++;
                Cinders[i].Center += Cinders[i].Velocity;
            }

            // 清理过期粒子，避免主菜单停留时内存持续增长
            Cinders.RemoveAll(c => c.Time >= c.Lifetime);




            // 批量绘制粒子（优化性能）
            Texture2D cinderTexture = _cinderDustTexture.Value;
            Texture2D smokeTexture = _smokeTexture.Value;
            
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, Main.UIScaleMatrix);
            
            // 绘制所有粒子
            for (int i = 0; i < Cinders.Count; i++)
            {
                Vector2 drawPosition = Cinders[i].Center;
                spriteBatch.Draw(cinderTexture, drawPosition, null, Cinders[i].DrawColor, 0f, cinderTexture.Size() * 0.5f, Cinders[i].Scale, 0, 0f);
            }
            
            // 绘制烟雾粒子
            // 清理过期粒子
            SmokeParticles.RemoveAll(p => p.ShouldDestroy);
            
            // 优化粒子运动
            for (int i = 0; i < SmokeParticles.Count; i++)
            {
                Vector2 drawPosition = SmokeParticles[i].Center;
                spriteBatch.Draw(smokeTexture, drawPosition, null, SmokeParticles[i].DrawColor, 0f, smokeTexture.Size() * 0.5f, SmokeParticles[i].Scale, 0, 0f);
            }
            
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, Main.UIScaleMatrix);
            
            // 添加紫色渐变文本 "Lux主创：Erina 欢迎认识一下"
            string creatorText = GetMenuText(CreatorTextKey, CreatorTextFallbackZh, CreatorTextFallbackEn);
            Vector2 textSize = Terraria.GameContent.FontAssets.DeathText.Value.MeasureString(creatorText);
            Vector2 textPosition = new Vector2(Main.screenWidth / 2f - 30f, Main.screenHeight - 130f + textSize.Y); // 向下移动一个文本高度，向左移动10像素
            
            // 轻微漂浮颤动效果
            float floatOffset = (float)Math.Sin(Main.GlobalTimeWrappedHourly * 2f) * 3f;
            textPosition.Y += floatOffset;
            
            // 设置透明度65%
            float alpha = (float)Math.Sin(Main.GlobalTimeWrappedHourly * 1f) * 0.2f + 0.3f; // 更透明且时隐时现更快
            
            // 从左到右渐变：淡紫色变淡蓝色
            Color leftColor = new Color(200, 180, 255); // 淡紫色
            Color rightColor = new Color(180, 220, 255); // 淡蓝色
            
            // 计算渐变颜色
            float gradientFactor = (float)Math.Sin(Main.GlobalTimeWrappedHourly * 0.8f) * 0.5f + 0.5f;
            Color creatorTextColor = Color.Lerp(leftColor, rightColor, gradientFactor);
            creatorTextColor *= alpha;
            
            // 绘制文本（字体大小减少50%）
            Terraria.Utils.DrawBorderStringFourWay(spriteBatch, Terraria.GameContent.FontAssets.DeathText.Value, creatorText, textPosition.X, textPosition.Y, creatorTextColor, Color.Black * alpha, textSize * 0.25f, 0.5f);


            

            // 时间and标题
            drawColor = Color.White;
            Main.time = 27000;
            Main.dayTime = true;

            // 计算标题绘制位置
            float verticalOffset = (float)Math.Sin(Main.GlobalTimeWrappedHourly * 0.5f) * 15f;
            float horizontalOffset = (float)Math.Cos(Main.GlobalTimeWrappedHourly * 0.3f) * 3.9f;
            Vector2 drawPos = new Vector2(Main.screenWidth / 2f + horizontalOffset, 120f + verticalOffset);

            // 准备光晕效果绘制
            spriteBatch.End();
            spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.Additive, // 使用Additive混合增强光晕
                SamplerState.LinearClamp, // 光晕使用线性插值
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.UIScaleMatrix
            );

            // 增强型光晕效果 - 三层渲染通道
            spriteBatch.End();
            
            // 第一通道: 基础光晕 (3倍强度)
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Main.UIScaleMatrix);
            for (int j = 0; j < 5; j++) {
                float glowScale = 1.6f + 0.15f * (j + 1);
                float intensity = 0.9f - 0.15f * j;
                Color outerGlow = new Color(255, 80, 220, (int)(80 * intensity)) * intensity;
                Color innerGlow = new Color(180, 60, 255, (int)(100 * intensity)) * intensity;
                
                // 外光晕
                _themeTransitionSystem.DrawLogo(spriteBatch, drawPos, 0f, glowScale * 1.2f, outerGlow);
                // 内光晕
                _themeTransitionSystem.DrawLogo(spriteBatch, drawPos, 0f, glowScale, innerGlow);
            }
            
            // 第二通道: 边缘发光效果
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Main.UIScaleMatrix);
            for (int k = 0; k < 3; k++) {
                float edgeScale = 1.6f + 0.05f * k;
                Color edgeColor = new Color(200, 100, 255, 120) * (0.7f - 0.2f * k);
                _themeTransitionSystem.DrawLogo(spriteBatch, drawPos, 0f, edgeScale, edgeColor);
            }
            
            // 切换回正常绘制模式
            spriteBatch.End();
            spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.NonPremultiplied,
                SamplerState.PointClamp, // 标题保持锐利
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.UIScaleMatrix
            );

            // 添加轻微阴影效果
            _themeTransitionSystem.DrawLogo(spriteBatch, drawPos + new Vector2(2f, 2f), 0f, 1.6f, Color.Black * 0.5f);
            
            // 绘制主标题
            _themeTransitionSystem.DrawLogo(spriteBatch, drawPos, 0f, 1.6f, Color.White);
            
            spriteBatch.End();
            spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.PointClamp, // 保持一致性
                DepthStencilState.None, 
                Main.Rasterizer, 
                null, 
                Main.UIScaleMatrix
            );

            DrawErodedVersionText(spriteBatch, drawPos + new Vector2(VersionOffsetX, VersionOffsetY));

            // 在左上角添加自定义文本
            // 多行文本内容
            string linesText = GetMenuText(TeamThanksTextKey, TeamThanksFallbackZh, TeamThanksFallbackEn);
            linesText = linesText.Replace("\r\n", "\n");
            string[] lines = linesText.Split('\n');
            
            Vector2 basePosition = new Vector2(20, 20);
            float lineHeight = FontAssets.MouseText.Value.MeasureString("A").Y * 1.5f;
            
            // 动态彩色效果 - 随时间变化的颜色
            float hue = (float)(Main.timeForVisualEffects * 0.01 % 1.0);
            Color dynamicColor = Main.hslToRgb(hue, 1f, 0.75f);
            
            // 绘制每行文本
            for (int i = 0; i < lines.Length; i++)
            {
                Vector2 position = basePosition + new Vector2(0, lineHeight * i);
                Color textColor = i == lines.Length - 1 ? dynamicColor : Color.White;
                
                // 添加轻微的动态偏移效果
                if (i == lines.Length - 1)
                {
                    float offset = (float)Math.Sin(Main.timeForVisualEffects * 0.05) * 3f;
                    position.X += offset;
                    
                    // 为最后一行添加粒子光晕效果
                    if (Main.rand.NextBool(3)) // 控制粒子生成频率
                    {
                        Vector2 particlePos = position + new Vector2(
                            Main.rand.NextFloat(-50, 50),
                            Main.rand.NextFloat(-10, 10));
                        
                        Dust dust = Dust.NewDustPerfect(
                            particlePos,
                            DustID.GemSapphire, // 使用蓝宝石色粒子
                            Vector2.Zero,
                            0, dynamicColor, 1.5f);
                        
                        dust.noGravity = true;
                        dust.fadeIn = 1f;
                        
                        // 根据动态颜色调整粒子颜色
                        dust.color = dynamicColor * 0.7f;
                    }
                }
                
                spriteBatch.DrawString(FontAssets.MouseText.Value, lines[i], position, textColor);
            }

            DrawQQGroupLink(spriteBatch, basePosition + new Vector2(0f, lineHeight * lines.Length));

            return false;
        }

        private static string GetMenuText(string key, string zhFallback, string enFallback)
        {
            string value = Language.GetTextValue(key);
            if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
                return Language.ActiveCulture.Name.StartsWith("zh") ? zhFallback : enFallback;

            return value;
        }

        private void DrawQQGroupLink(SpriteBatch spriteBatch, Vector2 position)
        {
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            string text = GetMenuText(QQGroupTextKey, QQGroupTextFallbackZh, QQGroupTextFallbackEn);
            Vector2 size = font.MeasureString(text);
            Rectangle hitBounds = new(
                (int)MathF.Floor(position.X),
                (int)MathF.Floor(position.Y),
                Math.Max(1, (int)MathF.Ceiling(size.X)),
                Math.Max(1, (int)MathF.Ceiling(size.Y)));

            bool hovering = hitBounds.Contains(Main.mouseX, Main.mouseY);
            bool mouseDown = Main.hasFocus && Main.mouseLeft;
            if (hovering && mouseDown && !_qqGroupLinkWasDown)
            {
                SoundEngine.PlaySound(SoundID.MenuOpen);
                Platform.Get<IClipboard>().Value = QQGroupNumber;
            }
            _qqGroupLinkWasDown = mouseDown;

            Color linkColor = hovering ? new Color(255, 222, 135) : new Color(220, 220, 225);
            spriteBatch.DrawString(font, text, position, linkColor);

            if (!hovering)
                return;

            const float HintScale = 0.7f;
            string hint = GetMenuText(QQGroupHintKey, QQGroupHintFallbackZh, QQGroupHintFallbackEn);
            Vector2 hintPosition = position + new Vector2(0f, size.Y + 2f);
            spriteBatch.DrawString(font, hint, hintPosition + Vector2.One, Color.Black * 0.8f,
                0f, Vector2.Zero, HintScale, SpriteEffects.None, 0f);
            spriteBatch.DrawString(font, hint, hintPosition, Color.White,
                0f, Vector2.Zero, HintScale, SpriteEffects.None, 0f);
        }

        private void DrawErodedVersionText(SpriteBatch spriteBatch, Vector2 position)
        {
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            string text = $"v{Mod.Version}";
            float time = Main.GlobalTimeWrappedHourly;
            Color gold = new(246, 198, 91);
            Color silver = new(218, 226, 235);
            Color outline = new(38, 34, 32);
            float motionProgress = UpdateVersionMotion(time);
            float pulseScale = MathHelper.Lerp(VersionMinimumPulseScale, VersionMaximumPulseScale, motionProgress);
            float drawScale = VersionTextScale * pulseScale;
            float rotationDegrees = MathHelper.Lerp(
                VersionMinimumRotationDegrees,
                VersionMaximumRotationDegrees,
                motionProgress);
            float rotation = MathHelper.ToRadians(rotationDegrees);
            Vector2 textSize = font.MeasureString(text);
            Vector2 origin = textSize * 0.5f;

            Vector2 shadowOffset = new(2f, 2f);
            spriteBatch.DrawString(font, text, position + shadowOffset, outline * 0.88f,
                rotation, origin, drawScale, SpriteEffects.None, 0f);

            float cursorX = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                string glyph = text[i].ToString();
                Vector2 glyphPosition = position + new Vector2(cursorX - origin.X, -origin.Y)
                    .RotatedBy(rotation) * drawScale;
                float waveA = MathF.Sin(time * 1.35f + i * 1.73f);
                float waveB = MathF.Sin(time * 0.57f - i * 2.19f) * 0.35f;
                float erosion = MathHelper.Clamp((waveA + waveB) * 0.5f + 0.5f, 0f, 1f);
                erosion = erosion * erosion * (3f - 2f * erosion);

                Color bodyColor = Color.Lerp(silver, gold, erosion);
                Color invadingColor = Color.Lerp(gold, silver, erosion) * (0.22f + MathF.Abs(waveB) * 0.32f);
                Vector2 erosionOffset = new Vector2(
                    MathF.Sin(time * 1.9f + i) * 0.9f,
                    MathF.Cos(time * 1.55f - i * 0.8f) * 0.7f)
                    .RotatedBy(rotation);

                spriteBatch.DrawString(font, glyph, glyphPosition + erosionOffset, invadingColor,
                    rotation, Vector2.Zero, drawScale, SpriteEffects.None, 0f);
                spriteBatch.DrawString(font, glyph, glyphPosition, bodyColor,
                    rotation, Vector2.Zero, drawScale, SpriteEffects.None, 0f);

                cursorX += font.MeasureString(glyph).X;
            }
        }

        private float UpdateVersionMotion(float time)
        {
            if (!_versionMotionInitialized)
            {
                _versionMotionInitialized = true;
                _versionMotionLastUpdateTime = time;
                return 0f;
            }

            float deltaTime = time - _versionMotionLastUpdateTime;
            _versionMotionLastUpdateTime = time;
            if (deltaTime <= 0f || deltaTime > 0.25f)
                deltaTime = 1f / 60f;

            _versionMotionTimer += deltaTime;
            while (_versionMotionTimer >= VersionMotionHalfCycleSeconds)
            {
                _versionMotionTimer -= VersionMotionHalfCycleSeconds;
                _versionMotionTowardMaximum = !_versionMotionTowardMaximum;
            }

            float target = _versionMotionTowardMaximum ? 1f : 0f;
            int stepCount = Math.Max(1, (int)MathF.Ceiling(deltaTime * 120f));
            float stepTime = deltaTime / stepCount;
            float damping = MathF.Exp(-VersionSpringDamping * stepTime);

            for (int i = 0; i < stepCount; i++)
            {
                _versionMotionVelocity +=
                    (target - _versionMotionProgress) * VersionSpringStrength * stepTime;
                _versionMotionVelocity *= damping;
                _versionMotionProgress += _versionMotionVelocity * stepTime;
            }

            _versionMotionProgress = MathHelper.Clamp(_versionMotionProgress, -0.2f, 1.2f);
            return _versionMotionProgress;
        }

    }



}
