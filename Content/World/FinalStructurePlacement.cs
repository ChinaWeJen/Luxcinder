using Luxcinder.Content.World.FangCrimson;
using Luxcinder.Content.World.OlympusRange;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World;

internal sealed class FinalStructurePlacement
{
    private readonly Rectangle bounds;
    private readonly int[,] occupied;
    private readonly bool[] anyTile = Enumerable.Repeat(true, TileLoader.TileCount).ToArray();

    internal FinalStructurePlacement(Rectangle bounds, Func<Point, Tile, bool> important = null,
        IReadOnlySet<Chest> movableChests = null, bool allowVanillaMinorStructures = false, bool protectSpawn = true)
    {
        this.bounds = bounds;
        occupied = new int[bounds.Width + 1, bounds.Height + 1];
        RegisterProtectedExtras(movableChests, allowVanillaMinorStructures, protectSpawn);

        for (int x = 1; x <= bounds.Width; x++)
        {
            int column = 0;
            for (int y = 1; y <= bounds.Height; y++)
            {
                Point p = new(bounds.X + x - 1, bounds.Y + y - 1);
                Tile tile = Main.tile[p];
                if (occupied[x, y] != 0 || (important == null ? IsImportant(tile) : important(p, tile))) column++;
                occupied[x, y] = occupied[x - 1, y] + column;
            }
        }
    }

    /// <summary>MuseLibrary 专用：与 (bounds, excavation.IsProtected, movableChests, allowVanillaMinorStructures) 等价，
    /// 但用原始 SoA 数组扫描，避免大范围（含全图）逐格 Tile 属性读取。</summary>
    internal FinalStructurePlacement(Rectangle bounds, MuseLibrary.MuseCavernExcavation excavation,
        IReadOnlySet<Chest> movableChests, bool allowVanillaMinorStructures)
    {
        this.bounds = bounds;
        occupied = new int[bounds.Width + 1, bounds.Height + 1];
        RegisterProtectedExtras(movableChests, allowVanillaMinorStructures);

        TileTypeData[] types = Main.tile.GetData<TileTypeData>();
        TileWallWireStateData[] states = Main.tile.GetData<TileWallWireStateData>();
        WallTypeData[] walls = Main.tile.GetData<WallTypeData>();
        LiquidData[] liquids = Main.tile.GetData<LiquidData>();
        int h = Main.maxTilesY;
        int w = bounds.Width, height = bounds.Height;
        int bx = bounds.X, by = bounds.Y;
        for (int x = 1; x <= w; x++)
        {
            int column = 0;
            int gx = bx + x - 1;
            int baseIdx = gx * h + by;
            for (int y = 1; y <= height; y++)
            {
                int idx = baseIdx + y - 1;
                TileWallWireStateData st = states[idx];
                if (occupied[x, y] != 0 || excavation.IsProtectedRaw(gx, by + y - 1, types[idx].Type,
                    walls[idx].Type, st.HasTile, st.HasActuator, st.BlueWire, st.GreenWire, st.YellowWire,
                    liquids[idx].Amount, liquids[idx].LiquidType))
                    column++;
                occupied[x, y] = occupied[x - 1, y] + column;
            }
        }
    }

    private void RegisterProtectedExtras(IReadOnlySet<Chest> movableChests, bool allowVanillaMinorStructures, bool protectSpawn = true)
    {
        foreach (Rectangle area in OlympusRangeWorldGen.GetWorldGenExclusions(bounds, allowVanillaMinorStructures)) Protect(area);
        Protect(GenVars.UndergroundDesertLocation);
        if (protectSpawn)
            Protect(new Rectangle(Main.spawnTileX - 65, 0, 131, Math.Max(0, Main.spawnTileY + 55)));
        for (int i = 0; i < GenVars.numOasis; i++)
            Protect(new Rectangle(GenVars.oasisPosition[i].X - GenVars.oasisWidth[i] - 4,
                GenVars.oasisPosition[i].Y - 12, GenVars.oasisWidth[i] * 2 + 9, 40));
        if (OlympusRangeWorldGen.TryGetAquaticDepths(out Rectangle depths)) Protect(depths);
        foreach (var p in TileEntity.ByPosition.Keys) Protect(new Rectangle(p.X - 2, p.Y - 2, 5, 5));
        foreach (Chest chest in Main.chest)
            if (chest != null && movableChests?.Contains(chest) != true) Protect(new Rectangle(chest.x - 2, chest.y - 2, 7, 7));
        foreach (Sign sign in Main.sign)
            if (sign != null) Protect(new Rectangle(sign.x - 2, sign.y - 2, 6, 6));
    }

    private void Protect(Rectangle area)
    {
        var overlap = Rectangle.Intersect(bounds, area);
        for (int x = overlap.Left; x < overlap.Right; x++)
            for (int y = overlap.Top; y < overlap.Bottom; y++)
                occupied[x - bounds.Left + 1, y - bounds.Top + 1] = 1;
    }

    internal static bool IsImportant(Tile tile) => IsImportant(tile, allowBeachDecorations: false);

    internal static bool IsImportant(Tile tile, bool allowBeachDecorations)
    {
        ushort wall = tile.WallType;
        if (wall >= WallID.Count || Main.wallDungeon[wall] || Main.wallHouse[wall] ||
            wall is WallID.LihzahrdBrickUnsafe or WallID.HiveUnsafe or WallID.LivingWoodUnsafe ||
            tile.BlueWire || tile.GreenWire || tile.YellowWire || tile.HasActuator ||
            tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Shimmer) return true;
        if (!tile.HasTile) return false;
        ushort type = tile.TileType;
        if (allowBeachDecorations && type is TileID.PalmTree or TileID.BeachPiles or TileID.ShellPile or TileID.Sunflower)
            return false;
        if (type >= TileID.Count || Main.tileDungeon[type] || TileID.Sets.BasicChest[type] ||
            type is TileID.LihzahrdBrick or TileID.Sunplate or TileID.Hive or TileID.LivingWood or
                TileID.LivingMahogany or TileID.DemonAltar or TileID.ShadowOrbs)
            return true;
        return Main.tileFrameImportant[type] && !Main.tileCut[type] && !TileID.Sets.IsATreeTrunk[type] &&
            type is not (TileID.Pots or TileID.Stalactite or TileID.MinecartTrack or TileID.PressurePlates or
                TileID.Traps or TileID.Boulder or TileID.Explosives or TileID.Detonator or TileID.GeyserTrap or
                TileID.SmallPiles or TileID.LargePiles or TileID.LargePiles2 or TileID.ExposedGems or TileID.Heart or TileID.LifeFruit);
    }

    internal bool Clear(Rectangle area) => CountOccupied(area) == 0;

    internal int CountOccupied(Rectangle area)
    {
        if (!bounds.Contains(area)) return int.MaxValue;
        int x = area.Left - bounds.Left, y = area.Top - bounds.Top;
        int r = x + area.Width, b = y + area.Height;
        return occupied[r, b] - occupied[x, b] - occupied[r, y] + occupied[x, y];
    }

    internal bool Unreserved(Rectangle area) => GenVars.structures.CanPlace(area, anyTile);

    internal static bool AreUnreserved(Rectangle[] areas, int padding, bool allowVanillaMinorStructures = false)
    {
        var envelope = areas.Aggregate(Rectangle.Union);
        envelope.Inflate(padding, padding);
        var exclusions = OlympusRangeWorldGen.GetWorldGenExclusions(envelope, allowVanillaMinorStructures);
        var minorStructures = allowVanillaMinorStructures ? OlympusRangeWorldGen.GetVanillaMinorStructures(envelope) : [];
        var anyTile = Enumerable.Repeat(true, TileLoader.TileCount).ToArray();
        foreach (var area in areas)
        {
            var padded = area;
            padded.Inflate(padding, padding);
            // The permissive survey already checked the tile contents. StructureMap cannot
            // make an exception for a native microstructure, so use the recorded exclusions there.
            if (exclusions.Any(padded.Intersects) ||
                !minorStructures.Any(padded.Intersects) && !GenVars.structures.CanPlace(area, anyTile, padding)) return false;
        }
        return true;
    }

    internal static Rectangle Mainland(int top) => new(45, top, Main.maxTilesX - 90, Main.UnderworldLayer - 16 - top);

    internal static int? SurfaceAt(int x)
    {
        int bottom = Math.Min(Main.UnderworldLayer - 20, (int)Main.worldSurface + 75);
        for (int y = Math.Max(18, (int)GenVars.worldSurfaceLow - 105); y < bottom; y++)
        {
            Tile tile = Main.tile[x, y];
            if (!tile.HasTile || !Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType] ||
                TileID.Sets.IsATreeTrunk[tile.TileType] || tile.TileType is TileID.Cloud or TileID.RainCloud or TileID.SnowCloud or
                    TileID.Sunplate or TileID.LeafBlock or TileID.LivingWood or TileID.LivingMahogany or TileID.LivingMahoganyLeaves) continue;
            int support = 0;
            for (int depth = 1; depth <= 24; depth++)
                if (WorldGen.SolidTile(x, y + depth)) support++;
            if (support >= 17) return y;
        }
        return null;
    }

    internal static Rectangle Landing(Point floor, int outwards) =>
        new(floor.X + (outwards < 0 ? -5 : 0), floor.Y - 6, 6, 8);

    internal static void OpenLanding(Rectangle area, ushort material, bool surface = false)
    {
        for (int x = area.Left; x < area.Right; x++)
            for (int y = area.Top; y < area.Bottom; y++)
            {
                Tile tile = Main.tile[x, y];
                FangArenaTileSnapshot.ClearNativeData(tile);
                tile.WallType = surface ? WallID.None : WallID.CaveUnsafe;
                if (y < area.Bottom - 2) continue;
                tile.HasTile = true;
                tile.TileType = material;
            }
        WorldGen.RangeFrame(area.Left, area.Top, area.Right - 1, area.Bottom - 1);
    }

    internal IEnumerable<Point> Find(Rectangle footprint, Point target, Func<int, int?> surface = null,
        Func<int, bool> originFilter = null) =>
        Find([footprint], target, surface, originFilter);

    internal IEnumerable<Point> Find(Rectangle[] footprint, Point target, Func<int, int?> surface = null,
        Func<int, bool> originFilter = null)
    {
        Rectangle envelope = footprint.Aggregate(Rectangle.Union);
        if (envelope.Width > bounds.Width || envelope.Height > bounds.Height) yield break;
        Rectangle[] pieces = footprint.OrderByDescending(area => area.Width * area.Height).ToArray();
        var columns = Enumerable.Range(bounds.Left - envelope.Left, bounds.Width - envelope.Width + 1)
            .Where(x => originFilter?.Invoke(x) ?? true)
            .OrderBy(x => Math.Abs(x - target.X)).ToArray();
        var rows = Enumerable.Range(bounds.Top - envelope.Top, bounds.Height - envelope.Height + 1)
            .OrderBy(y => Math.Abs(y - target.Y));
        if (surface != null)
        {
            foreach (int x in columns)
                if (surface(x) is int y && Fits(x, y)) yield return new(x, y);
            yield break;
        }
        foreach (int y in rows)
            foreach (int x in columns)
                if (Fits(x, y)) yield return new(x, y);

        bool Fits(int x, int y)
        {
            foreach (var piece in pieces)
            {
                var area = piece;
                area.Offset(x, y);
                if (!Clear(area)) return false;
            }
            foreach (var piece in pieces)
            {
                var area = piece;
                area.Offset(x, y);
                if (!Unreserved(area)) return false;
            }
            return true;
        }
    }

    internal static bool TryBuild(Mod mod, string name, IEnumerable<Rectangle> areas, Action build)
    {
        var columns = new Dictionary<int, List<(int Top, int Bottom)>>();
        foreach (Rectangle area in areas)
        {
            var padded = area;
            padded.Inflate(3, 3);
            if (!WorldGen.InWorld(padded.Left, padded.Top, 1) || !WorldGen.InWorld(padded.Right - 1, padded.Bottom - 1, 1))
                return false;
            for (int x = padded.Left; x < padded.Right; x++)
            {
                if (!columns.TryGetValue(x, out var spans)) columns[x] = spans = [];
                spans.Add((padded.Top, padded.Bottom));
            }
        }

        var saved = new List<(Point Location, FangArenaTileSnapshot Tile)>();
        foreach (var (x, spans) in columns)
        {
            int previousBottom = 0;
            foreach (var (top, bottom) in spans.OrderBy(span => span.Top))
            {
                for (int y = Math.Max(previousBottom, top); y < bottom; y++) saved.Add((new(x, y), new(Main.tile[x, y])));
                previousBottom = Math.Max(previousBottom, bottom);
            }
        }
        var chests = (Chest[])Main.chest.Clone();
        var signs = (Sign[])Main.sign.Clone();
        try
        {
            build();
            return true;
        }
        catch (Exception ex)
        {
            foreach (var (location, tile) in saved) tile.Restore(Main.tile[location]);
            Array.Copy(chests, Main.chest, chests.Length);
            Array.Copy(signs, Main.sign, signs.Length);
            mod.Logger.Warn($"[{name}] Rolled back failed construction at {saved.FirstOrDefault().Location}.", ex);
            return false;
        }
    }
}
