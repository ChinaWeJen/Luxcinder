#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.Menu;

internal sealed class LuxcinderTeamTipsPopupUI : UIState
{
    private const float AnimSpeed = 12f;
    private const float HiddenThreshold = 0.02f;

    private MissionStyleButton _openButton = null!;
    private MissionStyleNineSlicePanel _panel = null!;
    private UIElement _content = null!;
    private UIText _title = null!;
    private UIText _body = null!;
    private MissionStyleButton _closeButton = null!;
    private UIElement _checkboxRow = null!;
    private UIImage _checkboxBox = null!;
    private UIImage _checkboxCheck = null!;
    private UIText _checkboxLabel = null!;

    private float _anim;
    private bool _wantOpen;

    private Asset<Texture2D>? _panelTex;
    private Asset<Texture2D>? _btnNormal;
    private Asset<Texture2D>? _btnHover;
    private Asset<Texture2D>? _btnPressed;

    private Asset<Texture2D>? _checkBoxTex;
    private Asset<Texture2D>? _checkMarkTex;
    private LuxcinderTeamTipsPopupSettings _settings = new();

    public override void OnInitialize()
    {
        _settings = LuxcinderTeamTipsPopupSettings.Load();

        // 作为主菜单 overlay 的根节点，必须占满屏幕，否则子元素会因为父级宽高为 0 而整体错位。
        Width.Set(0f, 1f);
        Height.Set(0f, 1f);

        _panelTex = ModContent.Request<Texture2D>("Luxcinder/Functions/MissionSystem/Assets/UI/TaskVisualBar02", AssetRequestMode.AsyncLoad);
        _btnNormal = ModContent.Request<Texture2D>("Luxcinder/Functions/MissionSystem/Assets/UI/TaskButton/TaskButtonNormal", AssetRequestMode.AsyncLoad);
        _btnHover = ModContent.Request<Texture2D>("Luxcinder/Functions/MissionSystem/Assets/UI/TaskButton/TaskButtonSelected", AssetRequestMode.AsyncLoad);
        _btnPressed = ModContent.Request<Texture2D>("Luxcinder/Functions/MissionSystem/Assets/UI/TaskButton/TaskButtonClick", AssetRequestMode.AsyncLoad);

        _checkBoxTex = ModContent.Request<Texture2D>("Luxcinder/Functions/UISystem/Assets/CheckBox", AssetRequestMode.AsyncLoad);
        _checkMarkTex = ModContent.Request<Texture2D>("Luxcinder/Functions/UISystem/Assets/CheckMark", AssetRequestMode.AsyncLoad);

        _openButton = new MissionStyleButton("小提示", _btnNormal, _btnHover, _btnPressed);
        _openButton.TextColor = new Color(35, 30, 48);
        _openButton.Width.Set(96f, 0f);
        _openButton.Height.Set(30f, 0f);
        _openButton.Left.Set(-112f, 1f);
        _openButton.Top.Set(-15f, 0.5f);
        Append(_openButton);

        _panel = new MissionStyleNineSlicePanel(_panelTex, cornerSizeTop: 24, cornerSizeLeft: 24, cornerSizeRight: 24, cornerSizeBottom: 24);
        _panel.Width.Set(620f, 0f);
        _panel.Height.Set(320f, 0f);
        _panel.HAlign = 0.5f;
        _panel.VAlign = 0.5f;
        _panel.SetPadding(18f);
        _panel.IgnoresMouseInteraction = true;
        Append(_panel);

        _title = new UIText("Luxcinder团队的小提示", 1.1f, large: false)
        {
            TextColor = new Color(255, 215, 0, 0),
        };
        _title.Left.Set(0f, 0f);
        _title.Top.Set(2f, 0f);
        _panel.Append(_title);

        _closeButton = new MissionStyleButton("关闭", _btnNormal, _btnHover, _btnPressed);
        _closeButton.TextColor = new Color(35, 30, 48);
        _closeButton.Width.Set(74f, 0f);
        _closeButton.Height.Set(30f, 0f);
        _closeButton.HAlign = 1f;
        _closeButton.Top.Set(-2f, 0f);
        _panel.Append(_closeButton);

        // TaskVisualBar02 本身已带“内框”，不要再叠一层同贴图，否则会发白。
        _content = new UIElement();
        _content.Left.Set(20f, 0f);
        _content.Top.Set(58f, 0f);
        _content.Width.Set(-40f, 1f);
        _content.Height.Set(-112f, 1f);
        _panel.Append(_content);

        _body = new UIText(
            "目前模组为测试版本，请携带Hero或其他调试MOD使用。\n此模组目前不稳定，不建议带入正常游玩。",
            0.9f,
            large: false)
        {
            TextColor = new Color(55, 50, 75, 0),
        };
        _body.Left.Set(0f, 0f);
        _body.Top.Set(0f, 0f);
        _body.Width.Set(0f, 1f);
        _body.IsWrapped = true;
        _content.Append(_body);

        _checkboxRow = new UIElement();
        _checkboxRow.Width.Set(240f, 0f);
        _checkboxRow.Height.Set(26f, 0f);
        _checkboxRow.HAlign = 1f;
        _checkboxRow.VAlign = 1f;
        _checkboxRow.Left.Set(-2f, 0f);
        _checkboxRow.Top.Set(-6f, 0f);
        _panel.Append(_checkboxRow);

        _checkboxBox = new UIImage(_checkBoxTex)
        {
            Color = new Color(255, 255, 255, 0),
        };
        _checkboxBox.Left.Set(0f, 0f);
        _checkboxBox.Top.Set(2f, 0f);
        _checkboxBox.Width.Set(22f, 0f);
        _checkboxBox.Height.Set(22f, 0f);
        _checkboxRow.Append(_checkboxBox);

        _checkboxCheck = new UIImage(_checkMarkTex)
        {
            Color = new Color(255, 255, 255, 0),
        };
        _checkboxCheck.Left.Set(3f, 0f);
        _checkboxCheck.Top.Set(5f, 0f);
        _checkboxCheck.Width.Set(16f, 0f);
        _checkboxCheck.Height.Set(16f, 0f);
        _checkboxRow.Append(_checkboxCheck);

        _checkboxLabel = new UIText("不再受到此提示", 0.85f, large: false)
        {
            TextColor = new Color(35, 30, 48, 0),
        };
        _checkboxLabel.Left.Set(28f, 0f);
        _checkboxLabel.Top.Set(4f, 0f);
        _checkboxRow.Append(_checkboxLabel);

        RefreshCheckbox();
        ApplyAnim(0f);
        Recalculate();
    }

    public void EnsureAutoPopupOnce()
    {
        if (_settings.DisableAutoPopup)
            return;

        if (_settings.HasSeenAutoPopup)
            return;

        _settings.HasSeenAutoPopup = true;
        _settings.Save();
        Open();
    }

    public bool IsPopupVisible => _wantOpen || _anim > HiddenThreshold;

    public bool HandleMenuInput(Vector2 mouseUi, bool leftJustPressed)
    {
        if (!leftJustPressed)
            return false;

        if (_openButton.ContainsPoint(mouseUi))
        {
            _openButton.FlashPressed();
            ToggleOpen();
            return true;
        }

        bool interactive = _anim > HiddenThreshold;
        if (!interactive)
            return false;

        if (_closeButton.ContainsPoint(mouseUi))
        {
            _closeButton.FlashPressed();
            Close();
            return true;
        }

        if (_checkboxRow.ContainsPoint(mouseUi))
        {
            ToggleDisableTip();
            return true;
        }

        // 弹窗打开时：任何点击都不应该“点穿”到底层主菜单。
        return true;
    }

    public void Open() => _wantOpen = true;

    public void Close() => _wantOpen = false;

    private void ToggleOpen() => _wantOpen = !_wantOpen;

    private void ToggleDisableTip()
    {
        _settings.DisableAutoPopup = !_settings.DisableAutoPopup;
        if (!_settings.DisableAutoPopup)
            _settings.HasSeenAutoPopup = false;
        _settings.Save();
        RefreshCheckbox();
    }

    private void RefreshCheckbox()
    {
        bool disabled = _settings.DisableAutoPopup;
        if (_checkboxCheck != null)
            _checkboxCheck.Color = disabled ? Color.White : new Color(255, 255, 255, 0);
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (dt <= 0f || dt > 0.25f)
            dt = 1f / 60f;
        float target = _wantOpen ? 1f : 0f;
        float t = 1f - MathF.Exp(-AnimSpeed * Math.Max(0f, dt));
        _anim = MathHelper.Clamp(MathHelper.Lerp(_anim, target, t), 0f, 1f);

        ApplyAnim(_anim);
    }

    private void ApplyAnim(float a)
    {
        bool interactive = a > HiddenThreshold;
        _panel.IgnoresMouseInteraction = !interactive;

        float eased = EaseOutCubic(a);
        float yOffset = MathHelper.Lerp(28f, 0f, eased);

        // 位置由 VAlign=0.5 居中，这里只加一个像素偏移做柔和入场。
        _panel.Top.Set(yOffset, 0f);
        _panel.Recalculate();

        byte alpha = (byte)MathHelper.Clamp(255f * eased, 0f, 255f);
        _panel.Color = new Color(255, 255, 255, alpha);

        _title.TextColor = new Color(255, 215, 0, alpha);
        _body.TextColor = new Color(55, 50, 75, alpha);

        _closeButton.Alpha = alpha;
        _openButton.Alpha = 255;

        _checkboxBox.Color = new Color(255, 255, 255, alpha);
        _checkboxCheck.Color = new Color(255, 255, 255, _settings.DisableAutoPopup ? alpha : (byte)0);
        _checkboxLabel.TextColor = new Color(35, 30, 48, alpha);
    }

    private static float EaseOutCubic(float x)
    {
        x = MathHelper.Clamp(x, 0f, 1f);
        float u = 1f - x;
        return 1f - u * u * u;
    }
}
