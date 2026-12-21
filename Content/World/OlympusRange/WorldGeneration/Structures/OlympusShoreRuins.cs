using Luxcinder.Configs;
using Luxcinder.Content.Items.Vehicles;
using Terraria.Enums;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

internal static partial class OlympusShoreRuins
{
    private const string TextRoot = "Mods.Luxcinder.OlympusVoyage.";
    private const int Headroom = 5;
    private const int EastWidth = 150;

    internal static void BuildMainland()
    {
        if (!LuxcinderWorldGenConfig.Instance.EnableOlympusRange) return;
        var mod = ModContent.GetInstance<Luxcinder>();
        bool hasOcean = TryFindEastShore(out int shore, out int water);
        if (!hasOcean)
        {
            shore = Main.maxTilesX - 220;
            water = FinalStructurePlacement.SurfaceAt(shore - 20) ?? (int)Main.worldSurface;
            mod.Logger.Info($"[OlympusEastHarbor] Using the eastern land shelf at ({shore}, {water}).");
        }

        int firstEnd = Math.Max(EastWidth + 20, shore - 220);
        int lastEnd = Math.Min(shore + 28, EastOceanProbe() - 34);
        int firstColumn = firstEnd - EastWidth + 1;
        var coast = new int[lastEnd - firstColumn + 1];
        for (int x = firstColumn; x <= lastEnd; x++)
            coast[x - firstColumn] = FindGround(x, water - 140, Math.Min(water + 115, Main.maxTilesY - 9));

        int shoreEnd = shore - 1;
        foreach (int right in Enumerable.Range(firstEnd, lastEnd - firstEnd + 1).OrderBy(x => Math.Abs(x - shoreEnd)))
        {
            int left = right - EastWidth + 1;
            int[] ground = coast.AsSpan(left - firstColumn, EastWidth).ToArray();
            int[] interior = ground.Skip(32).Take(86).Where(y => y > 0).Order().ToArray();
            int reference = interior.Length != 0 ? Math.Min(water, interior[interior.Length / 2] + 14) : water;
            var plan = new HarborPlan(water, Main.ActiveWorldFileData.Seed);
            plan.EastTerrace(left, ground, reference);

            int X(int authored) => left + authored;
            plan.Hall(X(7), X(43), rise: 22, broken: true);
            plan.Colonnade(X(45), X(57), rise: 17);
            plan.Gate(X(57), X(104), rise: 32, breach: 7, shift: -2);
            plan.ThreePeaks(X(105), X(128));
            plan.BrokenColumn(X(132), 11);
            plan.BrokenColumn(X(139), 7);
            plan.Sign(X(142), "EastHarborSign");
            if (hasOcean && Math.Abs(right - shore) <= 8)
                plan.SubmergedFootings(Math.Max(right + 1, shore + 2), shore + 28);
            if (!plan.TryPlanBoatChest(X(7), X(43))) continue;
            if (!plan.TryBuild("OlympusEastHarbor")) continue;
            return;
        }
        mod.Logger.Warn($"[OlympusEastHarbor] No clear {EastWidth}-tile footprint near the eastern shore ({shore}, {water}); surveyed ends {firstEnd}..{lastEnd}.");
    }

    internal static bool BuildWestHarbor(int landing, int shore, int deck, int water)
    {
        int left = shore - 31, right = shore + 128;
        var logger = ModContent.GetInstance<Luxcinder>().Logger;
        if (!TryReadGround(left, right, deck - 70, water + 96, out int[] ground))
        {
            logger.Warn($"[OlympusWestHarbor] No continuous foundation in columns {left}..{right}.");
            return false;
        }
        int[] road = LevelRoad(ground.Length, [
            new(0, deck), new(26, deck), new(47, deck - 3), new(62, deck - 3),
            new(83, deck - 10), new(117, deck - 10), new(140, deck - 19), new(159, ground[^1])], ground);
        var plan = new HarborPlan(water, Main.ActiveWorldFileData.Seed);
        if (!plan.Terrace(left, ground, road, breakwater: true))
        {
            logger.Warn($"[OlympusWestHarbor] The road could not fit the shore in columns {left}..{right}.");
            return false;
        }

        plan.CollapsedBridge(landing, left - 1, deck);
        plan.Quay(left, shore + 5);
        plan.Beacon(left + 2, left + 22);
        plan.ThreePeaks(shore + 3, shore + 24);
        plan.Gate(shore + 31, shore + 87, rise: 36, breach: 4, shift: 4);
        plan.Colonnade(shore + 86, shore + 108, rise: 22);
        plan.Hall(shore + 106, right - 3, rise: 19, broken: false);
        plan.BrokenColumn(shore + 27, 11);
        plan.Sign(shore + 1, "WestHarborSign");
        return plan.TryBuild("OlympusWestHarbor", includesSpawn: true);
    }

    internal static bool BuildWestBridge(int landing, int shore, int deck, int water)
    {
        int right = landing;
        while (right <= shore && !Ground(right, deck)) right++;
        if (right > shore || right <= landing) return false;
        var plan = new HarborPlan(water, Main.ActiveWorldFileData.Seed);
        plan.CollapsedBridge(landing, right - 1, deck);
        return plan.TryBuild("OlympusWestBridge", includesSpawn: true);
    }

    private static bool TryFindEastShore(out int shore, out int water)
    {
        shore = water = 0;
        int minY = Math.Max(32, (int)GenVars.worldSurfaceLow - 90);
        int maxY = Math.Min(Main.maxTilesY - 32, (int)Main.worldSurface + 130);
        int gateProbe = EastOceanProbe();
        int surveyLimit = Main.maxTilesX - 460;
        foreach (int probe in new[] { gateProbe, gateProbe + 12, gateProbe - 16, gateProbe - 32 })
            for (int y = minY; y < maxY; y++)
            {
                if (Main.tile[probe, y - 1].LiquidAmount != 0 || !Wet(probe, y) || !Wet(probe, y + 1)) continue;
                int x = probe;
                while (x >= surveyLimit && Wet(x, y) && Wet(x, y + 1)) x--;
                if (x < surveyLimit || probe - x < 42) continue;
                shore = x + 1;
                water = y;
                return true;
            }
        return false;
    }

    private static int EastOceanProbe()
    {
        int gate = (int)(OlympusMainlandSea.GateX / 16f);
        return gate >= Main.maxTilesX - 150 && gate < Main.maxTilesX - 18 ? gate + 5 : Main.maxTilesX - 73;
    }

    private static bool TryReadGround(int left, int right, int top, int bottom, out int[] ground)
    {
        ground = new int[right - left + 1];
        for (int x = left; x <= right; x++)
        {
            int y = FindGround(x, top, bottom);
            if (y == 0) return false;
            ground[x - left] = y;
        }
        return true;
    }

    private static int FindGround(int x, int top, int bottom)
    {
        for (int y = Math.Max(top, 12); y <= bottom; y++)
        {
            if (!Ground(x, y)) continue;
            int footing = 0;
            for (int depth = 1; depth <= 7; depth++)
                if (Ground(x, y + depth)) footing++;
            if (footing >= 5) return y;
        }
        return 0;
    }

    private static bool Ground(int x, int y)
    {
        Tile tile = Main.tile[x, y];
        return tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType] &&
            tile.TileType is not (TileID.WoodBlock or TileID.BorealWood or TileID.Cloud or TileID.RainCloud or TileID.SnowCloud) &&
            !TileID.Sets.IsATreeTrunk[tile.TileType];
    }

    private static bool Wet(int x, int y) => OlympusMainlandSea.IsOpenWater(Main.tile[x, y]);

    private static int[] LevelRoad(int width, Point[] anchors, int[] ground = null)
    {
        var road = new int[width];
        for (int a = 1; a < anchors.Length; a++)
        {
            Point from = anchors[a - 1], to = anchors[a];
            for (int x = from.X; x <= to.X; x++)
            {
                int row = (int)MathF.Round(MathHelper.Lerp(from.Y, to.Y, (x - from.X) / (float)(to.X - from.X)));
                road[x] = ground == null ? row : Math.Clamp(row, ground[x] - 31, ground[x] + 16);
            }
        }
        for (int i = 1; i < road.Length; i++) road[i] = Math.Clamp(road[i], road[i - 1] - 1, road[i - 1] + 1);
        for (int i = road.Length - 2; i >= 0; i--) road[i] = Math.Clamp(road[i], road[i + 1] - 1, road[i + 1] + 1);
        return road;
    }

    private sealed partial class HarborPlan(int water, int seed)
    {
        private readonly record struct Block(ushort Type, SlopeType Slope, bool Half);
        private readonly Dictionary<Point, Block> blocks = [];
        private readonly Dictionary<Point, ushort> walls = [];
        private readonly HashSet<Point> excavation = [];
        private readonly List<Rectangle> gradedShore = [];
        private readonly List<Point> lamps = [];
        private readonly List<(Point Ground, string Key)> signs = [];
        private readonly Dictionary<int, int> floor = [];
        private Point? boatChestFloor;

        private void Stone(int x, int y, ushort type, SlopeType slope = SlopeType.Solid, bool half = false)
        {
            blocks[new(x, y)] = new(type, slope, half);
        }

        private void Wall(int x, int y, ushort type) => walls[new(x, y)] = type;

        private int Grain(int x, int y) => (int)(unchecked((uint)(seed + x * 1069 + y * 733) * 2654435761u) >> 24);

        internal bool TryPlanBoatChest(int left, int right)
        {
            int center = (left + right) / 2;
            foreach (int x in Enumerable.Range(left + 1, right - left - 2).OrderBy(x => Math.Abs(x - center)))
            {
                int y = floor[x];
                if (floor[x + 1] != y || blocks[new(x, y)].Slope != SlopeType.Solid ||
                    blocks[new(x + 1, y)].Slope != SlopeType.Solid)
                    continue;

                var footprint = new Rectangle(x, y - 2, 2, 2);
                if (blocks.Keys.Any(footprint.Contains)) continue;
                boatChestFloor = new Point(x, y);
                return true;
            }
            return false;
        }

        internal bool TryBuild(string name, bool includesSpawn = false)
        {
            var gradedEdges = gradedShore.SelectMany(strip => new[] { strip.Location, new Point(strip.X, strip.Bottom - 1) });
            var touched = blocks.Keys.Concat(walls.Keys).Concat(excavation).Concat(gradedEdges)
                .Concat(lamps).Concat(signs.Select(sign => sign.Ground));
            Rectangle[] columns = touched.GroupBy(point => point.X).Select(group =>
            {
                int top = group.Min(point => point.Y), bottom = group.Max(point => point.Y);
                return new Rectangle(group.Key, top, 1, bottom - top + 1);
            }).ToArray();
            if (columns.Length == 0) return false;
            Rectangle bounds = columns.Aggregate(Rectangle.Union);
            bounds.Inflate(3, 3);
            if (!WorldGen.InWorld(bounds.Left, bounds.Top, 4) || !WorldGen.InWorld(bounds.Right, bounds.Bottom, 4)) return false;

            var survey = new FinalStructurePlacement(bounds, (_, tile) =>
                FinalStructurePlacement.IsImportant(tile, allowBeachDecorations: true), protectSpawn: !includesSpawn);
            foreach (Rectangle strip in columns)
            {
                bool unreserved = survey.Unreserved(strip);
                int occupied = survey.CountOccupied(strip);
                if (!unreserved || occupied > 0)
                {
                    ModContent.GetInstance<Luxcinder>().Logger.Debug($"[{name}] Occupied footprint at {strip}; " +
                        $"unreserved={unreserved}, occupied tiles={occupied}.");
                    return false;
                }
            }

            var mod = ModContent.GetInstance<Luxcinder>();
            if (!FinalStructurePlacement.TryBuild(mod, name, columns, () => Write(bounds))) return false;
            foreach (Rectangle strip in columns) GenVars.structures.AddProtectedStructure(strip);
            mod.Logger.Info($"[{name}] Generated ruins at {bounds.Location}, walkway width {floor.Count}, " +
                $"footprint width {bounds.Width - 6}, shore water row {water}.");
            return true;
        }

        private void Write(Rectangle bounds)
        {
            bool quiet = WorldGen.noLiquidCheck;
            WorldGen.noLiquidCheck = true;
            try
            {
                foreach (Rectangle strip in gradedShore)
                    for (int y = strip.Top; y < strip.Bottom; y++)
                        FangCrimson.FangArenaTileSnapshot.ClearNativeData(Main.tile[strip.X, y]);
                foreach (Point p in excavation) Main.tile[p].ClearTile();
                foreach (var (p, type) in walls)
                {
                    Tile tile = Main.tile[p];
                    tile.WallType = type;
                    tile.WallColor = PaintID.None;
                }
                foreach (var (p, block) in blocks)
                {
                    Tile tile = Main.tile[p];
                    tile.ClearTile();
                    tile.HasTile = true;
                    tile.TileType = block.Type;
                    tile.TileColor = PaintID.None;
                    tile.Slope = block.Slope;
                    tile.IsHalfBlock = block.Half;
                    tile.LiquidAmount = 0;
                }
                WorldGen.RangeFrame(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
                foreach (var lamp in lamps)
                    WorldGen.PlaceTile(lamp.X, lamp.Y, TileID.Torches, mute: true);
                foreach (var (ground, key) in signs) WriteSign(ground, key);
                if (boatChestFloor is Point chestFloor)
                    WriteBoatChest(chestFloor);
                foreach (var (x, y) in floor)
                    for (int yy = y - 3; yy < y; yy++)
                    {
                        Tile tile = Main.tile[x, yy];
                        if (tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType])
                            throw new InvalidOperationException($"Port walkway obstructed at ({x}, {yy}).");
                    }
            }
            finally { WorldGen.noLiquidCheck = quiet; }
        }

        private static void WriteBoatChest(Point ground)
        {
            for (int x = ground.X; x <= ground.X + 1; x++)
                for (int y = ground.Y - 2; y < ground.Y; y++)
                    Main.tile[x, y].LiquidAmount = 0;

            int index = WorldGen.PlaceChest(ground.X, ground.Y - 1, TileID.Containers,
                style: ContentSamples.ItemsByType[ItemID.WaterChest].placeStyle);
            if (index < 0)
                throw new InvalidOperationException($"Could not place the voyage boat chest at {ground}.");
            Main.chest[index].item[0] = new Item(ModContent.ItemType<OlympusBoatItem>());
        }

        private static void WriteSign(Point ground, string key)
        {
            var data = TileObjectData.GetTileData(TileID.Signs, 0);
            if (!WorldGen.PlaceObject(ground.X + data.Origin.X, ground.Y - data.Height + data.Origin.Y, TileID.Signs))
                throw new InvalidOperationException($"Could not place harbor sign at {ground}.");
            int index = Terraria.Sign.ReadSign(ground.X, ground.Y - 1);
            if (index < 0) throw new InvalidOperationException($"Could not allocate harbor sign at {ground}.");
            Terraria.Sign.TextSign(index, Language.GetTextValue(TextRoot + key));
        }
    }
}
