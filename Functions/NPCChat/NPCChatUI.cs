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
            }
        }

        public override void OnDeactivate()
        {
            _isActive = false;
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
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

                _backgroundPanel.Left.Set(npcUIPos.X - backgroundSize.Width / 2, 0f);
                _backgroundPanel.Top.Set(npcUIPos.Y + DialogueOffsetFromNPC, 0f);


                var currentLeft = npcUIPos.X - backgroundSize.Width / 2;
                _npcIconImage.Left.Set(currentLeft, 0);
                _npcIconImage.Top.Set(npcUIPos.Y + DialogueOffsetFromNPC - avatarSize.Height - itemMargin, 0f);
                _npcIconImage.NormalizedOrigin = Vector2.One * 0.5f;

                currentLeft += avatarSize.Width / 2 + barSize.Width / 2 + itemMargin;

                _npcBarImage.Left.Set(currentLeft, 0f);
                _npcBarImage.Top.Set(npcUIPos.Y + DialogueOffsetFromNPC - barSize.Height - itemMargin, 0f);
                _npcBarImage.NormalizedOrigin = Vector2.Zero;

                _npcNameUI.SetText(targetNPC.GivenOrTypeName);
                _npcNameUI.Left.Set(currentLeft + 32, 0f);
                _npcNameUI.Top.Set(npcUIPos.Y + +DialogueOffsetFromNPC - nameBarSize.Height - itemMargin, 0f);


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

            if (!string.IsNullOrEmpty(page.AvatarTexturePath))
            {
                _npcIconImage.SetImage(ModContent.Request<Texture2D>(page.AvatarTexturePath));
            }
            else
            {
                _npcIconImage.SetImage(TextureAssets.NpcHead[NPCHeadID.Guide]);
            }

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
