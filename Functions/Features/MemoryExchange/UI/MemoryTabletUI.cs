#nullable enable
using System.Linq;
using Luxcinder.Functions.Features.Missions.UI;
using Luxcinder.Functions.Networking;
using Luxcinder.Functions.UI.Runtime;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Layout;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.MemoryExchange.UI;

public sealed class MemoryTabletUIState : LuxUIState
{
    private static readonly Color Accent = new(190, 164, 255);
    private static readonly Color Ready = new(170, 255, 205);
    private static readonly Color Disabled = new(145, 145, 160);

    private LuxUIPanel? _panel;
    private LuxUIVerticalAlign? _list;
    private LuxUIText? _title;
    private LuxUIText? _description;
    private LuxUIText? _requirement;
    private LuxUIText? _status;
    private LuxUIText? _buttonText;
    private LuxUIImage? _button;
    private readonly Item _clue = new();
    private readonly Item _fragment = new();
    private MemoryExchangeDefinition? _selected;
    private int _tabletX;
    private int _tabletY;
    private int _lastRevision = -1;
    private int _lastCount = -1;

    public override void OnInitialize()
    {
        Asset<Texture2D> border = ModContent.Request<Texture2D>(MissionAssetPaths.MissionBorder, AssetRequestMode.ImmediateLoad);
        Asset<Texture2D> buttonTexture = ModContent.Request<Texture2D>(MissionAssetPaths.BlueprintSelectionButton, AssetRequestMode.ImmediateLoad);

        _panel = new LuxUIPanel(border, 32, 32, 32, 32);
        _panel.Width.Set(720f, 0f);
        _panel.Height.Set(470f, 0f);
        _panel.SetPadding(26f);
        AddChild(new LuxUIAnchor(_panel, Vector2.One * 0.5f, Vector2.One * 0.5f));

        var heading = new LuxUIText(T("Mods.Luxcinder.MemoryTablet.Title"), 1.15f) { TextColor = Accent };
        heading.Width.Set(0f, 1f);
        heading.Height.Set(30f, 0f);
        _panel.AddChild(heading);

        var subtitle = new LuxUIText(T("Mods.Luxcinder.MemoryTablet.Subtitle"), 0.78f)
        {
            TextColor = Color.Silver,
            TextLayout = TextLayout.AutoWrap,
        };
        subtitle.Top.Set(34f, 0f);
        subtitle.Width.Set(0f, 1f);
        subtitle.Height.Set(44f, 0f);
        _panel.AddChild(subtitle);

        var close = new LuxUIText("×", 1.15f) { TextColor = Color.Silver };
        close.Left.Set(-24f, 1f);
        close.Top.Set(-5f, 0f);
        close.OnLeftClick += (_, _) => Close();
        _panel.AddChild(close);

        _list = new LuxUIVerticalAlign();
        _list.Top.Set(90f, 0f);
        _list.Width.Set(210f, 0f);
        _list.Height.SetAuto(true);
        _panel.AddChild(_list);

        var divider = new LuxUIImage(TextureAssets.MagicPixel)
        {
            AllowResizingDimensions = false,
            ScaleToFit = true,
            Color = Accent * 0.35f,
            IgnoresMouseInteraction = true,
        };
        divider.Left.Set(228f, 0f);
        divider.Top.Set(88f, 0f);
        divider.Width.Set(2f, 0f);
        divider.Height.Set(326f, 0f);
        _panel.AddChild(divider);

        var detail = new LuxUIContainer();
        detail.Left.Set(254f, 0f);
        detail.Top.Set(90f, 0f);
        detail.Width.Set(-254f, 1f);
        detail.Height.Set(326f, 0f);
        _panel.AddChild(detail);

        _title = new LuxUIText(string.Empty, 1f) { TextColor = Color.White };
        _title.Width.Set(0f, 1f);
        detail.AddChild(_title);

        _description = new LuxUIText(string.Empty, 0.78f) { TextColor = Color.Silver, TextLayout = TextLayout.AutoWrap };
        _description.Top.Set(36f, 0f);
        _description.Width.Set(0f, 1f);
        _description.Height.Set(72f, 0f);
        detail.AddChild(_description);

        var clueSlot = new LuxUIItemSlot(_clue, 0.9f);
        clueSlot.Left.Set(25f, 0f);
        clueSlot.Top.Set(122f, 0f);
        detail.AddChild(clueSlot);

        var arrow = new LuxUIText("→", 1.35f) { TextColor = Accent, IgnoresMouseInteraction = true };
        arrow.Left.Set(150f, 0f);
        arrow.Top.Set(132f, 0f);
        detail.AddChild(arrow);

        var fragmentSlot = new LuxUIItemSlot(_fragment, 0.9f);
        fragmentSlot.Left.Set(238f, 0f);
        fragmentSlot.Top.Set(122f, 0f);
        detail.AddChild(fragmentSlot);

        _requirement = new LuxUIText(string.Empty, 0.78f) { TextLayout = TextLayout.AutoWrap };
        _requirement.Top.Set(194f, 0f);
        _requirement.Width.Set(0f, 1f);
        detail.AddChild(_requirement);

        _status = new LuxUIText(string.Empty, 0.78f) { TextLayout = TextLayout.AutoWrap };
        _status.Top.Set(230f, 0f);
        _status.Width.Set(0f, 1f);
        detail.AddChild(_status);

        _button = new LuxUIImage(buttonTexture) { AllowResizingDimensions = false, ScaleToFit = true };
        _button.Left.Set(68f, 0f);
        _button.Top.Set(270f, 0f);
        _button.Width.Set(218f, 0f);
        _button.Height.Set(54f, 0f);
        _button.OnLeftClick += (_, _) => Redeem();
        detail.AddChild(_button);

        _buttonText = new LuxUIText(string.Empty, 0.82f) { IgnoresMouseInteraction = true };
        _button.AddChild(new LuxUIAnchor(_buttonText, Vector2.One * 0.5f, Vector2.One * 0.5f));
    }

    public void OpenAt(int tileX, int tileY)
    {
        _tabletX = tileX;
        _tabletY = tileY;
        _lastRevision = -1;
        _lastCount = -1;
    }

    public override void OnActivate()
    {
        RebuildList();
        Refresh();
        base.OnActivate();
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        if (_panel?.IsMouseHovering == true)
            Main.LocalPlayer.mouseInterface = true;
        if (PlayerInput.Triggers.JustPressed.Inventory || !MemoryExchangeService.IsValidTabletInteraction(Main.LocalPlayer, _tabletX, _tabletY))
        {
            Close();
            return;
        }

        int count = _selected == null ? -1 : Main.LocalPlayer.CountItem(_selected.ClueItemType);
        if (_lastRevision != MemoryExchangeWorldSystem.Revision || count != _lastCount)
        {
            if (_lastRevision != MemoryExchangeWorldSystem.Revision)
                RebuildList();
            Refresh();
        }
    }

    public void ShowResult(MemoryRedeemResult result)
    {
        if (_status == null)
            return;
        _status.SetText(T($"Mods.Luxcinder.MemoryTablet.Results.{result}"));
        _status.TextColor = result == MemoryRedeemResult.Success ? Ready : Color.OrangeRed;
        Refresh(preserveStatus: result != MemoryRedeemResult.Success);
    }

    private void RebuildList()
    {
        if (_list == null)
            return;
        _list.ClearChildren();
        MemoryExchangeDefinition[] entries = MemoryExchangeRegistry.All.Where(x => x.CanAppearFor(Main.LocalPlayer)).ToArray();
        if (entries.Length == 0)
        {
            _selected = null;
            var empty = new LuxUIText(T("Mods.Luxcinder.MemoryTablet.NoClues"), 0.8f) { TextColor = Disabled, TextLayout = TextLayout.AutoWrap };
            empty.Width.Set(0f, 1f);
            _list.AddChild(empty);
            return;
        }
        if (_selected == null || !entries.Contains(_selected))
            _selected = entries[0];

        Asset<Texture2D> normal = ModContent.Request<Texture2D>(MissionAssetPaths.BlueprintSelectionButton, AssetRequestMode.ImmediateLoad);
        Asset<Texture2D> selected = ModContent.Request<Texture2D>(MissionAssetPaths.BlueprintSelectionButtonSelected, AssetRequestMode.ImmediateLoad);
        foreach (MemoryExchangeDefinition entry in entries)
        {
            var row = new LuxUIImage(ReferenceEquals(entry, _selected) ? selected : normal) { AllowResizingDimensions = false, ScaleToFit = true };
            row.Width.Set(200f, 0f);
            row.Height.Set(50f, 0f);
            row.MarginBottom = 8f;
            row.OnLeftClick += (_, _) => { _selected = entry; SoundEngine.PlaySound(SoundID.MenuTick); RebuildList(); Refresh(); };
            var label = new LuxUIText(entry.GetTitle(), 0.72f) { TextColor = MemoryExchangeWorldSystem.IsRedeemed(entry.Id) ? Disabled : Color.White, IgnoresMouseInteraction = true };
            row.AddChild(new LuxUIAnchor(label, Vector2.One * 0.5f, Vector2.One * 0.5f));
            _list.AddChild(row);
        }
    }

    private void Refresh(bool preserveStatus = false)
    {
        if (_title == null || _description == null || _requirement == null || _status == null || _button == null || _buttonText == null)
            return;
        _lastRevision = MemoryExchangeWorldSystem.Revision;
        if (_selected == null)
        {
            _clue.TurnToAir();
            _fragment.TurnToAir();
            _title.SetText(T("Mods.Luxcinder.MemoryTablet.EmptyTitle"));
            _description.SetText(T("Mods.Luxcinder.MemoryTablet.NoClues"));
            _requirement.SetText(string.Empty);
            _status.SetText(string.Empty);
            _buttonText.SetText(string.Empty);
            _button.Color = Color.Gray * 0.55f;
            return;
        }

        _clue.SetDefaults(_selected.ClueItemType);
        _clue.stack = _selected.ClueItemStack;
        _fragment.SetDefaults(_selected.FragmentItemType);
        _fragment.stack = _selected.FragmentItemStack;
        _title.SetText(_selected.GetTitle());
        _description.SetText(_selected.GetDescription());
        int have = Main.LocalPlayer.CountItem(_selected.ClueItemType);
        _lastCount = have;
        bool redeemed = MemoryExchangeWorldSystem.IsRedeemed(_selected.Id);
        bool ready = !redeemed && have >= _selected.ClueItemStack;
        _requirement.SetText(T("Mods.Luxcinder.MemoryTablet.Requirement", Lang.GetItemNameValue(_selected.ClueItemType), have, _selected.ClueItemStack));
        _requirement.TextColor = ready ? Ready : Disabled;
        if (!preserveStatus)
        {
            _status.SetText(T(redeemed ? "Mods.Luxcinder.MemoryTablet.StatusRedeemed" : ready ? "Mods.Luxcinder.MemoryTablet.StatusReady" : "Mods.Luxcinder.MemoryTablet.StatusMissing"));
            _status.TextColor = redeemed ? Disabled : ready ? Ready : Color.Silver;
        }
        _buttonText.SetText(T(redeemed ? "Mods.Luxcinder.MemoryTablet.ButtonRedeemed" : "Mods.Luxcinder.MemoryTablet.ButtonRedeem"));
        _buttonText.TextColor = ready ? Color.White : Disabled;
        _button.Color = ready ? Color.White : Color.Gray * 0.65f;
    }

    private void Redeem()
    {
        if (_selected == null || MemoryExchangeWorldSystem.IsRedeemed(_selected.Id))
            return;
        if (Main.LocalPlayer.CountItem(_selected.ClueItemType) < _selected.ClueItemStack)
        {
            ShowResult(MemoryRedeemResult.MissingClue);
            return;
        }
        SoundEngine.PlaySound(SoundID.Item29);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            LuxNet.RequestMemoryRedeem(ModContent.GetInstance<Luxcinder>(), _selected.Id, _tabletX, _tabletY);
        else
            ShowResult(MemoryExchangeService.TryRedeem(Main.LocalPlayer, _selected.Id, _tabletX, _tabletY));
    }

    private static string T(string key, params object[] args) => Language.GetTextValue(key, args);
    private static void Close() => LuxUIManagerSystem.SetActive<MemoryTabletLayer>(false);
}

public sealed class MemoryTabletLayer : LuxUILayer
{
    public override string InterfaceLayerName => "Luxcinder.MemoryTablet";
    private readonly LuxUI _ui = new() { ScaleMode = LuxUIScaleMode.FixedPixels };
    private readonly MemoryTabletUIState _state = new();

    public MemoryTabletLayer() => _ui.SetState(_state);
    public void OpenAt(int tileX, int tileY) { _state.OpenAt(tileX, tileY); LuxUIManagerSystem.SetActive<MemoryTabletLayer>(true); SoundEngine.PlaySound(SoundID.MenuOpen); }
    public void ShowResult(MemoryRedeemResult result) => _state.ShowResult(result);
    public override void OnActivate() { _state.Activate(); _ui.EscapeElements(); }
    public override void OnDeactivate() { _ui.EscapeElements(); _state.Deactivate(); }
    public override void Update(GameTime gameTime) { if (IsActive) _ui.Update(gameTime); }
    public override void Draw(SpriteBatch spriteBatch) { if (IsActive) _ui.Draw(spriteBatch, Main._drawInterfaceGameTime); }
}
