using Terraria.GameInput;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.Items.Debug;

public sealed class RuinsBuildingPickerSystem : ModSystem
{
    private UserInterface _interface;
    private RuinsBuildingDebugPlacer _owner;
    private bool _open;
    private bool _suppressClick;
    internal static bool BlocksPlacement
    {
        get
        {
            if (Main.dedServ) return false;
            var system = ModContent.GetInstance<RuinsBuildingPickerSystem>();
            return system._open || system._suppressClick;
        }
    }

    internal static void Toggle(RuinsBuildingDebugPlacer owner)
    {
        if (Main.dedServ) return;
        var system = ModContent.GetInstance<RuinsBuildingPickerSystem>();
        if (system._open) { system.Close(); return; }
        Main.playerInventory = false;
        system._owner = owner;
        system._interface ??= new UserInterface();
        system._interface.SetState(new PickerState(owner, system.Close));
        system._open = true;
        SoundEngine.PlaySound(SoundID.MenuOpen);
    }

    private void Close()
    {
        _open = false;
        _suppressClick = true;
        _owner = null;
        _interface?.SetState(null);
    }

    public override void OnWorldUnload() { Close(); _suppressClick = false; }
    public override void Unload() { _interface = null; _owner = null; _open = false; _suppressClick = false; }

    public override void UpdateUI(GameTime gameTime)
    {
        if (_suppressClick && !Main.mouseLeft && !Main.mouseRight) _suppressClick = false;
        if (!_open) return;
        if (Main.gameMenu || Main.LocalPlayer.dead || Main.playerInventory ||
            Main.LocalPlayer.HeldItem.ModItem != _owner || Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Escape))
        { Close(); return; }
        Main.LocalPlayer.mouseInterface = true;
        _interface.Update(gameTime);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!_open) return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index, new LegacyGameInterfaceLayer(
            "Luxcinder: Ruins Building Picker", () =>
            {
                if (_open) _interface.Draw(Main.spriteBatch, Main._drawInterfaceGameTime);
                return true;
            }, InterfaceScaleType.UI));
    }

    private sealed class PickerState : UIState
    {
        private readonly RuinsBuildingDebugPlacer _owner;
        private readonly Action _close;
        public PickerState(RuinsBuildingDebugPlacer owner, Action close) { _owner = owner; _close = close; }
        public override void OnInitialize()
        {
            var panel = new UIPanel();
            panel.Width.Set(580, 0); panel.Height.Set(260, 0);
            panel.HAlign = panel.VAlign = 0.5f;
            panel.BackgroundColor = new Color(24, 25, 37, 245);
            panel.BorderColor = new Color(102, 89, 135);
            Append(panel);
            var title = new UIText(Language.GetTextValue("Mods.Luxcinder.Debug.RuinsBuildingPlacer.Title"));
            title.Left.Set(4, 0); title.Top.Set(4, 0); panel.Append(title);
            var close = new UITextPanel<string>("×", 0.9f);
            close.Width.Set(32, 0); close.Height.Set(30, 0); close.HAlign = 1;
            close.OnLeftClick += (_, _) => _close(); panel.Append(close);
            var ids = Enum.GetValues<RuinsSiteId>();
            for (int i = 0; i < ids.Length; i++)
            {
                RuinsSiteId id = ids[i];
                var card = new BuildingCard(id, id == _owner.SelectedSite);
                card.Left.Set(i * 184, 0); card.Top.Set(46, 0);
                card.Width.Set(176, 0); card.Height.Set(148, 0);
                card.OnLeftClick += (_, _) =>
                {
                    _owner.Select(id);
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    _close();
                };
                panel.Append(card);
            }
            var hint = new UIText(Language.GetTextValue("Mods.Luxcinder.Debug.RuinsBuildingPlacer.Hint"), 0.7f);
            hint.Top.Set(214, 0); hint.HAlign = 0.5f; panel.Append(hint);
        }
    }

    private sealed class BuildingCard : UIElement
    {
        private readonly RuinsSiteId _id;
        private readonly bool _selected;
        public BuildingCard(RuinsSiteId id, bool selected) { _id = id; _selected = selected; }
        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            Rectangle box = GetDimensions().ToRectangle();
            Color border = IsMouseHovering ? Color.White : _selected ? new Color(185, 147, 235) : new Color(72, 72, 94);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, box, border);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(box.X + 2, box.Y + 2, box.Width - 4, box.Height - 4), new Color(33, 34, 48));
            RuinsSiteInfo info = RuinsBuildingShared.GetInfo(_id);
            Texture2D texture = ModContent.Request<Texture2D>(TileLoader.GetTile(info.TileType).Texture).Value;
            float scale = Math.Min((box.Width - 16f) / (info.Width * 16), (box.Height - 44f) / (info.Height * 16));
            Vector2 origin = new(box.Center.X - info.Width * 8 * scale, box.Y + 8 + (box.Height - 44 - info.Height * 16 * scale) / 2);
            // Sample the 16px cells, excluding the atlas's 2px padding/grid.
            for (int x = 0; x < info.Width; x++)
                for (int y = 0; y < info.Height; y++)
                    spriteBatch.Draw(texture, origin + new Vector2(x * 16, y * 16) * scale,
                        new Rectangle(x * 18, y * 18, 16, 16), Color.White, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
            string name = Language.GetTextValue("Mods.Luxcinder.Debug.RuinsBuildingPlacer.Options." + _id);
            float textScale = Math.Min(0.75f, (box.Width - 12f) / FontAssets.MouseText.Value.MeasureString(name).X);
            Utils.DrawBorderString(spriteBatch, name, new Vector2(box.Center.X, box.Bottom - 26), Color.White, textScale, 0.5f);
        }
    }
}

// Physical button edges remain stable even when tile use repeats or UI captures the cursor.
public sealed class RuinsBuildingPickerPlayer : ModPlayer
{
    private readonly RuinsPickerInputGate _rightClick = new();
    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        bool pressed = _rightClick.Pressed(Main.mouseRight);
        if (Player.whoAmI != Main.myPlayer || Player.HeldItem.ModItem is not RuinsBuildingDebugPlacer placer)
            return;
        if (Main.mouseRight || RuinsBuildingPickerSystem.BlocksPlacement)
        {
            Player.controlUseItem = false;
            Player.controlUseTile = false;
        }
        if (pressed && !Main.gameMenu && !Main.playerInventory && !Player.dead && !Main.blockInput)
            RuinsBuildingPickerSystem.Toggle(placer);
    }
}
