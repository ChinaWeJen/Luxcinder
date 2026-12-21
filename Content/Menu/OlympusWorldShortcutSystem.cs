#nullable enable
using System.IO;
using System.Reflection;
using Luxcinder.Configs;
using Luxcinder.Content.World.OlympusRange;
using ReLogic.Content;
using SubworldLibrary;
using Terraria.GameContent.UI.Elements;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.UI;
using Terraria.UI;
using Terraria.Utilities;

namespace Luxcinder.Content.Menu;

public sealed class OlympusWorldShortcutSystem : ModSystem
{
    private const float ButtonGap = 8f;
    private const float ButtonSize = 32f;
    private const string ButtonAssetPath = "Luxcinder/Content/Menu/OlympusWorldShortcut";
    private const string ShortcutTextKey = "Mods.Luxcinder.UI.WorldSelect.EnterOlympus";
    private const string ConnectedIslandName = "OlympusConnectedIsland";
    private Action<UIWorldListItem, UIMouseEvent, UIElement>? _playWorld;
    private (WorldFileData Parent, OlympusIsland Island)? _destination;

    public override void Load()
    {
        if (Main.dedServ) return;

        _playWorld = typeof(UIWorldListItem).GetMethod("PlayGame", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.CreateDelegate<Action<UIWorldListItem, UIMouseEvent, UIElement>>();
        if (_playWorld == null)
            Mod.Logger.Warn("Unable to bind the world selection play action for the Olympus shortcut.");

        On_Main.LoadWorlds += LoadWorlds;
        On_UIList.Add += AddWorldRow;
        On_UIWorldListItem.CloudButtonClick += RefreshAfterCloudMove;
        On_WorldGen.FinishPlayWorld += EnterOlympusAfterMainWorldLoads;
    }

    public override void Unload()
    {
        On_Main.LoadWorlds -= LoadWorlds;
        On_UIList.Add -= AddWorldRow;
        On_UIWorldListItem.CloudButtonClick -= RefreshAfterCloudMove;
        On_WorldGen.FinishPlayWorld -= EnterOlympusAfterMainWorldLoads;
        _destination = null;
        _playWorld = null;
    }

    private void LoadWorlds(On_Main.orig_LoadWorlds orig)
    {
        _destination = null;
        orig();

        string[] childFiles =
        [
            WorldFileName(ModContent.GetInstance<OlympusDarkSea>()),
            WorldFileName(ModContent.GetInstance<OlympusVoyageSea>()),
            WorldFileName(ModContent.GetInstance<OlympusIsland>()),
            WorldFileName(ModContent.GetInstance<OlympusMountainIsland>()),
            $"{Mod.Name}_{ConnectedIslandName}.wld"
        ];
        Main.WorldList.RemoveAll(world => childFiles.Contains(
            FileUtilities.GetFileName(world.Path), StringComparer.OrdinalIgnoreCase));
    }

    private void AddWorldRow(On_UIList.orig_Add orig, UIList list, UIElement item)
    {
        if (item is UIWorldListItem row && !Main.menuMultiplayer && _playWorld != null)
        {
            var entry = new WorldRow(row);
            orig(list, entry);
            RefreshShortcut(entry);
            return;
        }

        orig(list, item);
    }

    private void RefreshAfterCloudMove(On_UIWorldListItem.orig_CloudButtonClick orig, UIWorldListItem row,
        UIMouseEvent evt, UIElement listeningElement)
    {
        orig(row, evt, listeningElement);
        if (row.Parent is WorldRow entry)
            RefreshShortcut(entry);
    }

    private void RefreshShortcut(WorldRow entry)
    {
        OlympusButton? button = entry.Children.OfType<OlympusButton>().FirstOrDefault();
        if (FindSavedIsland(entry.WorldItem.Data) == null)
        {
            button?.Remove();
            return;
        }

        if (button != null) return;

        button = new OlympusButton();
        button.OnLeftClick += (evt, element) => PlayOlympus(entry.WorldItem, evt, element);
        entry.Append(button);
    }

    private static OlympusIsland? FindSavedIsland(WorldFileData world)
    {
        if (!world.IsValid || world.UniqueId == Guid.Empty) return null;

        var mountain = ModContent.GetInstance<OlympusMountainIsland>();
        if (!LuxcinderWorldGenConfig.Instance.UseConnectedOlympusWithLegacySaves && SaveExists(world, mountain))
            return mountain;

        if (ModContent.TryFind<Subworld>("Luxcinder", ConnectedIslandName, out var connected) &&
            connected is OlympusIsland connectedIsland && SaveExists(world, connectedIsland))
            return connectedIsland;

        var island = ModContent.GetInstance<OlympusIsland>();
        return SaveExists(world, island) ? island : SaveExists(world, mountain) ? mountain : null;
    }

    private static bool SaveExists(WorldFileData world, Subworld subworld)
    {
        // Same location SubworldLibrary uses when entering the island from this parent world.
        string path = Path.Combine(world.IsCloudSave ? Main.CloudWorldPath : Main.WorldPath,
            world.UniqueId.ToString(), WorldFileName(subworld));
        return FileUtilities.Exists(path, world.IsCloudSave);
    }

    private static string WorldFileName(Subworld subworld) => subworld.FileName + ".wld";

    private void PlayOlympus(UIWorldListItem row, UIMouseEvent evt, UIElement element)
    {
        if (!Main.gameMenu || Main.menuMultiplayer || Main.menuMode == 10 || FindSavedIsland(row.Data) is not { } island)
            return;

        _destination = (row.Data, island);
        _playWorld?.Invoke(row, evt, element);
        if (Main.menuMode != 10)
            _destination = null;
    }

    private void EnterOlympusAfterMainWorldLoads(On_WorldGen.orig_FinishPlayWorld orig)
    {
        orig();

        var destination = _destination;
        _destination = null;
        if (destination is { } target && target.Parent == Main.ActiveWorldFileData &&
            Main.netMode == NetmodeID.SinglePlayer && SubworldSystem.Current == null &&
            SaveExists(target.Parent, target.Island))
        {
            SubworldSystem.Enter(target.Island.FullName);
        }
    }

    private sealed class WorldRow : UIElement
    {
        internal UIWorldListItem WorldItem { get; }

        public WorldRow(UIWorldListItem worldItem)
        {
            WorldItem = worldItem;
            Width = worldItem.Width;
            Height = worldItem.Height;
            worldItem.Width.Set(-(ButtonSize + ButtonGap), 1f);
            Append(worldItem);
        }

        public override int CompareTo(object obj) =>
            WorldItem.CompareTo(obj is WorldRow entry ? entry.WorldItem : obj);
    }

    private sealed class OlympusButton : UIElement
    {
        private readonly Asset<Texture2D> _normal = ModContent.Request<Texture2D>(
            ButtonAssetPath, AssetRequestMode.ImmediateLoad);
        private readonly Asset<Texture2D> _hover = ModContent.Request<Texture2D>(
            ButtonAssetPath + "Hover", AssetRequestMode.ImmediateLoad);

        public OlympusButton()
        {
            HAlign = 1f;
            VAlign = 0.5f;
            Width.Set(ButtonSize, 0f);
            Height.Set(ButtonSize, 0f);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            Texture2D texture = IsMouseHovering ? _hover.Value : _normal.Value;
            spriteBatch.Draw(texture, GetDimensions().Position(), null, Color.White,
                0f, Vector2.Zero, scale: 1.0f, SpriteEffects.None, 0f);
            if (IsMouseHovering)
                UICommon.TooltipMouseText(Language.GetTextValue(ShortcutTextKey));
        }
    }
}
