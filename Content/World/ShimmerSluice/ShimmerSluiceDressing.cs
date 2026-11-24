using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ObjectData;

namespace Luxcinder.Content.World.ShimmerSluice;

internal static class ShimmerSluiceDressing
{
    internal static void Place(ShimmerSluiceLayout site)
    {
        site.DrainLakePassage();
        FitGates(site);
        PlaceLiquid(site, 13, 20, 30);
        PlaceLiquid(site, 24, 29, 30);
        PlaceLiquid(site, 36, 40, 30);
        PlaceLiquid(site, 72, 81, 55);
        PlaceLiquid(site, 100, 107, 62);

        PlaceObject(site, 10, 51, ItemID.WoodenCrate);
        PlaceObject(site, 12, 51, ItemID.WoodenCrate);
        PlaceObject(site, 10, 49, ItemID.WoodenCrate);
        PlaceObject(site, 20, 51, ItemID.WorkBench);
        PlaceObject(site, 21, 50, ItemID.Bottle);
        PlaceObject(site, 24, 51, ItemID.Keg);
        PlaceObject(site, 27, 51, ItemID.Sawmill);
        PlaceObject(site, 37, 51, ItemID.IronAnvil);

        PlaceObject(site, 38, 26, ItemID.WoodenChair);
        PlaceObject(site, 40, 26, ItemID.WoodenTable);
        PlaceObject(site, 41, 24, ItemID.Book);
        PlaceObject(site, 42, 24, ItemID.Candle);
        PlaceObject(site, 49, 26, ItemID.Bookcase);
        PlaceSign(site, 44, 26, "Ledger");

        PlaceObject(site, 61, 53, ItemID.InletPump);
        PlaceObject(site, 86, 53, ItemID.OutletPump);
        PlaceObject(site, 66, 53, ItemID.WoodenTable);
        PlaceObject(site, 70, 53, ItemID.SharpeningStation);
        PlaceObject(site, 108, 60, ItemID.WoodenCrate);
        PlaceObject(site, 122, 43, ItemID.WoodenChair);
        if (!PlaceSign(site, 22, 30, "ChannelHint")) PlaceWallSign(site, 22, 28, "ChannelHint");
        PlaceWallSign(site, 121, 57, "LastWatch");

        foreach (var (x, y) in new (int, int)[] { (18, 47), (27, 26), (39, 22), (52, 32), (58, 46),
            (67, 26), (73, 13), (77, 35), (87, 47), (96, 39), (113, 55), (113, 18), (128, 39) })
            Torch(site, x, y, 0);
        foreach (var (x, y) in new (int, int)[] { (16, 29), (37, 29), (92, 18), (118, 52), (135, 41) })
            Torch(site, x, y, TorchID.Shimmer);

        foreach (var (x, floor) in new (int, int)[] { (17, 51), (34, 51), (46, 52), (55, 53),
            (78, 53), (88, 53), (95, 57), (111, 60), (131, 43), (78, 17) })
        {
            Point p = site.ToWorld(x, floor - 1);
            WorldGen.PlaceSmallPile(p.X, p.Y, (x + floor) % 6, 0);
        }
    }

    private static void PlaceLiquid(ShimmerSluiceLayout site, int first, int last, int y)
    {
        for (int x = first; x <= last; x++)
        {
            Tile tile = Main.tile[site.ToWorld(x, y)];
            if (tile.HasTile) continue;
            tile.LiquidType = LiquidID.Shimmer;
            tile.LiquidAmount = 90;
        }
    }

    private static void FitGates(ShimmerSluiceLayout site)
    {
        // Vanilla's late wire cleanup also removes actuators. Fit every gate cell after that pass.
        for (int x = ShimmerSluicePlan.Left; x <= site.Plan.Right; x++)
        {
            var span = site.Plan.Span(x);
            for (int y = span.Top; y <= span.Bottom; y++)
                if (site.Plan.At(x, y).Shape == 'h') Gate(x, y);
        }
        for (int x = ShimmerSluiceLayout.LeverX; x >= 98; x--)
        {
            if (!WorldGen.SolidTile(site.ToWorld(x, ShimmerSluiceLayout.LeverFloor)) ||
                !WorldGen.SolidTile(site.ToWorld(x + 1, ShimmerSluiceLayout.LeverFloor))) continue;
            var p = site.ToWorld(x + (site.Inward == 1 ? 1 : 0), ShimmerSluiceLayout.LeverFloor - 1);
            if (!WorldGen.PlaceTile(p.X, p.Y, TileID.Lever, mute: true) || Main.tile[p].TileType != TileID.Lever) continue;
            // Late vanilla passes can put an altar on the original plinth. Extend the same wire to the free bay.
            for (int column = x; column <= 119; column++) Wire(column, 59);
            break;
        }
        // One continuous red circuit. The broken grille at the bottom is deliberately unwired.
        for (int y = 23; y <= 59; y++) Wire(119, y);
        for (int x = 119; x <= 130; x++) Wire(x, 40);

        void Wire(int x, int y)
        {
            Tile tile = Main.tile[site.ToWorld(x, y)];
            tile.RedWire = true;
        }

        void Gate(int x, int y)
        {
            Tile tile = Main.tile[site.ToWorld(x, y)];
            tile.HasActuator = true;
            tile.RedWire = true;
        }
    }

    private static bool PlaceObject(ShimmerSluiceLayout site, int left, int floor, int itemID, string stock = null, int facing = 1)
    {
        if (itemID < 0)
            return BuildingModFurniture.Place(itemID, site.ToWorld(left, floor), facing, site.Inward);
        var item = new Item(itemID);
        TileObjectData data = TileObjectData.GetTileData(item.createTile, item.placeStyle);
        if (data == null) return false;
        Point p = site.ToWorld(site.Inward == 1 ? left : left + data.Width - 1, floor - data.Height);
        if (item.createTile is TileID.Containers or TileID.Containers2)
            return BuildingChest.Place(new Point(p.X, p.Y + data.Height - 1), item, stock);
        return WorldGen.PlaceObject(p.X + data.Origin.X, p.Y + data.Origin.Y, item.createTile,
            mute: true, style: item.placeStyle, random: 0, direction: site.Inward * facing);
    }

    private static bool PlaceSign(ShimmerSluiceLayout site, int left, int floor, string textKey)
    {
        for (int x = left; x < left + 2; x++)
        {
            Tile support = Main.tile[site.ToWorld(x, floor)];
            support.Slope = SlopeType.Solid;
            support.IsHalfBlock = false;
        }
        for (int x = left; x < left + 2; x++)
        for (int y = floor - 2; y < floor; y++)
        {
            Tile tile = Main.tile[site.ToWorld(x, y)];
            if (tile.HasTile && tile.TileType == TileID.SmallPiles) tile.ClearTile();
        }
        if (!PlaceObject(site, left, floor, ItemID.Sign)) return false;
        return WriteSign(site.ToWorld(left, floor - 1), textKey);
    }

    private static void PlaceWallSign(ShimmerSluiceLayout site, int left, int top, string textKey)
    {
        Point p = site.ToWorld(site.Inward == 1 ? left : left + 1, top + 1);
        if (WorldGen.PlaceSign(p.X, p.Y, TileID.Signs)) WriteSign(p, textKey);
    }

    private static bool WriteSign(Point p, string textKey)
    {
        int id = Sign.ReadSign(p.X, p.Y);
        if (id < 0) return false;
        Sign.TextSign(id, Language.GetTextValue($"Mods.Luxcinder.ShimmerSluice.{textKey}"));
        return true;
    }

    private static void Torch(ShimmerSluiceLayout site, int x, int y, int style)
    {
        Point p = site.ToWorld(x, y);
        WorldGen.PlaceTile(p.X, p.Y, TileID.Torches, mute: true, style: style);
    }
}
