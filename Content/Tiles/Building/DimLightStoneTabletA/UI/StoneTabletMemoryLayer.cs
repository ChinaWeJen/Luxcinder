#nullable enable
using Luxcinder.Content.Players;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.Features.MemoryExchange;
using Luxcinder.Functions.Features.Missions.UI;
using Luxcinder.Functions.Networking;
using Luxcinder.Functions.UI.Runtime;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.Features.WorldInteraction;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.Tiles.Building.DimLightStoneTabletA.UI;

public sealed class StoneTabletMemoryLayer : LuxUILayer
{
    private readonly LuxUI _ui = new() { ScaleMode = LuxUIScaleMode.FixedPixels };
    private readonly StoneTabletMemoryState _state = new();

    public override string InterfaceLayerName => "Luxcinder.StoneTabletMemory";

    public StoneTabletMemoryLayer() => _ui.SetState(_state);

    public void OpenAt(Point topLeft)
    {
        _state.OpenAt(topLeft);
        LuxUIManagerSystem.SetActive<StoneTabletMemoryLayer>(true);
        SoundEngine.PlaySound(SoundID.MenuOpen);
    }

    public void ShowResult(string exchangeId, MemoryRedeemResult result)
        => _state.ShowResult(exchangeId, result);

    public override void OnActivate()
    {
        _state.Activate();
        _ui.EscapeElements();
    }

    public override void OnDeactivate()
    {
        _ui.EscapeElements();
        _state.Deactivate();
    }

    public override void Update(GameTime gameTime)
    {
        if (!IsActive)
            return;

        _ui.Update(gameTime);
        if (_state.ShouldDeactivate)
            LuxUIManagerSystem.SetActive<StoneTabletMemoryLayer>(false);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        if (IsActive)
            _ui.Draw(spriteBatch, Main._drawInterfaceGameTime);
    }
}

internal sealed class StoneTabletMemoryState : LuxUIState
{
    private const float PanelWidth = 340f;
    private const float PanelHeight = 500f;
    private const string TextRoot = "Mods.Luxcinder.MemoryTablet.";
    private static readonly Color Accent = new(216, 196, 255);
    private static readonly Color Muted = new(176, 166, 196);
    private static readonly Color Ready = new(190, 255, 218);

    private readonly WorldAnchoredUITransition _transition = new()
    {
        GapPixels = 18f,
        SlidePixels = 30f,
        OpenSpeed = 9.5f,
        CloseSpeed = 12.5f,
    };
    private readonly List<ProjectionSlot> _slots = new();

    private Point _tabletTopLeft;
    private MemoryExchangeDefinition? _recipe;
    private bool _recipeValid;
    private bool _shouldDeactivate;
    private int _openedTicks;
    private Color _statusBaseColor = Muted;

    private LuxUIPanel _panel = null!;
    private TriangleLines _lines = null!;
    private LuxUIText _title = null!;
    private LuxUIText _subtitle = null!;
    private LuxUIText _status = null!;
    private LuxUIItemSlot _result = null!;
    private LuxUIImage _reconstruct = null!;
    private LuxUIText _reconstructLabel = null!;
    private LuxUIImage _close = null!;
    private LuxUIText _closeLabel = null!;
    private Asset<Texture2D> _buttonNormal = null!;
    private Asset<Texture2D> _buttonSelected = null!;
    private Asset<Texture2D> _buttonClick = null!;

    public bool ShouldDeactivate => _shouldDeactivate;

    public override void OnInitialize()
    {
        IgnoresMouseInteraction = true;
        _buttonNormal = ModContent.Request<Texture2D>(MissionAssetPaths.AcceptanceTaskButtonNormal);
        _buttonSelected = ModContent.Request<Texture2D>(MissionAssetPaths.AcceptanceTaskButtonSelected);
        _buttonClick = ModContent.Request<Texture2D>(MissionAssetPaths.AcceptanceTaskButtonClick);

        _panel = new LuxUIPanel(ModContent.Request<Texture2D>(MissionAssetPaths.MissionBorder), 32, 32, 32, 32)
        {
            IgnoresMouseInteraction = false,
            OverflowHidden = true,
        };
        _panel.Width.Set(PanelWidth, 0f);
        _panel.Height.Set(PanelHeight, 0f);
        _panel.SetPadding(18f);
        AddChild(_panel);

        _lines = new TriangleLines { IgnoresMouseInteraction = true };
        _lines.Width.Set(0f, 1f);
        _lines.Height.Set(0f, 1f);
        _panel.AddChild(_lines);

        _title = MakeText(L("Title"), 1.05f, Accent);
        _title.Left.Set(0f, 0.5f);
        _title.Top.Set(12f, 0f);
        _title.TextOriginX = 0.5f;
        _panel.AddChild(_title);

        _subtitle = MakeText(L("ProjectionInstruction"), 0.76f, Muted);
        _subtitle.Left.Set(0f, 0.5f);
        _subtitle.Top.Set(48f, 0f);
        _subtitle.Width.Set(-34f, 1f);
        _subtitle.Height.Set(42f, 0f);
        _subtitle.TextOriginX = 0.5f;
        _subtitle.TextLayout = TextLayout.AutoWrap;
        _panel.AddChild(_subtitle);

        _recipe = MemoryExchangeRegistry.All.FirstOrDefault();
        for (int i = 0; i < 3; i++)
        {
            var slot = new ProjectionSlot(AcceptsClue, () => RefreshState());
            _slots.Add(slot);
            _panel.AddChild(slot);
        }
        _slots[0].Left.Set(-26f, 0.5f);
        _slots[0].Top.Set(88f, 0f);
        _slots[1].Left.Set(52f, 0f);
        _slots[1].Top.Set(218f, 0f);
        _slots[2].Left.Set(-104f, 1f);
        _slots[2].Top.Set(218f, 0f);

        Item resultItem = new();
        if (_recipe != null)
        {
            resultItem.SetDefaults(_recipe.FragmentItemType);
            resultItem.stack = _recipe.FragmentItemStack;
        }
        _result = new LuxUIItemSlot(resultItem, 1f);
        _result.Left.Set(-26f, 0.5f);
        _result.Top.Set(318f, 0f);
        _panel.AddChild(_result);

        _status = MakeText(string.Empty, 0.74f, Muted);
        _status.Left.Set(0f, 0.5f);
        _status.Top.Set(382f, 0f);
        _status.Width.Set(-28f, 1f);
        _status.Height.Set(38f, 0f);
        _status.TextOriginX = 0.5f;
        _status.TextLayout = TextLayout.AutoWrap;
        _panel.AddChild(_status);

        _reconstruct = MakeButton(L("ButtonReconstruct"), out _reconstructLabel);
        _reconstruct.Left.Set(-94f, 0.5f);
        _reconstruct.Top.Set(434f, 0f);
        BindButton(_reconstruct, Reconstruct);
        _panel.AddChild(_reconstruct);

        _close = MakeButton(L("ButtonClose"), out _closeLabel);
        _close.Left.Set(6f, 0.5f);
        _close.Top.Set(434f, 0f);
        BindButton(_close, RequestClose);
        _panel.AddChild(_close);
        SetVisibleRecursive(false);
    }

    public void OpenAt(Point topLeft)
    {
        if (!DimLightStoneTablet.IsValidTopLeft(topLeft))
            return;

        _tabletTopLeft = topLeft;
        _recipe = MemoryExchangeRegistry.All.FirstOrDefault(definition => definition.CanAppearFor(Main.LocalPlayer));
        _shouldDeactivate = false;
        _openedTicks = 0;
        _transition.Open(DimLightStoneTablet.GetWorldBounds(topLeft));
        SetVisibleRecursive(true);
        Main.playerInventory = true;
        RefreshState();
    }

    public void ShowResult(string exchangeId, MemoryRedeemResult result)
    {
        if (_recipe == null || !string.Equals(exchangeId, _recipe.Id, StringComparison.Ordinal))
            return;

        _status.SetText(L($"Results.{result}"));
        _statusBaseColor = result == MemoryRedeemResult.Success ? Ready : Color.OrangeRed;
        RefreshState(true);
        if (result == MemoryRedeemResult.Success)
            SoundEngine.PlaySound(SoundID.Item4);
    }

    public override void Update(GameTime gameTime)
    {
        _openedTicks++;
        _transition.Update((float)gameTime.ElapsedGameTime.TotalSeconds);

        if (_transition.IsOpenTarget)
        {
            bool invalid = Main.LocalPlayer is not { active: true } player || player.dead ||
                           !DimLightStoneTablet.IsValidTopLeft(_tabletTopLeft) ||
                           DimLightStoneTablet.DistanceToBounds(_tabletTopLeft, player.Center) > DimLightStoneTablet.InteractionRangePixels;
            if (invalid || (_openedTicks > 8 && !Main.playerInventory))
                _transition.Close();
        }

        if (_transition.IsClosed)
        {
            SetVisibleRecursive(false);
            _shouldDeactivate = true;
            return;
        }

        CalculatedStyle screen = LuxUI.ActiveInstance.GetDimensions();
        Vector2 position = _transition.GetPanelTopLeft(new Vector2(PanelWidth, PanelHeight), new Vector2(screen.Width, screen.Height));
        _panel.Left.Set(MathF.Round(position.X), 0f);
        _panel.Top.Set(MathF.Round(position.Y), 0f);
        ApplyOpacity(_transition.Opacity);

        if (_panel.IsMouseHovering)
            Main.LocalPlayer.mouseInterface = true;
        base.Update(gameTime);
    }

    private void RefreshState(bool preserveStatus = false)
    {
        int[] types = _slots.Select(slot => slot.ItemType).Where(type => type > 0).ToArray();
        _recipeValid = _recipe != null && types.Length == 3 && _recipe.Matches(types);
        _lines.Valid = _recipeValid;

        bool done = _recipe != null && Main.LocalPlayer.GetModPlayer<RaniaMemoryPlayer>().HasReconstructed(_recipe.Id);
        if (!preserveStatus)
        {
            string key = done ? "StatusRedeemed" : _recipeValid ? "StatusReady" : types.Length == 3 ? "StatusInvalidCombination" : "StatusAwaitingClues";
            _status.SetText(L(key));
            _statusBaseColor = done ? Muted : _recipeValid ? Ready : Muted;
        }
    }

    private void Reconstruct()
    {
        if (_recipe == null)
            return;
        if (!_recipeValid)
        {
            _status.SetText(L("StatusInvalidCombination"));
            _statusBaseColor = Color.OrangeRed;
            return;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            LuxNet.RequestMemoryRedeem(ModContent.GetInstance<Luxcinder>(), _recipe.Id, _tabletTopLeft.X, _tabletTopLeft.Y);
            _status.SetText(L("StatusReconstructing"));
            _statusBaseColor = Accent;
            return;
        }

        MemoryRedeemResult result = MemoryExchangeService.TryRedeem(Main.LocalPlayer, _recipe.Id, _tabletTopLeft.X, _tabletTopLeft.Y);
        ShowResult(_recipe.Id, result);
    }

    private bool AcceptsClue(int itemType) => _recipe?.ClueItemTypes.Contains(itemType) == true;

    private void RequestClose()
    {
        if (!_transition.IsOpenTarget)
            return;
        _transition.Close();
        SoundEngine.PlaySound(SoundID.MenuClose);
    }

    private void ApplyOpacity(float opacity)
    {
        _panel.Color = Color.White * opacity;
        _lines.Opacity = opacity;
        _title.TextColor = Accent * opacity;
        _subtitle.TextColor = Muted * opacity;
        _status.TextColor = _statusBaseColor * opacity;

        bool done = _recipe != null && Main.LocalPlayer.GetModPlayer<RaniaMemoryPlayer>().HasReconstructed(_recipe.Id);
        _reconstruct.Color = (_recipeValid && !done ? Color.White : new Color(125, 118, 135)) * opacity;
        _close.Color = Color.White * opacity;
        _reconstructLabel.TextColor = Color.White * opacity;
        _closeLabel.TextColor = Color.White * opacity;

        bool showSlots = opacity >= 0.16f;
        foreach (ProjectionSlot slot in _slots)
            slot.Visible = showSlots;
        _result.Visible = showSlots;
    }

    private LuxUIImage MakeButton(string text, out LuxUIText label)
    {
        var button = new LuxUIImage(_buttonNormal)
        {
            IgnoresMouseInteraction = false,
            NormalizedOrigin = Vector2.Zero,
            AllowResizingDimensions = false,
            ScaleToFit = true,
            SamplerStateOverride = SamplerState.PointClamp,
        };
        button.Width.Set(88f, 0f);
        button.Height.Set(28f, 0f);
        label = MakeText(text, 0.68f, Color.White);
        label.Left.Set(0f, 0.5f);
        label.Top.Set(1f, 0.5f);
        label.TextOriginX = 0.5f;
        label.TextOriginY = 0.5f;
        button.AddChild(label);
        return button;
    }

    private void BindButton(LuxUIImage button, Action click)
    {
        button.OnMouseOver += (_, _) => { button.SetImage(_buttonSelected); SoundEngine.PlaySound(SoundID.MenuTick); };
        button.OnMouseOut += (_, _) => button.SetImage(_buttonNormal);
        button.OnLeftMouseDown += (_, _) => button.SetImage(_buttonClick);
        button.OnLeftMouseUp += (_, _) => button.SetImage(button.IsMouseHovering ? _buttonSelected : _buttonNormal);
        button.OnLeftClick += (_, _) => click();
    }

    private static LuxUIText MakeText(string text, float scale, Color color)
        => new(text, scale) { TextColor = color, IgnoresMouseInteraction = true };

    private static string L(string suffix)
    {
        string key = TextRoot + suffix;
        string value = Language.GetTextValue(key);
        return string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal) ? suffix : value;
    }

    private sealed class ProjectionSlot : LuxUIItemSlot
    {
        private readonly Item _projection;
        private readonly Func<int, bool> _accepts;
        private readonly Action _changed;
        public int ItemType => _projection.IsAir ? 0 : _projection.type;

        public ProjectionSlot(Func<int, bool> accepts, Action changed) : this(new Item(), accepts, changed) { }

        private ProjectionSlot(Item projection, Func<int, bool> accepts, Action changed) : base(projection, 1f)
        {
            _projection = projection;
            _accepts = accepts;
            _changed = changed;
        }

        public override void LeftClick(LuxUIMouseEvent evt)
        {
            if (evt.Target == this)
            {
                Item mouse = Main.mouseItem;
                if (mouse == null || mouse.IsAir)
                    _projection.TurnToAir();
                else if (_accepts(mouse.type) && Main.LocalPlayer.HasItem(mouse.type))
                {
                    _projection.SetDefaults(mouse.type);
                    _projection.stack = 1;
                    _projection.Prefix(mouse.prefix);
                }
                _changed();
            }
            base.LeftClick(evt);
        }

        public override void RightClick(LuxUIMouseEvent evt)
        {
            if (evt.Target == this)
            {
                _projection.TurnToAir();
                _changed();
            }
            base.RightClick(evt);
        }
    }

    private sealed class TriangleLines : LuxUIContainer
    {
        public bool Valid { get; set; }
        public float Opacity { get; set; } = 1f;

        protected override void DrawSelf(SpriteBatchX spriteBatch)
        {
            CalculatedStyle d = GetDimensions();
            Vector2 origin = d.Position();
            Vector2 top = origin + new Vector2(d.Width * 0.5f, 132f);
            Vector2 left = origin + new Vector2(96f, 262f);
            Vector2 right = origin + new Vector2(d.Width - 96f, 262f);
            Vector2 result = origin + new Vector2(d.Width * 0.5f, 360f);
            Color color = (Valid ? new Color(240, 220, 255) : new Color(135, 112, 165)) * Opacity * (Valid ? 0.78f : 0.38f);
            Line(spriteBatch, top, left, color, 2f);
            Line(spriteBatch, left, right, color, 2f);
            Line(spriteBatch, right, top, color, 2f);
            Line(spriteBatch, top, result, color, 1.5f);
            Line(spriteBatch, left, result, color, 1.5f);
            Line(spriteBatch, right, result, color, 1.5f);
        }

        private static void Line(SpriteBatchX sb, Vector2 from, Vector2 to, Color color, float width)
        {
            Vector2 delta = to - from;
            sb.Draw(TextureAssets.MagicPixel.Value, from, new Rectangle(0, 0, 1, 1), color, delta.ToRotation(), new Vector2(0f, 0.5f),
                new Vector2(delta.Length(), width), SpriteEffects.None, 0f);
        }
    }
}
