using System;
using Terraria;
using Terraria.Audio;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;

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
        private int _currentBackgroundIndex = 0;
        // 标题贴图数组
        private Asset<Texture2D>[] _logoTextures;
        private int _currentLogoIndex = 0;

        private const string TeamTipsTextKey = "Mods.Luxcinder.Menu.TeamTips";
        private const string TeamTipsFallbackZh = "目前模组为测试版本，请携带Hero或者其他调试MOD使用。\n此模组目前不稳定，不建议带入正常游玩。";
        private const string TeamTipsFallbackEn = "This mod is in testing. Please use it with HEROsMod or other debugging mods.\nIt's currently unstable and not recommended for normal play.";
        private const string CreatorTextKey = "Mods.Luxcinder.Menu.CreatorTag";
        private const string CreatorTextFallbackZh = "Lux出品";
        private const string CreatorTextFallbackEn = "Luxcinder Presents";
        private const string TeamThanksTextKey = "Mods.Luxcinder.Menu.TeamThanks";
        private const string TeamThanksFallbackZh = "感谢支持Luxcinder模组\n感兴趣可以进QQ群了解更多实况和更新动态\n我们正在努力变得更好！\n---Luxcinder制作组";
        private const string TeamThanksFallbackEn = "Thanks for supporting Luxcinder.\nJoin our QQ group for updates and playthroughs.\nWe're working hard to get better!\n---Luxcinder Team";
        private const string QQTextKey = "Mods.Luxcinder.Menu.QQGroup";
        private const string QQTextFallbackZh = "Luxcinder开发交流QQ群号:646872537";
        private const string QQTextFallbackEn = "Luxcinder QQ Group: 646872537";
        private float _logoHoverTipAlpha;
        
        // 新增：记录上一帧的鼠标位置
        private Vector2 lastMousePosition = Vector2.Zero;
        
        // 独立背景切换系统
        private BackgroundTransitionSystem _backgroundTransitionSystem;
        // 标题切换系统
        private LogoTransitionSystem _logoTransitionSystem;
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

        public override Asset<Texture2D> Logo => _logoTextures[_currentLogoIndex];
        public override Asset<Texture2D> SunTexture => LuxTexture.InvisAsset.Texture;
        public override Asset<Texture2D> MoonTexture => LuxTexture.InvisAsset.Texture;

        public override ModSurfaceBackgroundStyle MenuBackgroundStyle => ModContent.GetInstance<NullSurfaceBackground>();
        public override void OnSelected()
        {
            // 初始化标题切换系统
            if (_logoTransitionSystem == null)
            {
                // 参数说明：
                // 1. 标题图片数组
                // 2. 过渡持续时间(帧) - 120帧(约2秒)
                _logoTransitionSystem = new LogoTransitionSystem(_logoTextures, 120);
            }
            
            // 初始化背景切换系统
            if (_backgroundTransitionSystem == null)
            {
                // 参数说明：
                // 1. 背景图片数组
                // 2. 切换间隔时间(秒) - 设为0(由内部逻辑控制)
                // 3. 过渡持续时间(帧) - 120帧(约2秒)
                _backgroundTransitionSystem = new BackgroundTransitionSystem(_backgroundTextures, 0f, 180);
            }
            
            Terraria.Audio.SoundEngine.PlaySound(new Terraria.Audio.SoundStyle("Luxcinder/Assets/MenuSounds/MainMenuSwitching"), new Microsoft.Xna.Framework.Vector2?(Main.screenPosition + new Microsoft.Xna.Framework.Vector2(Main.screenWidth / 2, Main.screenHeight / 2))); 
        }
            
		public override int Music => MusicLoader.GetMusicSlot(ModContent.GetInstance<LuxcinderModMenu>().Mod, "Assets/MenuSounds/MenuMusic/TheDeepSea");
        

        // 设置音乐音量 (1.0f是最大音量)


        private Asset<Texture2D> _backgroundTexture;
        private Asset<Texture2D> _cinderDustTexture;
        private Asset<Texture2D> _smokeTexture;
        
        private class BackgroundTransitionSystem
        {
            private readonly Asset<Texture2D>[] _textures;
            private int _currentIndex;
            private int _nextIndex;
            private float _transitionProgress;
            private readonly float _switchInterval;
            private readonly float _transitionDuration;

            public BackgroundTransitionSystem(Asset<Texture2D>[] textures, float switchInterval, float transitionDuration)
            {
                _textures = textures;
                _switchInterval = switchInterval;
                _transitionDuration = transitionDuration;
                _currentIndex = 0;
                _nextIndex = 1;
                _transitionProgress = 0f;
            }

            private float _staticTimer = 0f;
            
            public void Update()
            {
                // 如果处于静止状态
                if (_staticTimer > 0f)
                {
                    _staticTimer -= 1f / 60f; // 60FPS下每帧减少1/60秒
                    return;
                }
                
                // 执行过渡动画
                _transitionProgress += 1f / _transitionDuration;
                if (_transitionProgress >= 1f)
                {
                    _currentIndex = _nextIndex;
                    _nextIndex = (_nextIndex + 1) % _textures.Length;
                    _transitionProgress = 0f;
                    _staticTimer = 13f; // 设置8秒静止时间
                }
            }

            public void Draw(SpriteBatch spriteBatch)
            {
                Texture2D currentTexture = _textures[_currentIndex].Value;
                Texture2D nextTexture = _textures[_nextIndex].Value;

                Vector2 drawOffset = Vector2.Zero;
                float xScale = (float)Main.screenWidth / currentTexture.Width;
                float yScale = (float)Main.screenHeight / currentTexture.Height;
                float scale = Math.Max(xScale, yScale);

                spriteBatch.Draw(
                    currentTexture,
                    drawOffset,
                    null,
                    Color.White * (1f - _transitionProgress),
                    0f,
                    Vector2.Zero,
                    scale,
                    SpriteEffects.None,
                    0f
                );

                spriteBatch.Draw(
                    nextTexture,
                    drawOffset,
                    null,
                    Color.White * _transitionProgress,
                    0f,
                    Vector2.Zero,
                    scale,
                    SpriteEffects.None,
                    0f
                );
            }
        }
        
        private class LogoTransitionSystem
        {
            private readonly Asset<Texture2D>[] _textures;
            private int _currentIndex;
            private int _nextIndex;
            private float _transitionProgress;
            private readonly float _transitionDuration;
            private float _staticTimer = 0f;

            public LogoTransitionSystem(Asset<Texture2D>[] textures, float transitionDuration)
            {
                _textures = textures;
                _transitionDuration = transitionDuration;
                _currentIndex = 0;
                _nextIndex = 1;
                _transitionProgress = 0f;
            }

            public void Update()
            {
                // 如果处于静止状态
                if (_staticTimer > 0f)
                {
                    _staticTimer -= 1f / 60f;
                    return;
                }
                
                // 执行过渡动画
                _transitionProgress += 1f / _transitionDuration;
                if (_transitionProgress >= 1f)
                {
                    _currentIndex = _nextIndex;
                    _nextIndex = (_nextIndex + 1) % _textures.Length;
                    _transitionProgress = 0f;
                    _staticTimer = 8f; // 8秒静止时间
                }
            }

            public void Draw(SpriteBatch spriteBatch, Vector2 center, float rotation, float scale, Color color)
            {
                Texture2D currentTexture = _textures[_currentIndex].Value;
                Texture2D nextTexture = _textures[_nextIndex].Value;

                spriteBatch.Draw(
                    currentTexture,
                    center,
                    null,
                    color * (1f - _transitionProgress),
                    rotation,
                    new Vector2(currentTexture.Width / 2f, currentTexture.Height / 2f),
                    scale,
                    SpriteEffects.None,
                    0f
                );

                spriteBatch.Draw(
                    nextTexture,
                    center,
                    null,
                    color * _transitionProgress,
                    rotation,
                    new Vector2(nextTexture.Width / 2f, nextTexture.Height / 2f),
                    scale,
                    SpriteEffects.None,
                    0f
                );
            }

            public Asset<Texture2D> CurrentLogo => _textures[_currentIndex];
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
                this.RequestModRelativeTexture("MenuTitle2")
            };
            _currentBackgroundIndex = 0;
            _backgroundTexture = _backgroundTextures[_currentBackgroundIndex];
            _cinderDustTexture = this.RequestModRelativeTexture("MenuParticle1");
            _smokeTexture = this.RequestModRelativeTexture("MenuSmoke");
            MusicLoader.AddMusic(this.Mod, "Assets/MenuSounds/MenuMusic/TheDeepSea");
      }

        public override bool PreDrawLogo(SpriteBatch spriteBatch, ref Vector2 logoDrawCenter, ref float logoRotation, ref float logoScale, ref Color drawColor)
        {
            // 更新背景切换系统
            _backgroundTransitionSystem.Update();

            // 绘制背景
            _backgroundTransitionSystem.Draw(spriteBatch);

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

            // 更新标题切换系统
            _logoTransitionSystem.Update();
            
            // 计算标题绘制位置
            float verticalOffset = (float)Math.Sin(Main.GlobalTimeWrappedHourly * 0.5f) * 15f;
            float horizontalOffset = (float)Math.Cos(Main.GlobalTimeWrappedHourly * 0.3f) * 3.9f;
            Vector2 drawPos = new Vector2(Main.screenWidth / 2f + horizontalOffset, 120f + verticalOffset);

            Texture2D logoTex = null;
            try { logoTex = _logoTransitionSystem.CurrentLogo.Value; } catch { }

            if (logoTex != null)
            {
                const float baseScale = 1.6f;

                Vector2 mouseScreen = Main.MouseScreen;
                Vector2 logoCenterScreen;
                try { logoCenterScreen = Vector2.Transform(drawPos, Main.UIScaleMatrix); }
                catch { logoCenterScreen = drawPos; }

                float sx = MathF.Abs(Main.UIScaleMatrix.M11);
                float sy = MathF.Abs(Main.UIScaleMatrix.M22);
                if (sx <= 0.0001f) sx = 1f;
                if (sy <= 0.0001f) sy = 1f;

                Rectangle logoRect = GetCenteredRect(logoCenterScreen, logoTex.Width * baseScale * sx, logoTex.Height * baseScale * sy, pad: 10f);
                bool hoveringLogo = logoRect.Contains(mouseScreen.ToPoint());
                _logoHoverTipAlpha = MathHelper.Lerp(_logoHoverTipAlpha, hoveringLogo ? 1f : 0f, 0.12f);
            }
            else
            {
                _logoHoverTipAlpha = MathHelper.Lerp(_logoHoverTipAlpha, 0f, 0.12f);
            }
            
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
                _logoTransitionSystem.Draw(spriteBatch, drawPos, 0f, glowScale * 1.2f, outerGlow);
                // 内光晕
                _logoTransitionSystem.Draw(spriteBatch, drawPos, 0f, glowScale, innerGlow);
            }
            
            // 第二通道: 边缘发光效果
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Main.UIScaleMatrix);
            for (int k = 0; k < 3; k++) {
                float edgeScale = 1.6f + 0.05f * k;
                Color edgeColor = new Color(200, 100, 255, 120) * (0.7f - 0.2f * k);
                _logoTransitionSystem.Draw(spriteBatch, drawPos, 0f, edgeScale, edgeColor);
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
            _logoTransitionSystem.Draw(spriteBatch, drawPos + new Vector2(2f, 2f), 0f, 1.6f, Color.Black * 0.5f);
            
            // 绘制主标题
            _logoTransitionSystem.Draw(spriteBatch, drawPos, 0f, 1.6f, Color.White);
            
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

            // 在左上角添加自定义文本
            // 多行文本内容
            if (_logoHoverTipAlpha > 0.02f && logoTex != null)
                DrawHoverTooltip(spriteBatch, drawPos, logoTex, 1.6f, _logoHoverTipAlpha);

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

            // 在右上角绘制QQ群号
            string qqText = GetMenuText(QQTextKey, QQTextFallbackZh, QQTextFallbackEn);
            Vector2 qqSize = FontAssets.MouseText.Value.MeasureString(qqText);
            Vector2 qqPos = new Vector2(Main.screenWidth - qqSize.X - 20, 20);
            Color qqColor = Color.HotPink;
            
            // 绘制文本
            spriteBatch.DrawString(FontAssets.MouseText.Value, qqText, qqPos, qqColor);
            
            // 生成粉色粒子效果
            if (Main.rand.NextBool(3)) {
                Vector2 particlePos = qqPos + new Vector2(
                    Main.rand.NextFloat(0, qqSize.X * 2),  // 向右移动一整个效果图距离
                    Main.rand.NextFloat(0, qqSize.Y));
                
                int lifetime = Main.rand.Next(30, 60);
                float depth = Main.rand.NextFloat(1f, 2f);
                Vector2 velocity = new Vector2(
                    Main.rand.NextFloat(-1f, 1f), 
                    Main.rand.NextFloat(-1f, 1f));
                
                // 使用粉色粒子，带透明度变化
                Color particleColor = Color.Lerp(Color.White, new Color(200, 180, 255), Main.rand.NextFloat(0.3f));
                particleColor *= 0.8f;
                
                Cinders.Add(new Cinder(lifetime, Cinders.Count, depth, particleColor, particlePos, velocity));
            }

            return false;
        }

        private static Rectangle GetCenteredRect(Vector2 center, float width, float height, float pad)
        {
            width = MathF.Max(1f, width + pad * 2f);
            height = MathF.Max(1f, height + pad * 2f);

            int w = (int)MathF.Round(width);
            int h = (int)MathF.Round(height);

            int x = (int)MathF.Round(center.X - w * 0.5f);
            int y = (int)MathF.Round(center.Y - h * 0.5f);

            return new Rectangle(x, y, w, h);
        }

        private static void DrawHoverTooltip(SpriteBatch spriteBatch, Vector2 logoCenter, Texture2D logoTex, float logoScale, float alpha01)
        {
            alpha01 = MathHelper.Clamp(alpha01, 0f, 1f);
            if (alpha01 <= 0.001f)
                return;

            string text = GetMenuText(TeamTipsTextKey, TeamTipsFallbackZh, TeamTipsFallbackEn);

            DynamicSpriteFont font = FontAssets.MouseText.Value;
            const float textScale = 0.9f;
            const float pad = 12f;
            const float lineGap = 2f;

            Vector2 uiMax = GetUIScreenSizeUI();
            float maxTextWidth = MathF.Min(520f, MathF.Max(240f, uiMax.X - 80f));

            List<string> lines = WrapTextByChars(font, text, maxTextWidth, textScale);
            if (lines.Count == 0)
                return;

            float maxLineW = 0f;
            for (int i = 0; i < lines.Count; i++)
            {
                float w = font.MeasureString(lines[i]).X * textScale;
                if (w > maxLineW)
                    maxLineW = w;
            }

            float panelW = MathF.Min(maxTextWidth, maxLineW) + pad * 2f;
            float panelH = lines.Count * (font.LineSpacing * textScale) + (lines.Count - 1) * lineGap + pad * 2f;

            float logoH = logoTex.Height * logoScale;
            Vector2 panelPos = logoCenter + new Vector2(-panelW * 0.5f, logoH * 0.5f + 18f);

            panelPos.X = MathHelper.Clamp(panelPos.X, 12f, uiMax.X - panelW - 12f);
            panelPos.Y = MathHelper.Clamp(panelPos.Y, 12f, uiMax.Y - panelH - 12f);

            Rectangle panel = new Rectangle(
                (int)MathF.Round(panelPos.X),
                (int)MathF.Round(panelPos.Y),
                (int)MathF.Round(panelW),
                (int)MathF.Round(panelH));

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Color bg = new Color(18, 14, 20) * (0.86f * alpha01);
            Color border = new Color(255, 214, 90) * (0.95f * alpha01);
            Color textColor = Color.White * alpha01;
            Color shadow = Color.Black * (0.65f * alpha01);

            spriteBatch.Draw(pixel, panel, bg);
            DrawRectBorder(spriteBatch, pixel, panel, border, thickness: 2);

            Vector2 cursor = new Vector2(panel.X + pad, panel.Y + pad);
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                if (line.Length > 0)
                {
                    spriteBatch.DrawString(font, line, cursor + new Vector2(1f, 1f), shadow, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
                    spriteBatch.DrawString(font, line, cursor, textColor, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
                }
                cursor.Y += font.LineSpacing * textScale + lineGap;
            }
        }

        private static string GetMenuText(string key, string zhFallback, string enFallback)
        {
            string value = Language.GetTextValue(key);
            if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
                return Language.ActiveCulture.Name.StartsWith("zh") ? zhFallback : enFallback;

            return value;
        }

        private static Vector2 GetUIScreenSizeUI()
        {
            Vector2 screen = new Vector2(Main.screenWidth, Main.screenHeight);
            try
            {
                Matrix inv = Matrix.Invert(Main.UIScaleMatrix);
                return Vector2.Transform(screen, inv);
            }
            catch
            {
                float uiScale = Main.UIScale;
                if (uiScale <= 0f)
                    uiScale = 1f;

                return screen / uiScale;
            }
        }

        private static List<string> WrapTextByChars(DynamicSpriteFont font, string text, float maxWidth, float scale)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(text))
                return result;

            text = text.Replace("\r\n", "\n");
            string[] paragraphs = text.Split('\n');
            for (int p = 0; p < paragraphs.Length; p++)
            {
                string para = paragraphs[p] ?? string.Empty;
                if (para.Length == 0)
                {
                    result.Add(string.Empty);
                    continue;
                }

                string line = string.Empty;
                for (int i = 0; i < para.Length; i++)
                {
                    char ch = para[i];
                    string next = line.Length == 0 ? ch.ToString() : (line + ch);
                    float w = font.MeasureString(next).X * scale;
                    if (w > maxWidth && line.Length > 0)
                    {
                        result.Add(line);
                        line = ch.ToString();
                    }
                    else
                    {
                        line = next;
                    }
                }

                if (line.Length > 0)
                    result.Add(line);
            }

            // Trim trailing empty lines.
            for (int i = result.Count - 1; i >= 0; i--)
            {
                if (result[i].Length != 0)
                    break;
                result.RemoveAt(i);
            }

            return result;
        }

        private static void DrawRectBorder(SpriteBatch sb, Texture2D pixel, Rectangle rect, Color color, int thickness)
        {
            thickness = Math.Max(1, thickness);

            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
            sb.Draw(pixel, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
        }
    }



}
