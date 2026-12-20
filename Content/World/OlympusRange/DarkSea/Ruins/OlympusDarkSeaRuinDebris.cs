using Luxcinder.Content.World.WholeBuildings;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.GameContent.ObjectInteractions;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.Utilities;
using Size = Luxcinder.Content.World.OlympusRange.OlympusDarkSeaBuildings.Size;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusDarkSeaRuinDebris
{
    private const string KeyPrefix = "OlympusCrossing.RuinDebris.";
    private const float OpenReach = 112f;

    // D marks deck planks, B marks a beam and S marks a sloped break.
    private static readonly string[][] Fragments =
    [
        ["B..", "BSD", "DDD"],
        ["B...", "BD.S", "DDDD"],
        ["B....", "BD..B", "DDDDD"],
        ["..S.", ".DBS", "DDDD"],
    ];
    private static readonly int MaxFragmentWidth = Fragments.Max(fragment => fragment[0].Length);
    private static readonly (int Item, int Min, int Max)[] Supplies =
    [
        (ItemID.HealingPotion, 2, 5), (ItemID.GillsPotion, 1, 3), (ItemID.RecallPotion, 1, 3),
        (ItemID.BuilderPotion, 1, 2), (ItemID.MiningPotion, 1, 2), (ItemID.Glowstick, 8, 16),
        (ItemID.Rope, 20, 45), (ItemID.IronBar, 2, 5), (ItemID.SilverCoin, 15, 45),
    ];
    private static readonly int[] Scrap = [ItemID.SandBlock, ItemID.ClayBlock, ItemID.StoneBlock, ItemID.SiltBlock, ItemID.DirtBlock];
    private static readonly int[] Waterlogged = [ItemID.OldShoe, ItemID.Seaweed, ItemID.TinCan];

    internal static bool IsKey(string key) => key != null && key.StartsWith(KeyPrefix, StringComparison.Ordinal);

    private static int FragmentCount(Size size) => (int)size + 2;
    private static int CrateCount(Size size) => (int)size + 1;
    // Saved crossings can still contain the former single-tile debris populations.
    private static int SavedBodyLimit(Size size) => (size switch { Size.Small => 5, Size.Medium => 10, _ => 11 }) + CrateCount(size);
    internal static int MaxBodies => OlympusDarkSeaBuildings.Plans.Where(p => !p.IsAncient).Sum(p => SavedBodyLimit(p.Scale)) +
        SavedBodyLimit(Size.Large);
    internal static int Spread(Size size) => 5 + (FragmentCount(size) + 1) / 2 * (MaxFragmentWidth + 2) +
        (CrateCount(size) + 1) / 2 * 4;

    internal static void Place(string ruinKey, Rectangle ruin, Size size, bool keepOffscreen)
    {
        var random = new UnifiedRandom(unchecked(Main.ActiveWorldFileData.Seed ^ (ruin.X * 73856093)));
        bool left = random.NextBool();
        int fragments = FragmentCount(size);
        int crates = CrateCount(size);
        int firstFragments = (fragments + 1) / 2;
        int firstCrates = (crates + 1) / 2;
        PlaceSide(left, firstFragments, firstCrates);
        PlaceSide(!left, fragments - firstFragments, crates - firstCrates);

        void PlaceSide(bool onLeft, int fragmentsLeft, int cratesLeft)
        {
            int offset = random.Next(2, 5);
            int spread = Spread(size);
            string sideKey = KeyPrefix + ruinKey + (onLeft ? ".west." : ".east.");
            for (int index = 0; fragmentsLeft + cratesLeft > 0; index++)
            {
                bool crate = random.Next(fragmentsLeft + cratesLeft) < cratesLeft;
                string[] fragment = crate ? null : Fragments[random.Next(Fragments.Length)];
                int width = fragment?[0].Length ?? 2;
                int height = fragment?.Length ?? 2;
                bool mirror = !crate && random.NextBool();
                if (crate) cratesLeft--;
                else fragmentsLeft--;

                for (int attempt = 0; attempt < 3 && offset + width <= spread; attempt++, offset++)
                {
                    int x = onLeft ? ruin.Left - offset - width : ruin.Right + offset;
                    Rectangle bounds = new(x, OlympusDarkSea.WaterY - height, width, height + 1);
                    if (!WholeBuilding.FitsWorld(bounds) || !OlympusDarkSeaRuinPlacement.IsClear(bounds) ||
                        keepOffscreen && !OlympusDarkSeaRuinView.CanPlaceOutsideView(bounds))
                        continue;

                    if (!PlacePiece(bounds, sideKey + index, fragment, mirror))
                        continue;

                    offset += width + random.Next(1, 3);
                    break;
                }
            }
        }
    }

    private static bool PlacePiece(Rectangle bounds, string key, string[] fragment, bool mirror)
    {
        var buildings = ModContent.GetInstance<WholeBuildingSystem>();
        if (buildings.FindOrigin(key).HasValue)
            return false;

        Span<byte> water = stackalloc byte[bounds.Width * (bounds.Height - 1)];
        for (int y = 0; y < bounds.Height - 1; y++)
        for (int x = 0; x < bounds.Width; x++)
            water[y * bounds.Width + x] = Main.tile[bounds.Left + x, bounds.Top + y].LiquidAmount;

        if (fragment == null)
        {
            int type = ModContent.TileType<OlympusFloatingWoodenCrate>();
            int style = ContentSamples.ItemsByType[ItemID.WoodenCrate].placeStyle;
            TileObjectData data = TileObjectData.GetTileData(type, style);
            if (data == null || !WorldGen.PlaceObject(bounds.Left + data.Origin.X, bounds.Top + data.Origin.Y,
                type, mute: true, style: style))
                return false;
        }
        else
        {
            for (int y = 0; y < fragment.Length; y++)
            for (int x = 0; x < bounds.Width; x++)
            {
                char cell = fragment[y][mirror ? bounds.Width - x - 1 : x];
                if (cell == '.')
                    continue;

                ushort type = cell == 'D' ? TileID.WoodBlock : TileID.RichMahogany;
                SlopeType slope = cell == 'S'
                    ? mirror ? SlopeType.SlopeDownRight : SlopeType.SlopeDownLeft
                    : SlopeType.Solid;
                OlympusDarkSeaRuinPlacement.PlaceTile(bounds.Left + x, bounds.Top + y, type, slope: slope);
            }
        }

        if (!buildings.RegisterAuthored(key, bounds, bounds.Height - 1, null, (_, _) => true, (_, _) => false))
        {
            for (int y = 0; y < bounds.Height - 1; y++)
            for (int x = 0; x < bounds.Width; x++)
            {
                Tile tile = Main.tile[bounds.Left + x, bounds.Top + y];
                tile.ClearTile();
                tile.LiquidAmount = water[y * bounds.Width + x];
            }
            return false;
        }

        WorldGen.RangeFrame(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        OlympusDarkSeaRuinPlacement.Sync(bounds);
        return true;
    }

    internal static bool TryOpen(Player player, WholeBuilding body, Point local)
    {
        if (!OlympusDarkSea.Active || !IsKey(body.Key) || !player.active || player.dead ||
            local.X is < 0 or > 1 || local.Y is < 0 or > 1 || body.Bounds.Width != 2 || body.Bounds.Height != 3)
            return false;

        Point topLeft = body.Bounds.Location;
        Rectangle crate = new(topLeft.X, topLeft.Y, 2, 2);

        Vector2 center = topLeft.ToWorldCoordinates(16, 16);
        center = OlympusDarkSeaRuinMotion.PoseOf(body)?.ToWorld(center) ?? center;
        if (Vector2.DistanceSquared(player.Center, center) > OpenReach * OpenReach)
            return false;

        int type = ModContent.TileType<OlympusFloatingWoodenCrate>();
        for (int y = crate.Top; y < crate.Bottom; y++)
        for (int x = crate.Left; x < crate.Right; x++)
        {
            Tile tile = Main.tile[x, y];
            if (tile.TileType != type || !body.OwnsBlock(x, y, tile))
                return false;
        }

        for (int y = crate.Top; y < crate.Bottom; y++)
        for (int x = crate.Left; x < crate.Right; x++)
            Main.tile[x, y].ClearTile();
        OlympusDarkSeaRuinPlacement.Sync(crate);

        var source = new EntitySource_TileInteraction(player, topLeft.X, topLeft.Y);
        var drop = new Rectangle((int)center.X - 8, (int)center.Y - 16, 16, 16);
        var random = Main.rand;
        Item.NewItem(source, drop, Waterlogged[random.Next(Waterlogged.Length)], random.Next(1, 4));
        Item.NewItem(source, drop, Scrap[random.Next(Scrap.Length)], random.Next(8, 25));
        Item.NewItem(source, drop, ItemID.Wood, random.Next(4, 14));
        if (random.Next(6) != 0)
        {
            var (item, min, max) = Supplies[random.Next(Supplies.Length)];
            Item.NewItem(source, drop, item, random.Next(min, max + 1));
        }
        return true;
    }
}

internal sealed class OlympusFloatingWoodenCrate : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.FishingCrate;

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        Main.tileSolid[Type] = Main.tileSolid[TileID.FishingCrate];
        Main.tileSolidTop[Type] = Main.tileSolidTop[TileID.FishingCrate];
        TileObjectData.newTile.CopyFrom(TileObjectData.GetTileData(TileID.FishingCrate, 0));
        // The crate is its own floating body, so the furniture framing must allow an empty tile underneath.
        TileObjectData.newTile.AnchorBottom = AnchorData.Empty;
        TileObjectData.newTile.WaterDeath = false;
        TileObjectData.newTile.WaterPlacement = LiquidPlacement.Allowed;
        TileObjectData.addTile(Type);
        AddMapEntry(new Color(151, 104, 60), Lang.GetItemName(ItemID.WoodenCrate));
        RegisterItemDrop(ItemID.WoodenCrate);
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => true;

    public override bool RightClick(int i, int j)
    {
        var motion = OlympusDarkSeaRuinMotion.Near(new Point(i, j), 0, 0);
        if (motion == null || !motion.Body.OwnsBlock(i, j, Main.tile[i, j]))
            return false;

        ModContent.GetInstance<WholeBuildingSystem>().OpenRuinCrate(Main.LocalPlayer, motion.Body, new Point(i, j) - motion.Body.Bounds.Location);
        return true;
    }
}
