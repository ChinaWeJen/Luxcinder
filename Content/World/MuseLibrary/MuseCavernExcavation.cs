using System.Runtime.CompilerServices;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.MuseLibrary;

internal sealed class MuseCavernExcavation
{
    internal readonly record struct Container(int Slot, Chest Chest, ushort TileType, int Style)
    {
        internal Rectangle Bounds => new(Chest.x, Chest.y, 2, 3);

        internal void Lift()
        {
            Main.chest[Slot] = null;
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 2; dy++)
                    Main.tile[Chest.x + dx, Chest.y + dy].ClearTile();
        }
    }

    private readonly List<Container> containers = [];
    private readonly HashSet<Point> movableCells = [];
    private readonly HashSet<Chest> movableChests = [];
    private readonly HashSet<int> looseGemTypes = [];
    internal bool AllowVanillaMinorStructures { get; }

    internal MuseCavernExcavation(bool allowVanillaMinorStructures = false)
    {
        AllowVanillaMinorStructures = allowVanillaMinorStructures;
        if (ModLoader.TryGetMod("ThoriumMod", out Mod thorium))
            foreach (string name in new[] { "PlacedGem", "Opal", "Aquamarine" })
                if (thorium.TryFind<ModTile>(name, out var gem)) looseGemTypes.Add(gem.Type);
        for (int slot = 0; slot < Main.chest.Length; slot++)
        {
            if (Main.chest[slot] is not { } chest || !string.IsNullOrEmpty(chest.name) || !WorldGen.InWorld(chest.x, chest.y, 8)) continue;
            Tile tile = Main.tile[chest.x, chest.y];
            int style = tile.TileFrameX / 36;
            if (!tile.HasTile || tile.TileType is not (TileID.Containers or TileID.Containers2) || tile.TileFrameX < 0 ||
                tile.TileFrameX % 36 != 0 || tile.TileFrameY != 0 ||
                TileObjectData.GetTileData(tile.TileType, style) is not { Width: 2, Height: 2 }) continue;

            var candidate = new Container(slot, chest, tile.TileType, style);
            if (!Ordinary(candidate) || !FinalStructurePlacement.AreUnreserved([candidate.Bounds], 3, allowVanillaMinorStructures)) continue;
            containers.Add(candidate);
            movableChests.Add(chest);
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 2; dy++) movableCells.Add(new(chest.x + dx, chest.y + dy));
        }
    }

    private bool Ordinary(Container candidate)
    {
        Rectangle area = candidate.Bounds;
        area.Inflate(2, 2);
        for (int x = area.Left; x < area.Right; x++)
            for (int y = area.Top; y < area.Bottom; y++)
            {
                Tile t = Main.tile[x, y];
                int dx = x - candidate.Chest.x, dy = y - candidate.Chest.y;
                if (ProtectedMaterial(t) || t.HasActuator || t.BlueWire || t.GreenWire || t.YellowWire) return false;
                if ((uint)dx < 2 && (uint)dy < 2 && (!t.HasTile || t.TileType != candidate.TileType ||
                    t.TileFrameX != candidate.Style * 36 + dx * 18 || t.TileFrameY != dy * 18)) return false;
            }
        return true;
    }

    internal FinalStructurePlacement Survey(Rectangle bounds) => new(bounds, this, movableChests, AllowVanillaMinorStructures);

    /// <summary>原始 SoA 数据版 IsProtected（与 <see cref="IsProtected(Point, Tile)"/> 等价），供 FinalStructurePlacement 大范围扫描使用。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool IsProtectedRaw(int x, int y, ushort type, ushort wall, bool hasTile, bool actuator,
        bool blueWire, bool greenWire, bool yellowWire, byte liquidAmount, int liquidType)
    {
        if (wall >= WallID.Count || Main.wallDungeon[wall] ||
            wall is WallID.LihzahrdBrickUnsafe or WallID.HiveUnsafe or WallID.LivingWoodUnsafe or WallID.SandstoneBrick ||
            (liquidAmount > 0 && liquidType == LiquidID.Shimmer) ||
            (hasTile && (type >= TileID.Count && !TileID.Sets.Ore[type] && !looseGemTypes.Contains(type) ||
                Main.tileDungeon[type] || type is TileID.LihzahrdBrick or TileID.LivingWood or
                    TileID.LivingMahogany or TileID.Hive or TileID.ShadowOrbs or TileID.Sunplate)))
            return true;
        if (actuator || blueWire || greenWire || yellowWire)
            return true;
        return hasTile && (TileID.Sets.BasicDresser[type] ||
            (TileID.Sets.BasicChest[type] && !movableCells.Contains(new Point(x, y))));
    }

    internal Container[] Intersecting(Rectangle[] areas) =>
        containers.Where(chest => areas.Any(chest.Bounds.Intersects)).ToArray();

    private bool IsProtected(Point p, Tile t) => ProtectedMaterial(t) || t.HasActuator || t.BlueWire || t.GreenWire || t.YellowWire ||
        t.HasTile && (TileID.Sets.BasicDresser[t.TileType] || TileID.Sets.BasicChest[t.TileType] && !movableCells.Contains(p));

    private bool ProtectedMaterial(Tile t)
    {
        ushort wall = t.WallType;
        return wall >= WallID.Count || Main.wallDungeon[wall] || wall is WallID.LihzahrdBrickUnsafe or WallID.HiveUnsafe or
            WallID.LivingWoodUnsafe or WallID.SandstoneBrick || t.LiquidAmount > 0 && t.LiquidType == LiquidID.Shimmer ||
        t.HasTile && (t.TileType >= TileID.Count && !TileID.Sets.Ore[t.TileType] && !looseGemTypes.Contains(t.TileType) ||
            Main.tileDungeon[t.TileType] || t.TileType is TileID.LihzahrdBrick or
                TileID.LivingWood or TileID.LivingMahogany or TileID.Hive or TileID.ShadowOrbs or TileID.Sunplate);
    }

    internal static void Rehouse(Container[] lifted, MuseCavernPlan plan, Point origin)
    {
        if (lifted.Length == 0) return;
        var shelves = new List<Point>();
        for (int x = 1 - MuseCavernPlan.WestExtension; x < -2; x++)
            for (int floor = 4; floor < plan.Height; floor++)
                if (FitsShelf(x, floor)) shelves.Add(origin + new Point(x, floor));
        foreach (var container in lifted)
        {
            var original = new Point(container.Chest.x, container.Chest.y);
            bool placed = false;
            foreach (Point floor in shelves.OrderBy(p => Math.Abs(p.X - original.X) + Math.Abs(p.Y - original.Y)))
            {
                if (!FitsShelf(floor.X - origin.X, floor.Y - origin.Y)) continue;
                int slot = WorldGen.PlaceChest(floor.X, floor.Y - 1, container.TileType, style: container.Style);
                if (slot < 0) continue;
                Main.chest[slot].item = container.Chest.item;
                placed = true;
                break;
            }
            if (!placed) throw new InvalidOperationException($"No safe cavern shelf for relocated chest at {original}.");
        }

        bool FitsShelf(int x, int floor)
        {
            for (int dx = 0; dx < 2; dx++)
            {
                int px = x + dx;
                if (plan[px, floor] == ' ') return false;
                Tile support = Main.tile[origin.X + px, origin.Y + floor];
                if (!support.HasTile || !Main.tileSolid[support.TileType] || Main.tileSolidTop[support.TileType] ||
                    support.IsHalfBlock || support.Slope != SlopeType.Solid || support.HasActuator) return false;
                for (int dy = 1; dy <= 4; dy++)
                {
                    if (plan[px, floor - dy] == ' ') return false;
                    Tile t = Main.tile[origin.X + px, origin.Y + floor - dy];
                    if (t.HasTile || t.LiquidAmount != 0) return false;
                }
            }
            return true;
        }
    }
}
