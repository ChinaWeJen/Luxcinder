using Luxcinder.Content.World.WholeBuildings;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusCrossingRuinPlacement
{
    internal const string FloatingBuildingKey = "OlympusCrossing.FloatingRuin";
    internal const int FloatingWaterlineRow = 17;
    internal const int ChainTop = OlympusCrossing.WaterY + 1;
    internal const int ChainOffset = 24;
    internal const int ChainEndOffset = 13;
    internal const int AirStationSpacing = 36;

    private static readonly Point FloatingChest = new(17, 11);
    private static readonly Point FloatingChestTopLeft = FloatingChest - new Point(0, 1);
    private static readonly Point FloatingLantern = new(15, 7);
    private static readonly Point FloatingPot = new(28, 10);

    internal static bool TryPlace(bool submerged, out Point origin)
    {
        var plan = submerged ? OlympusCrossingRuinPlans.Submerged : OlympusCrossingRuinPlans.Floating;
        ReadOnlySpan<int> sites = submerged ? [166, 188, 143] : [439, 417, 462];
        if (!Array.Exists(Main.chest, chest => chest == null))
        {
            origin = default;
            return false;
        }

        foreach (int site in sites)
        {
            int left = (int)MathF.Round(OlympusCrossing.FromLayoutX(site)) - plan.Width / 2;
            int top = OlympusCrossing.WaterY - FloatingWaterlineRow;
            if (submerged)
            {
                int firstBed = int.MaxValue;
                for (int x = left; x < left + plan.Width; x++)
                    firstBed = Math.Min(firstBed, OlympusCrossing.SeaFloorY(x));
                top = firstBed - plan.Height;
            }

            var bounds = new Rectangle(left, top, plan.Width, plan.Height);
            int chainX = left + ChainOffset;
            var chain = new Rectangle(chainX - 3, ChainTop, 7, top + ChainEndOffset - ChainTop + 1);
            if (!IsClear(bounds) || submerged && (!IsClear(chain) || !HasNaturalFooting(bounds)))
                continue;

            bool noLiquidCheck = WorldGen.noLiquidCheck;
            WorldGen.noLiquidCheck = true;
            try
            {
                origin = bounds.Location;
                PlacePlan(plan, origin);
                if (submerged)
                {
                    PlaceFooting(bounds);
                    PlaceChain(chainX, chain.Bottom - 1);
                    bounds.Height += FootingDepth(bounds);
                    WorldGen.RangeFrame(chain.Left - 1, chain.Top - 1, chain.Right + 1, chain.Bottom + 1);
                    for (int y = chain.Top; y < chain.Bottom; y += 48)
                        Sync(new Rectangle(chain.Left, y, chain.Width, Math.Min(48, chain.Bottom - y)));
                }
                WorldGen.RangeFrame(bounds.Left - 1, bounds.Top - 1, bounds.Right + 1, bounds.Bottom + 1);
                PlaceFurniture(origin, submerged);
                if (!submerged && !RegisterFloatingRuin(origin))
                    ModContent.GetInstance<Luxcinder>().Logger.Warn($"Could not register the floating crossing ruin at {origin}.");
                Sync(bounds);
                return true;
            }
            finally { WorldGen.noLiquidCheck = noLiquidCheck; }
        }
        origin = default;
        return false;
    }

    internal static bool RegisterFloatingRuin(Point origin)
    {
        var plan = OlympusCrossingRuinPlans.Floating;
        Rectangle bounds = new(origin.X, origin.Y, plan.Width, plan.Height);
        if (!WholeBuilding.FitsWorld(bounds))
            return false;

        Item lantern = ContentSamples.ItemsByType[ItemID.ChainLantern];
        ushort lanternTile = (ushort)lantern.createTile;
        var lanternData = TileObjectData.GetTileData(lanternTile, lantern.placeStyle);
        Rectangle chest = Chest.FindChest(origin.X + FloatingChestTopLeft.X, origin.Y + FloatingChestTopLeft.Y) >= 0
            ? FindFixture(FloatingChestTopLeft, 2, 2, TileID.Containers) : Rectangle.Empty;
        Rectangle lamp = lanternData != null
            ? FindFixture(FloatingLantern, lanternData.Width, lanternData.Height, lanternTile) : Rectangle.Empty;
        Rectangle pot = FindFixture(FloatingPot, 2, 2, TileID.Pots);

        return ModContent.GetInstance<WholeBuildingSystem>().RegisterAuthored(FloatingBuildingKey, bounds,
            FloatingWaterlineRow, FloatingChestTopLeft,
            (p, type) => BlockTypeAt(plan.Tiles[p.Y][p.X]) == type ||
                type == TileID.Containers && chest.Contains(p) || type == lanternTile && lamp.Contains(p) ||
                type == TileID.Pots && pot.Contains(p),
            (p, type) => WallTypeAt(plan.Walls[p.Y][p.X]) == type);

        Rectangle FindFixture(Point topLeft, int width, int height, ushort type)
        {
            Point world = origin + topLeft;
            for (int dy = 0; dy < height; dy++)
            for (int dx = 0; dx < width; dx++)
            {
                Tile tile = Main.tile[world.X + dx, world.Y + dy];
                if (!tile.HasTile || tile.TileType != type)
                    return Rectangle.Empty;
            }

            return new Rectangle(topLeft.X, topLeft.Y, width, height);
        }
    }

    private static bool IsClear(Rectangle bounds)
    {
        if (bounds.Height < 1 || !WorldGen.InWorld(bounds.Left, bounds.Top, 2) ||
            !WorldGen.InWorld(bounds.Right - 1, bounds.Bottom - 1, 2))
            return false;

        for (int y = bounds.Top; y < bounds.Bottom; y++)
        for (int x = bounds.Left; x < bounds.Right; x++)
        {
            Tile tile = Main.tile[x, y];
            if (tile.HasTile || tile.WallType != WallID.None || HasMechanism(tile) ||
                tile.LiquidAmount > 0 && tile.LiquidType != LiquidID.Water)
                return false;
        }

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (player.active && !player.dead && bounds.Contains(player.Center.ToTileCoordinates()))
                return false;
        }
        return true;
    }

    private static bool HasMechanism(Tile tile) =>
        tile.RedWire || tile.BlueWire || tile.GreenWire || tile.YellowWire || tile.HasActuator;

    private static bool HasNaturalFooting(Rectangle bounds)
    {
        for (int x = bounds.Left + 7; x <= bounds.Left + 41; x++)
        {
            int bed = OlympusCrossing.SeaFloorY(x);
            Tile ground = Main.tile[x, bed];
            if (!ground.HasTile || ground.TileType is not (TileID.Sand or TileID.Stone or TileID.Coralstone or TileID.Silt) ||
                ground.WallType != WallID.None || HasMechanism(ground))
                return false;

            for (int y = bounds.Bottom; y < bed; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile || tile.WallType != WallID.None || HasMechanism(tile) ||
                    tile.LiquidAmount > 0 && tile.LiquidType != LiquidID.Water)
                    return false;
            }
        }
        return FootingDepth(bounds) <= 20;
    }

    private static int FootingDepth(Rectangle bounds)
    {
        int depth = 0;
        for (int x = bounds.Left + 7; x <= bounds.Left + 41; x++)
            depth = Math.Max(depth, OlympusCrossing.SeaFloorY(x) - bounds.Bottom);
        return depth;
    }

    private static void PlaceFooting(Rectangle bounds)
    {
        for (int x = bounds.Left + 7; x <= bounds.Left + 41; x++)
        for (int y = bounds.Bottom; y < OlympusCrossing.SeaFloorY(x); y++)
            PlaceTile(x, y, TileID.Stone);
    }

    private static void PlacePlan(OlympusCrossingRuinPlans.Plan plan, Point origin)
    {
        for (int y = 0; y < plan.Height; y++)
        for (int x = 0; x < plan.Width; x++)
        {
            int worldX = origin.X + x, worldY = origin.Y + y;
            if (BlockTypeAt(plan.Tiles[y][x]) is ushort block)
                PlaceTile(worldX, worldY, block);

            ushort wall = WallTypeAt(plan.Walls[y][x]);
            if (wall != WallID.None)
                Main.tile[worldX, worldY].WallType = wall;
        }
        foreach (var (position, shape) in plan.Slopes)
        {
            Tile tile = Main.tile[origin.X + position.X, origin.Y + position.Y];
            tile.Slope = shape;
        }
    }

    private static ushort? BlockTypeAt(char symbol) => symbol switch
    {
        'B' => TileID.BorealWood, 'W' => TileID.WoodBlock, 'G' => TileID.GrayBrick,
        'S' => TileID.StoneSlab, 'Q' => TileID.SandstoneBrick, 'M' => TileID.BrownMossBrick,
        'P' => TileID.Platforms, 'R' => TileID.Rope,
        'T' => TileID.WoodenBeam, 'C' => TileID.Chain, _ => null
    };

    private static ushort WallTypeAt(char symbol) => symbol switch
    {
        'p' => WallID.Planked, 'w' => WallID.BorealWood, 'i' => WallID.IronBrick,
        'g' => WallID.GrayBrick, 's' => WallID.StoneSlab, _ => WallID.None
    };

    private static void PlaceChain(int x, int bottom)
    {
        for (int y = ChainTop; y <= bottom; y++)
            PlaceTile(x, y, TileID.Chain, PaintID.BrownPaint);
        // The flukes sit below the boat's deck. The chain leaves the center open for climbing.
        for (int direction = -1; direction <= 1; direction += 2)
        {
            int y = ChainTop + 2;
            for (int dx = 1; dx <= 3; dx++)
            {
                int worldX = x + dx * direction;
                PlaceTile(worldX, y, TileID.IronBrick, PaintID.BrownPaint);
            }
            int tip = x + 3 * direction;
            PlaceTile(tip, y - 1, TileID.IronBrick, PaintID.BrownPaint,
                direction > 0 ? SlopeType.SlopeDownLeft : SlopeType.SlopeDownRight);
        }
        for (int y = ChainTop; y <= bottom; y++)
            if (IsAirStation(y, bottom))
                Main.tile[x, y].WallType = WallID.IronBrick;
    }

    internal static bool IsAirStation(int y, int bottom) =>
        (y - ChainTop) % AirStationSpacing == 0 || y == bottom;

    private static void PlaceTile(int x, int y, ushort type, byte paint = 0, SlopeType slope = SlopeType.Solid)
    {
        Tile tile = Main.tile[x, y];
        tile.HasTile = true;
        tile.TileType = type;
        tile.IsHalfBlock = false;
        tile.Slope = slope;
        tile.TileColor = paint;
        tile.TileFrameX = 0;
        tile.TileFrameY = 0;
        if (Main.tileSolid[type] && !Main.tileSolidTop[type])
            tile.LiquidAmount = 0;
    }

    private static void PlaceFurniture(Point origin, bool submerged)
    {
        Point chest = origin + (submerged ? new Point(26, 21) : FloatingChest);
        string loot = submerged ? "Flipper:1 GillsPotion:4 Glowstick:24" : "HealingPotion:4 Glowstick:12 SilverCoin:40";
        if (!BuildingChest.Place(chest, ContentSamples.ItemsByType[submerged ? ItemID.WaterChest : ItemID.Chest], loot))
            ModContent.GetInstance<Luxcinder>().Logger.Warn($"Could not place the crossing ruin chest at {chest}.");

        if (submerged)
        {
            PlacePot(origin + new Point(12, 20), 3);
            PlacePot(origin + new Point(35, 20), 4);
        }
        else
        {
            Item lantern = ContentSamples.ItemsByType[ItemID.ChainLantern];
            var data = TileObjectData.GetTileData(lantern.createTile, lantern.placeStyle);
            if (data != null)
                WorldGen.PlaceObject(origin.X + FloatingLantern.X + data.Origin.X, origin.Y + FloatingLantern.Y + data.Origin.Y,
                    lantern.createTile, mute: true, style: lantern.placeStyle);
            PlacePot(origin + FloatingPot, 0);
        }
    }

    private static void PlacePot(Point topLeft, int style)
    {
        for (int dx = 0; dx < 2; dx++)
        for (int dy = 0; dy < 2; dy++)
        {
            PlaceTile(topLeft.X + dx, topLeft.Y + dy, TileID.Pots);
            Tile tile = Main.tile[topLeft.X + dx, topLeft.Y + dy];
            tile.TileFrameX = (short)(dx * 18);
            tile.TileFrameY = (short)((style * 2 + dy) * 18);
        }
    }

    private static void Sync(Rectangle bounds)
    {
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, bounds.Left, bounds.Top, bounds.Width, bounds.Height);
    }
}
