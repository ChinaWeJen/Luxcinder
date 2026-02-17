using System;
using Luxcinder.Core.Renderer;
using Luxcinder.Content.Players;
using Luxcinder.Functions.MissionSystem;
using Luxcinder.Functions.UISystem.UICore;
using Luxcinder.Functions.UISystem.UINodes;
using Luxcinder.Functions.UISystem.UINodes.Layout;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Microsoft.Xna.Framework.Input;

namespace Luxcinder.Functions.NPCChat2.UI;

/// <summary>
/// “自定义取名”弹窗：用于让希娅在对话中称呼玩家。
/// - 纯客户端：不影响任务/剧情同步（世界共享任务不需要知道每个玩家的称呼）。
/// - 支持中文/英文：使用 Main.GetInputText 走 Terraria 自带的 IME/输入链路。
/// </summary>
public static class PlayerNamePromptOverlay
{
    private const float PanelWidth = 640f;
    private const float PanelPadding = 22f;
    private const float InputBoxHeight = 54f;

    private const int MaxNameLength = 24;

    private static LuxUI _ui;
    private static PlayerNamePromptUIState _state;

    private static bool _isOpen;
    private static PromptCloseBehavior _closeBehavior;
    private static bool _openedThisDialogueSession;

    public static bool IsOpen => _isOpen;

    private enum PromptCloseBehavior
    {
        /// <summary>关闭后不推进对话，只是恢复对话 UI。</summary>
        ResumeOnly,
        /// <summary>关闭后推进到下一段（用于脚本内的“问名字”段落）。</summary>
        ContinueDialogue
    }

    public static void ResetDialogueSession()
    {
        _openedThisDialogueSession = false;
    }

    public static bool TryAutoOpenForSiayDialogueStart()
    {
        // 每次与希娅对话“开始”时：若已进入第二阶段任务链且玩家还没确认名字，就弹一次（直到确认）。
        if (_openedThisDialogueSession)
            return false;

        if (!Runtime.DialogueAPI.IsActive || Runtime.DialogueAPI.TargetNPC == null)
            return false;

        if (Main.netMode == NetmodeID.Server)
            return false;

        int siayType = ModContent.NPCType<global::Luxcinder.Content.NPCs.Siay.Siay>();
        if (Runtime.DialogueAPI.TargetNPC.type != siayType)
            return false;

        // 第二阶段开始的标志：已获得任务2（世界共享），但玩家名字还没确认（按世界独立）。
        if (!MissionAPI.IsAccepted(global::Luxcinder.Content.NPCs.Siay.SiayMissions.Tower))
            return false;

        var naming = Main.LocalPlayer?.GetModPlayer<SiayPlayerNaming>();
        if (naming == null || naming.HasNameForCurrentWorld())
            return false;

        Open(PromptCloseBehavior.ResumeOnly);
        _openedThisDialogueSession = true;
        return true;
    }

    public static void OpenForDialogueAction(string parameter)
    {
        // action prompt_player_name [continue]
        // - 不写参数：默认 ContinueDialogue（脚本内衔接用）
        // - continue：同上
        // - resume：只弹窗不推进（用在“下次对话再弹一次”的自动提示也可）
        PromptCloseBehavior behavior = PromptCloseBehavior.ContinueDialogue;
        if (!string.IsNullOrWhiteSpace(parameter) &&
            parameter.Trim().Equals("resume", StringComparison.OrdinalIgnoreCase))
        {
            behavior = PromptCloseBehavior.ResumeOnly;
        }

        Open(behavior);
    }

    private static void EnsureUi()
    {
        if (_ui != null && _state != null)
            return;

        _ui = new LuxUI { ScaleMode = LuxUIScaleMode.TerrariaUiScale };
        _state = new PlayerNamePromptUIState();
        _state.Initialize();
        _ui.SetState(_state);
    }

    private static void Open(PromptCloseBehavior behavior)
    {
        EnsureUi();
        _closeBehavior = behavior;
        _isOpen = true;
        _openedThisDialogueSession = true;
        _state.Open();
    }

    private static void Close(bool playSound)
    {
        _isOpen = false;
        _state?.Close();

        if (playSound)
            SoundEngine.PlaySound(SoundID.MenuClose);
    }

    public static void Update(GameTime gameTime)
    {
        if (!_isOpen)
            return;

        // 文字输入模式：尽量阻止游戏快捷键/移动干扰
        PlayerInput.WritingText = true;
        Main.LocalPlayer.mouseInterface = true;

        _ui.Update(gameTime);
    }

    public static void Draw(SpriteBatch spriteBatch)
    {
        if (!_isOpen)
            return;

        _ui.Draw(spriteBatch, Main._drawInterfaceGameTime);
    }

    private sealed class PlayerNamePromptUIState : LuxUIState
    {
        private static readonly Color HoverColor = new(154, 149, 232);

        private LuxUIPanel _panel;
        private LuxUIText _title;
        private LuxUIText _hint;

        private InputBox _inputBox;
        private LuxUIText _btnLater;
        private LuxUIText _btnConfirm;

        private string _text = "";
        private double _blinkTimer;

        public void Open()
        {
            _text = "";
            _blinkTimer = 0;
            Visible = true;
        }

        public void Close()
        {
            Visible = false;
        }

        public override void OnInitialize()
        {
            IgnoresMouseInteraction = true;

            _panel = new LuxUIPanel(ModContent.Request<Texture2D>("Luxcinder/Functions/MissionSystem/Assets/UI/MissionBorder", ReLogic.Content.AssetRequestMode.ImmediateLoad), 32, 32, 32, 32);
            _panel.Width.Set(PanelWidth, 0f);
            _panel.Height.SetAuto(true);
            _panel.SetPadding(PanelPadding);
            _panel.OverflowHidden = true;
            _panel.IgnoresMouseInteraction = false;

            var anchor = new LuxUIAnchor(_panel, Vector2.One * 0.5f, Vector2.One * 0.5f);
            AddChild(anchor);

            var root = new LuxUIVertialAlign();
            root.Width.Set(0, 1f);
            root.Height.SetAuto(true);
            _panel.AddChild(root);

            _title = new LuxUIText("你希望我怎么称呼你？");
            _title.Width.Set(0, 1f);
            _title.TextColor = Color.White;
            root.AddChild(_title);

            _hint = new LuxUIText("可以输入中文或英文（下次与希娅对话还会再问，直到你确认）。");
            _hint.Width.Set(0, 1f);
            _hint.MarginTop = 8f;
            _hint.TextColor = Color.Silver;
            _hint.TextLayout = TextLayout.AutoWrap;
            root.AddChild(_hint);

            _inputBox = new InputBox(this);
            _inputBox.Width.Set(0, 1f);
            _inputBox.Height.Set(InputBoxHeight, 0f);
            _inputBox.MarginTop = 14f;
            _inputBox.IgnoresMouseInteraction = true;
            root.AddChild(_inputBox);

            var buttonsRow = new LuxUIContainer();
            buttonsRow.Width.Set(0, 1f);
            buttonsRow.Height.SetAuto(true);
            buttonsRow.MarginTop = 16f;
            buttonsRow.IgnoresMouseInteraction = true;
            root.AddChild(buttonsRow);

            _btnLater = MakeTextButton("我待会告诉你", () =>
            {
                Close(true);
                if (_closeBehavior == PromptCloseBehavior.ContinueDialogue)
                    Runtime.DialogueAPI.Continue();
            });

            _btnConfirm = MakeTextButton("确定", () =>
            {
                string name = SiayPlayerNaming.NormalizeName(_text);
                if (string.IsNullOrWhiteSpace(name))
                {
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    return;
                }

                Main.LocalPlayer?.GetModPlayer<SiayPlayerNaming>()?.SetNameForCurrentWorld(name);
                Close(true);
                if (_closeBehavior == PromptCloseBehavior.ContinueDialogue)
                    Runtime.DialogueAPI.Continue();
            });

            // 左下 / 右下：用 Anchor 把按钮钉在容器两端
            var leftAnchor = new LuxUIAnchor(_btnLater, new Vector2(0f, 0f), new Vector2(0f, 0f));
            var rightAnchor = new LuxUIAnchor(_btnConfirm, new Vector2(1f, 0f), new Vector2(1f, 0f));
            buttonsRow.AddChild(leftAnchor);
            buttonsRow.AddChild(rightAnchor);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            if (!Visible)
                return;

            // ESC：等价于“我待会告诉你”（防止卡住）
            // 不用 PlayerInput.Triggers：有时会被其它 UI/状态拦截，导致“按了没反应”。
            if (Main.keyState.IsKeyDown(Keys.Escape) && !Main.oldKeyState.IsKeyDown(Keys.Escape))
            {
                Close(true);
                if (_closeBehavior == PromptCloseBehavior.ContinueDialogue)
                    Runtime.DialogueAPI.Continue();
                return;
            }

            // 输入（IME/中文）
            try
            {
                _text = Main.GetInputText(_text);
            }
            catch
            {
                // 某些情况下（IME/平台差异）可能抛异常，宁可吞掉也别把 UI 炸掉导致“卡死”
            }

            if (_text.Length > MaxNameLength)
                _text = _text[..MaxNameLength];

            // 去掉控制字符
            _text = _text.Replace("\r", "").Replace("\n", "").Replace("\t", " ");

            // 光标闪烁
            _blinkTimer += gameTime.ElapsedGameTime.TotalSeconds;
            if (_blinkTimer > 1.0)
                _blinkTimer -= 1.0;

            // 悬停反馈
            bool hoverLater = _btnLater?.IsMouseHovering == true;
            bool hoverConfirm = _btnConfirm?.IsMouseHovering == true;
            _btnLater.TextColor = hoverLater ? HoverColor : Color.White;
            _btnConfirm.TextColor = hoverConfirm ? HoverColor : Color.White;

            // 阻止鼠标穿透
            if (_panel?.IsMouseHovering == true)
                Main.LocalPlayer.mouseInterface = true;
        }

        private LuxUIText MakeTextButton(string label, Action onClick)
        {
            var t = new LuxUIText(label);
            t.TextColor = Color.White;
            t.IgnoresMouseInteraction = false;
            t.OnLeftClick += (evt, elem) =>
            {
                SoundEngine.PlaySound(SoundID.MenuTick);
                onClick?.Invoke();
            };
            return t;
        }

        private sealed class InputBox : LuxUIContainer
        {
            private readonly PlayerNamePromptUIState _owner;

            public InputBox(PlayerNamePromptUIState owner)
            {
                _owner = owner;
            }

            public override void Draw(SpriteBatchX spriteBatch)
            {
                if (!Visible)
                    return;

                var dims = GetDimensions();
                var tex = TextureAssets.MagicPixel.Value;

                // 背景
                spriteBatch.Draw(tex, new Rectangle((int)dims.X, (int)dims.Y, (int)dims.Width, (int)dims.Height), Color.Black * 0.55f);
                // 细描边
                DrawRectOutline(spriteBatch, new Rectangle((int)dims.X, (int)dims.Y, (int)dims.Width, (int)dims.Height), Color.White * 0.25f);

                // 文本 + 光标
                string text = _owner._text ?? "";
                bool showCaret = _owner._blinkTimer < 0.5;
                if (showCaret)
                    text += "|";

                var font = FontAssets.MouseText.Value;
                Vector2 pos = new Vector2(dims.X + 14f, dims.Y + dims.Height * 0.5f);
                Vector2 origin = new Vector2(0f, font.MeasureString(text).Y * 0.5f);
                Utils.DrawBorderStringFourWay(spriteBatch.WrappedSpriteBatch, font, text, pos.X, pos.Y, Color.White, Color.Black * 0.6f, origin, 1f);
            }

            private static void DrawRectOutline(SpriteBatchX spriteBatch, Rectangle rect, Color color)
            {
                var tex = TextureAssets.MagicPixel.Value;
                spriteBatch.Draw(tex, new Rectangle(rect.X, rect.Y, rect.Width, 1), color);
                spriteBatch.Draw(tex, new Rectangle(rect.X, rect.Y + rect.Height - 1, rect.Width, 1), color);
                spriteBatch.Draw(tex, new Rectangle(rect.X, rect.Y, 1, rect.Height), color);
                spriteBatch.Draw(tex, new Rectangle(rect.X + rect.Width - 1, rect.Y, 1, rect.Height), color);
            }
        }

        private void Close(bool playSound)
        {
            PlayerNamePromptOverlay.Close(playSound);
        }
    }
}
