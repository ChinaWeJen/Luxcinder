using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UISystem.UICore;
using Luxcinder.Functions.UISystem.UINodes;
using Luxcinder.Functions.UISystem.UINodes.Layout;
using Luxcinder.Functions.UISystem.Utils;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.UI;
using Terraria.UI;

namespace Luxcinder.Functions.NPCChat
{
    public enum NPCDialogState
    {
        CLOSED,
        ACTIVE
    }

    /// <summary>
    /// NPC对话UI状态，负责渲染和交互逻辑
    /// </summary>
    public class NPCDialogUIState : LuxUIState
    {
        // =============== UI 布局常量 (Layout Constants) ===============
        private const int PanelPadding = 32;
        private const int PanelMinHeight = 200;
        private const int PanelFixedWidth = 500;
        private const int TextLineHeight = 30;
        private const int DialogueOffsetFromNPC = 46;
        private const int NpcIconWidth = 92;
        private const int NpcIconHeight = 118;
        private const int NpcNameLeftOffset = 132;
        private const int NpcBarLeftOffset = 92;
        private const int NpcBarTopOffset = 5;
        private const int NpcNameTopOffset = 5;
        private const int NpcIconTopOffsetScreen = 50;
        private const int NextStepButtonOffset = 16;
        private const float OptionSplitRatio = 0.1f;
        private const int OptionHeight = 30;

        // =============== 动画帧数常量 (Animation Constants) ===============
        private const int NextStepNormalFrames = 1;
        private const int NextStepHoverFrames = 7;
        private const int TypewriterCharStep = 2; // 每次更新显示的字符数

        // =============== UI动画参数 (UI Animation Parameters) ===============
        private const float FADE_IN_DURATION = 0.6f; // 淡入动画持续时间（秒）- 增加到0.6秒
        private const float FADE_OUT_DURATION = 0.4f; // 淡出动画持续时间（秒）- 增加到0.4秒
        private const float SLIDE_DOWN_DISTANCE = 30f; // 向下滑动距离（像素）- 增加到30像素
        private const float BOUNCE_AMPLITUDE = 5f; // 弹跳幅度（像素）- 增加到5像素
        private const float BOUNCE_FREQUENCY = 6f; // 弹跳频率 - 降低到6Hz
        private const float BOUNCE_DECAY = 3f; // 弹跳衰减速度 - 降低到3，持续更久

        // =============== 音效参数常量 (Sound Constants) ===============
        private const float TypingSoundVolume = 0.9f;
        private const float TypingSoundPitchVariance = 0.2f;
        private const int TypingSoundMaxInstances = 3;

        private LuxUIPanel _backgroundPanel;
        private LuxUIFramedImage _nextStepButton;
        private LuxUIText _mainTextUI;
        private LuxUIVertialAlign _contentContainer; // 垂直布局容器，原 luxUIVertialAlign
        private LuxUIVertialAlign _optionsHanger;    // 选项容器

        private LuxUIText _npcNameUI;
        private LuxUIImage _npcBarImage; // 目前是月亮图
        private LuxUIImage _npcIconImage; // NPC 头像图

        private Func<string> _avatarTexturePathFunc;
        private string _lastAvatarTexturePath;

        private Asset<Texture2D> _texture_Moon;
        private Asset<Texture2D> _texture_Gem;
        private Asset<Texture2D> _texture_NextStep;
        private Asset<Texture2D> _texture_NextStep_Hover;
        private SoundStyle _sound_Typing;

        private int _typewriterCharCount = 0;
        private int _updateCounter = 0;
        private string _lastText = "";
        private string _currentText = "";
        private List<string> _options = new List<string>();
        private bool _isActive;
        private NPC _targetNPC;
        private int _chosenOption;

        private int _typingInterval;
        private List<string> _wrappedText = new List<string>(); // 修正拼写: warpped -> wrapped
        private BasicDebugDrawer _debugDrawer;

        // =============== 动画状态变量 (Animation State Variables) ===============
        private float _alpha = 0f; // 当前透明度
        private float _animationTimer = 0f; // 动画计时器
        private float _slideOffset = 0f; // 滑动偏移量
        private bool _isAnimating = false; // 是否正在动画中
        private float _targetAlpha = 0f; // 目标透明度
        private float _bouncePhase = 0f; // 弹跳相位

        public NPC TargetNPC
        {
            get => _targetNPC;
            set => _targetNPC = value;
        }

        public bool IsReady
        {
            get
            {
                return _typewriterCharCount >= _currentText.Length;
            }
        }

        public int GetAndClearChosenOption()
        {
            int result = _chosenOption;
            _chosenOption = -1;
            return result;
        }

        public override void OnInitialize()
        {
            Main.QueueMainThreadAction(() =>
            {
                // 初始化调试绘制器
                _debugDrawer = new BasicDebugDrawer(Main.graphics.GraphicsDevice);
            });
            InitializeResources();

            // 初始化背景面板
            _backgroundPanel = new LuxUIPanel(this.RequestModRelativeTexture("Images/TextBackground"), PanelPadding, PanelPadding, PanelPadding, PanelPadding);
            _backgroundPanel.PaddingTop = PanelPadding;
            _backgroundPanel.PaddingBottom = PanelPadding;
            _backgroundPanel.PaddingLeft = PanelPadding;
            _backgroundPanel.PaddingRight = PanelPadding;
            _backgroundPanel.MinHeight.Set(PanelMinHeight, 0);
            _backgroundPanel.Height.SetAuto(true);

            // 初始化内容容器
            _contentContainer = new LuxUIVertialAlign();
            _contentContainer.Width.Set(0, 1f);
            _contentContainer.Height.SetAuto(true);
            _backgroundPanel.AddChild(_contentContainer);

            // 初始化下一步按钮
            _nextStepButton = new LuxUIFramedImage(_texture_NextStep, 1, 6);
            _nextStepButton.NormalizedOrigin = Vector2.One * 0.5f;
            _nextStepButton.OnMouseOver += _nextStepButton_OnMouseOver;
            _nextStepButton.OnMouseOut += _nextStepButton_OnMouseOut;
            _nextStepButton.OnLeftClick += _nextStepButton_OnLeftClick;

            // 初始化主文本
            _mainTextUI = new LuxUIText("");
            _mainTextUI.TextLayout = TextLayout.AutoWrap;
            _mainTextUI.Width.Set(0, 1);
            _contentContainer.AddChild(_mainTextUI);

            // 初始化选项容器
            _optionsHanger = new LuxUIVertialAlign();
            _optionsHanger.Width.Set(0, 1f);
            _optionsHanger.Height.SetAuto(true);
            _optionsHanger.MarginTop = 20;
            _contentContainer.AddChild(_optionsHanger);

            // 添加子元素到背景面板
            _backgroundPanel.AddChild(_nextStepButton);
            _nextStepButton.Left.Set(-NextStepButtonOffset, 1f);
            _nextStepButton.Top.Set(-NextStepButtonOffset, 1f);

            _npcNameUI = new LuxUIText("");
            _npcBarImage = new LuxUIImage(_texture_Moon);
            _npcIconImage = new LuxUIImage(_texture_NextStep);
            _npcIconImage.AllowResizingDimensions = false;
            _npcIconImage.Width.Set(NpcIconWidth, 0);
            _npcIconImage.Height.Set(NpcIconHeight, 0);

            base.AddChild(_backgroundPanel);
            base.AddChild(_npcNameUI);
            base.AddChild(_npcBarImage);
            base.AddChild(_npcIconImage);
        }

        private void _nextStepButton_OnMouseOut(LuxUIMouseEvent evt, LuxUIContainer listeningElement)
        {
            _nextStepButton.SetImage(_texture_NextStep);
            _nextStepButton.Frames = NextStepNormalFrames;
        }

        private void _nextStepButton_OnMouseOver(LuxUIMouseEvent evt, LuxUIContainer listeningElement)
        {
            _nextStepButton.SetImage(_texture_NextStep_Hover);
            _nextStepButton.Frames = NextStepHoverFrames;
        }

        private void _nextStepButton_OnLeftClick(LuxUIMouseEvent evt, LuxUIContainer listeningElement)
        {
            if (IsReady)
            {
                _chosenOption = 0;
            }
        }

        private void InitializeResources()
        {
            string relativePath = AssetExtensions.GetModRelativePathFull<NPCDialogLayer>();
            _texture_Moon = ModContent.Request<Texture2D>($"{relativePath}/Images/Moon");
            _texture_Gem = ModContent.Request<Texture2D>($"{relativePath}/Images/Gem");
            _texture_NextStep = ModContent.Request<Texture2D>($"{relativePath}/Images/NextStep");
            _texture_NextStep_Hover = ModContent.Request<Texture2D>($"{relativePath}/Images/NextStep_Hover");
            _sound_Typing = new SoundStyle($"{relativePath}/Sounds/对话音效")
            {
                Volume = TypingSoundVolume,
                PitchVariance = TypingSoundPitchVariance,
                MaxInstances = TypingSoundMaxInstances,
            };
        }

        public override void OnActivate()
        {
            if (!_isActive)
            {
                // 从休眠到唤起，清空状态
                _typewriterCharCount = 0;
                _chosenOption = -1;
                _isActive = true;

                // 启动淡入动画
                _targetAlpha = 1f;
                _animationTimer = 0f;
                _slideOffset = -SLIDE_DOWN_DISTANCE;
                _bouncePhase = 0f;
                _isAnimating = true;
            }
        }

        public override void OnDeactivate()
        {
            _isActive = false;

            // 启动淡出动画
            _targetAlpha = 0f;
            _animationTimer = 0f;
            _isAnimating = true;
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            // 动态头像：允许每帧更新（可用于“协程式”随时间变化的头像）
            if (_avatarTexturePathFunc != null)
            {
                UpdateAvatarTexture(null);
            }

            // 更新动画状态
            UpdateAnimation(gameTime);

            // 如果NPC对话框处于活动状态，更新UI位置
            if (Main.LocalPlayer.talkNPC != -1)
            {
                NPC targetNPC = Main.npc[Main.LocalPlayer.talkNPC];
                _backgroundPanel.Width.Set(PanelFixedWidth, 0);

                // 计算面板高度: 文本行数 * 行高 + 选项数 * 选项高度 + 额外间距
                int textHeight = TextLineHeight * _wrappedText.Count + Math.Max(1, _options.Count) * OptionHeight + TextLineHeight;
                _backgroundPanel.Height.Set(Math.Max(PanelMinHeight, textHeight), 0);

                var backgroundSize = _backgroundPanel.GetDimensions();
                var avatarSize = _npcIconImage.GetDimensions();
                var barSize = _npcBarImage.GetDimensions();
                var nameBarSize = _npcNameUI.GetDimensions();
                var itemMargin = 8;

                // 将NPC在Game View中的位置转换到UI坐标下
                Vector2 npcScreenPos = targetNPC.Center - Main.screenPosition;
                Vector2 npcUIPos = Vector2.Transform(npcScreenPos, Main.GameViewMatrix.ZoomMatrix);
                // 现在 npcUIPos 就是UI坐标，可以用于UI元素定位
                npcUIPos = Vector2.Transform(npcUIPos, Matrix.Invert(Main.UIScaleMatrix));

                // 应用动画偏移
                float animatedTop = npcUIPos.Y + DialogueOffsetFromNPC + _slideOffset;

                _backgroundPanel.Left.Set(npcUIPos.X - backgroundSize.Width / 2, 0f);
                _backgroundPanel.Top.Set(animatedTop, 0f);


                var currentLeft = npcUIPos.X - backgroundSize.Width / 2;
                _npcIconImage.Left.Set(currentLeft, 0);
                _npcIconImage.Top.Set(animatedTop - avatarSize.Height - itemMargin, 0f);
                _npcIconImage.NormalizedOrigin = Vector2.One * 0.5f;

                currentLeft += avatarSize.Width / 2 + barSize.Width / 2 + itemMargin;

                _npcBarImage.Left.Set(currentLeft, 0f);
                _npcBarImage.Top.Set(animatedTop - barSize.Height - itemMargin, 0f);
                _npcBarImage.NormalizedOrigin = Vector2.Zero;

                _npcNameUI.SetText(targetNPC.GivenOrTypeName);
                _npcNameUI.Left.Set(currentLeft + 32, 0f);
                _npcNameUI.Top.Set(animatedTop - nameBarSize.Height - itemMargin, 0f);


                bool canShowNextStep = IsReady && _options.Count == 0;
                _nextStepButton.Visible = canShowNextStep;
                _optionsHanger.SetVisibleRecursive(IsReady);
                _nextStepButton.IgnoresMouseInteraction = !(canShowNextStep);

                if (_backgroundPanel.IsMouseHovering)
                {
                    Main.LocalPlayer.mouseInterface = true;
                }
            }

            // 打字机效果更新
            if (_typewriterCharCount < _currentText.Length)
            {
                _updateCounter++;
                if (_updateCounter >= _typingInterval)
                {
                    _typewriterCharCount += TypewriterCharStep;
                    _typewriterCharCount = Math.Min(_typewriterCharCount, _currentText.Length);
                    _updateCounter = 0;

                    // 播放打字机音效
                    SoundEngine.PlaySound(_sound_Typing, _targetNPC.Center);
                }
            }

            // 更新主文本UI
            _mainTextUI.SetText(_currentText.Substring(0, Math.Min(_typewriterCharCount, _currentText.Length)));
        }

        public override void Draw(SpriteBatchX spriteBatch)
        {
            base.Draw(spriteBatch);
            //_debugDrawer.Begin(Main.UIScaleMatrix);
            //DrawDebugHitbox(_debugDrawer, true);
            //_debugDrawer.End();
        }

        public void SetPage(NPCChatPage page)
        {
            _currentText = page.Text;
            if (_currentText != _lastText)
            {
                if (page.ImmediateShow)
                {
                    _typewriterCharCount = _currentText.Length; // 立即显示全部文本
                }
                else
                {
                    _typewriterCharCount = 0; // 重置打字机计数
                }
                _updateCounter = 0; // 重置更新时间
                _chosenOption = -1;
                _lastText = _currentText; // 更新最后的文本

            }

            _avatarTexturePathFunc = page.AvatarTexturePathFunc;
            _lastAvatarTexturePath = null;
            UpdateAvatarTexture(page);

            // 将此处改为列表里的所有元素的字符串相等
            if (!(_options?.SequenceEqual(page.Options ?? new List<string>()) ?? (page.Options == null)))
            {
                _options = page.Options ?? new List<string>();
                ResetOptionsUI();
            }

            _typingInterval = page.TypewriterTypeInterval;
        }

        private void ResetOptionsUI()
        {
            _optionsHanger.ClearChildren();

            if (_options.Count == 0)
            {
                return;
            }

            int index = 0;
            foreach (var option in _options)
            {
                var uiIcon = new LuxUIImage(_texture_Gem);
                var uiText = new LuxUIText(option);
                uiText.GfxOffset = new Vector2(0, 4f);
                uiText.TextLayout = TextLayout.Inline;
                int capturedIndex = index;
                uiText.OnLeftClick += (evt, ui) =>
                {
                    _chosenOption = capturedIndex;
                };
                uiText.OnMouseOver += (evt, ui) =>
                {
                    uiText.TextColor = Color.Yellow;
                };
                uiText.OnMouseOut += (evt, ui) =>
                {
                    uiText.TextColor = Color.White;
                };

                var alignBox = new LuxUIHorizontalSplit(OptionSplitRatio, new LuxUIAnchor(uiIcon, Vector2.One * 0.5f, Vector2.One * 0.5f),
                    new LuxUIAnchor(uiText, new Vector2(0, 0.5f), new Vector2(0, 0.5f)));
                alignBox.Height.Set(OptionHeight, 0);
                alignBox.Width.Set(0, 1);
                _optionsHanger.AddChild(alignBox);
                index++;
            }
        }

        private void UiText_OnMouseOver(LuxUIMouseEvent evt, LuxUIContainer listeningElement) => throw new NotImplementedException();

        public void Reset()
        {
            _typewriterCharCount = 0;
            _lastText = "";
            _updateCounter = 0;
            _avatarTexturePathFunc = null;
            _lastAvatarTexturePath = null;
        }

        private void UpdateAvatarTexture(NPCChatPage page)
        {
            string path = null;

            if (_avatarTexturePathFunc != null)
            {
                try
                {
                    path = _avatarTexturePathFunc.Invoke();
                }
                catch
                {
                    path = null;
                }
            }

            if (string.IsNullOrEmpty(path))
            {
                path = page?.AvatarTexturePath;
            }

            if (string.IsNullOrEmpty(path))
            {
                if (_lastAvatarTexturePath != "__default__")
                {
                    _npcIconImage.SetImage(TextureAssets.NpcHead[NPCHeadID.Guide]);
                    _lastAvatarTexturePath = "__default__";
                }

                return;
            }

            if (path == _lastAvatarTexturePath)
            {
                return;
            }

            _npcIconImage.SetImage(ModContent.Request<Texture2D>(path));
            _lastAvatarTexturePath = path;
        }

        /// <summary>
        /// 更新动画状态（淡入淡出、滑动、弹跳效果）
        /// </summary>
        private void UpdateAnimation(GameTime gameTime)
        {
            if (!_isAnimating)
                return;

            float deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;
            _animationTimer += deltaTime;

            // 计算目标透明度
            float target = _isActive ? 1f : 0f;
            float duration = _isActive ? FADE_IN_DURATION : FADE_OUT_DURATION;

            // 缓动函数：EaseOutQuart - 更加柔和的缓动曲线
            float progress = Math.Min(_animationTimer / duration, 1f);
            float easedProgress = 1f - (float)Math.Pow(1f - progress, 4f);

            // 更新透明度 - 确保在30%进度时几乎透明
            if (_isActive)
            {
                // 淡入：使用指数缓动，前期慢后期快
                // 30%时 (0.3) 的 easedProgress 约为 0.08，alpha 约为 0.08（几乎透明）
                // 70%时 (0.7) 的 easedProgress 约为 0.24，alpha 约为 0.24（半透明）
                // 100%时达到完全不透明
                _alpha = easedProgress;
            }
            else
            {
                // 淡出：更平滑的淡出
                _alpha = MathHelper.Lerp(1f, 0f, easedProgress);
            }

            // 更新滑动偏移（从上到下的滑入效果）
            if (_isActive)
            {
                // 淡入时：从上方滑入，带有柔和弹跳效果
                _slideOffset = MathHelper.Lerp(-SLIDE_DOWN_DISTANCE, 0f, easedProgress);

                // 添加柔和弹跳 - 持续时间更长
                if (_animationTimer < FADE_IN_DURATION * 0.8f) // 弹跳持续80%的时间
                {
                    float bounce = (float)Math.Sin(_bouncePhase * BOUNCE_FREQUENCY) *
                                  BOUNCE_AMPLITUDE *
                                  (float)Math.Exp(-_bouncePhase * BOUNCE_DECAY);
                    _slideOffset += bounce;
                    _bouncePhase += deltaTime;
                }
                else
                {
                    _bouncePhase = 0f;
                }
            }
            else
            {
                // 淡出时：柔和向下移出
                _slideOffset = MathHelper.Lerp(0f, SLIDE_DOWN_DISTANCE * 0.6f, easedProgress);
            }

            // 检查动画是否完成
            if (_animationTimer >= duration)
            {
                _isAnimating = false;
                _alpha = target;
                _slideOffset = _isActive ? 0f : SLIDE_DOWN_DISTANCE * 0.6f;
                _bouncePhase = 0f;
            }

            // 应用透明度到UI元素
            ApplyAlphaToUI();
        }

        /// <summary>
        /// 应用透明度到所有UI元素
        /// </summary>
        private void ApplyAlphaToUI()
        {
            if (_backgroundPanel != null)
            {
                _backgroundPanel.Alpha = _alpha;
            }

            if (_npcIconImage != null)
            {
                _npcIconImage.Color = Color.White * _alpha;
            }

            if (_npcBarImage != null)
            {
                _npcBarImage.Color = Color.White * _alpha;
            }

            if (_npcNameUI != null)
            {
                _npcNameUI.TextColor = Color.White * _alpha;
            }

            if (_mainTextUI != null)
            {
                _mainTextUI.TextColor = Color.White * _alpha;
            }

            if (_nextStepButton != null)
            {
                _nextStepButton.Color = Color.White * _alpha;
            }

            // 选项的透明度会随着整体淡入淡出变化
            if (_optionsHanger != null && _optionsHanger.Children != null)
            {
                foreach (var child in _optionsHanger.Children)
                {
                    ApplyAlphaToContainer(child, _alpha);
                }
            }
        }

        /// <summary>
        /// 递归应用透明度到容器及其子元素
        /// </summary>
        private void ApplyAlphaToContainer(LuxUIContainer container, float alpha)
        {
            if (container == null)
                return;

            // 注意：这里不能用“当前颜色 * alpha”去累乘。
            // Update() 每帧都会调用 ApplyAlphaToUI()，如果累乘会导致 alpha 指数衰减，
            // 进而出现“文字几乎看不见/只有悬停改色后才短暂可见”的现象。

            if (container is LuxUIText textElement)
            {
                // 选项文字仅需要整体透明度控制；悬停变色仍然通过 OnMouseOver/Out 来做。
                // 不要逐帧叠乘 alpha；直接用“目标颜色 * alpha”覆盖即可。
                // 这里的基底色固定为白色（和 ResetOptionsUI 的默认一致），这样不会出现黑字。
                textElement.TextColor = Color.White * alpha;
            }
            else if (container is LuxUIImage imageElement)
            {
                // 图标通常也应为白色基底（与之前的 Color.White * alpha 行为一致）。
                imageElement.Color = Color.White * alpha;
            }
            else if (container is LuxUIPanel panelElement)
            {
                panelElement.Alpha = alpha;
            }

            if (container.Children != null)
            {
                foreach (var child in container.Children)
                {
                    ApplyAlphaToContainer(child, alpha);
                }
            }
        }
    }

    /// <summary>
    /// NPC对话图层，管理UI状态的激活与绘制
    /// </summary>
    public class NPCDialogLayer
    {
        private LuxUI _userInterface;
        private NPCDialogUIState _npcChatUI;

        public NPCDialogLayer()
        {
            _userInterface = new LuxUI();
            _npcChatUI = new NPCDialogUIState();
            _npcChatUI.Initialize();
        }

        public void Activate(NPC npc)
        {
            _npcChatUI.TargetNPC = npc;
            _userInterface.SetState(_npcChatUI);
        }

        public int GetAndClearChosenOption()
        {
            return _npcChatUI.GetAndClearChosenOption();
        }

        public bool IsReady => _npcChatUI.IsReady;


        public void Update(GameTime gameTime)
        {
            _userInterface.Update(gameTime);
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            _userInterface.Draw(spriteBatch, Main._drawInterfaceGameTime);

        }

        public void SetPage(NPCChatPage pageInfo)
        {
            _npcChatUI.SetPage(pageInfo);
        }
        public void Deactivate()
        {
            _userInterface.SetState(null);
            _npcChatUI.Deactivate();
            Main.LocalPlayer.mouseInterface = false;
        }
    }
}
