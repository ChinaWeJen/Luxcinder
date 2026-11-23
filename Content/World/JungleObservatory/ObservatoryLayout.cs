using Terraria.ID;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.JungleObservatory;

internal sealed record ObservatoryLayout(ObservatoryPlan Plan, Point Origin, int Direction,
    Point WestBank, Point FarBank, Point Cave, int[] Ground)
{
    internal Point At(int x, int y) => new(Origin.X + Direction * x, Origin.Y + y);
    private int LocalX(Point world) => (world.X - Origin.X) * Direction;
    private Rectangle World(Rectangle local) => new(At(Direction > 0 ? local.Left : local.Right - 1, local.Y).X,
        Origin.Y + local.Y, local.Width, local.Height);

    // These unaltered landings are exclusive endpoints. Each adjoining column is graded to meet it.
    private IEnumerable<(int X, int Floor, bool Surface)> Joins()
    {
        int west = LocalX(WestBank), east = LocalX(FarBank), mouth = LocalX(Cave);
        for (int x = west + 1; x < 1; x++)
            yield return (x, Grade(west, WestBank.Y - Origin.Y, 1, ObservatoryPlan.BridgeFloor, x), true);
        for (int x = ObservatoryPlan.EastBank + 1; x < east; x++)
            yield return (x, Grade(ObservatoryPlan.EastBank, 18, east, FarBank.Y - Origin.Y, x), true);
        for (int x = ObservatoryPlan.ExitX; x < mouth; x++)
            yield return (x, Grade(ObservatoryPlan.ExitX, ObservatoryPlan.ExitFloor, mouth, Cave.Y - Origin.Y, x), false);
    }

    private static int Grade(int a, int ay, int b, int by, int x) =>
        ay + (int)Math.Round((by - ay) * (x - a) / (double)(b - a));

    private int Foundation(int x, int floor, bool surface)
    {
        if (!surface) return floor + 1;
        int ground = Ground[At(x, floor).X] - Origin.Y;
        return Math.Max(floor + 1, ground);
    }

    private IEnumerable<Rectangle> ExtraCuts()
    {
        for (int x = 1; x <= ObservatoryPlan.EastBank; x++)
            yield return new(x, -36, 1, Plan.SurfaceTop[x] + 36);
        foreach (var (x, floor, surface) in Joins())
        {
            int top = surface ? -36 : floor - 6;
            yield return new(x, top, 1, Foundation(x, floor, surface) - top + 1);
        }
    }

    internal bool Fits(ObservatorySurvey terrain, bool checkReservations)
    {
        foreach (Rectangle local in Plan.Spans)
            if (!terrain.Clear(World(local))) return false;
        foreach (Rectangle local in ExtraCuts())
            if (!terrain.Clear(World(local))) return false;
        if (!checkReservations) return true;
        foreach (Rectangle local in Plan.Spans)
            if (!terrain.Unreserved(World(local))) return false;
        foreach (Rectangle local in ExtraCuts())
            if (!terrain.Unreserved(World(local))) return false;
        return true;
    }

    internal void Reserve()
    {
        foreach (Rectangle local in Plan.Spans.Concat(ExtraCuts()))
        {
            Rectangle area = World(local);
            GenVars.structures.AddProtectedStructure(area, 1);
            Seal(area);
        }
    }

    // Some vanilla decoration passes ignore StructureMap. Keep the future interiors solid
    // until the last pass so they cannot become treasure, traps, trees or flooded caves.
    private static void Seal(Rectangle area)
    {
        for (int x = area.Left; x < area.Right; x++)
        for (int y = area.Top; y < area.Bottom; y++)
        {
            Tile tile = Main.tile[x, y];
            tile.ClearEverything();
            tile.HasTile = true;
            tile.TileType = TileID.StoneSlab;
        }
    }

    internal void Build()
    {
        // A few vanilla passes place chests without checking StructureMap. Preserve any new
        // loot resting on the temporary cap by moving its inventory to a station chest.
        var cuts = Plan.Spans.Concat(ExtraCuts()).Select(World).ToArray();
        var loot = ObservatoryDressing.CollectGeneratedChests(cuts);
        foreach (Rectangle local in ExtraCuts())
        {
            Rectangle area = World(local);
            for (int y = area.Top; y < area.Bottom; y++)
                Main.tile[area.X, y].ClearEverything();
        }
        int platform = new Item(ItemID.RichMahoganyPlatform).placeStyle;
        foreach (Rectangle run in Plan.Spans)
        for (int y = run.Top; y < run.Bottom; y++)
        for (int x = run.Left; x < run.Right; x++)
        {
            var cell = Plan.CellAt(x, y);
            Tile t = Main.tile[At(x,y)];
            t.ClearEverything();
            t.WallType = cell.Wall;
            if (cell.Water)
            {
                t.LiquidType = LiquidID.Water;
                t.LiquidAmount = byte.MaxValue;
            }
            if (cell.Tile == 0) continue;
            t.HasTile = true;
            t.TileType = cell.Tile;
            if (cell.Tile == TileID.Platforms)
            {
                t.TileFrameY = (short)(platform * 18);
                if (cell.Stair != 0)
                    t.Slope = cell.Stair == Direction ? SlopeType.SlopeDownRight : SlopeType.SlopeDownLeft;
            }
            else if (cell.Tile is TileID.JunglePlants or TileID.JunglePlants2)
                t.TileFrameX = (short)(18 * WorldGen.genRand.Next(cell.Tile == TileID.JunglePlants ? 8 : 12));
        }
        foreach (var (x, floor, surface) in Joins())
        {
            int bottom = Foundation(x, floor, surface);
            for (int y = floor - 6; y <= bottom; y++)
            {
                Tile t = Main.tile[At(x,y)];
                t.WallType = surface ? WallID.None : WallID.JungleUnsafe;
                if (y < floor && (surface || y != floor - 6)) continue;
                t.HasTile = true;
                t.TileType = surface && y == floor ? TileID.JungleGrass : y == floor ? TileID.StoneSlab : TileID.Mud;
            }
        }
        BuildTree();
        Rectangle range = World(new(LocalX(WestBank), -37, Math.Max(LocalX(Cave), LocalX(FarBank)) - LocalX(WestBank) + 1,
            ObservatoryPlan.Height + 38));
        WorldGen.RangeFrame(range.Left - 1, range.Top - 1, range.Right + 1, range.Bottom + 1);
        ObservatoryDressing.Place(this, loot);
    }

    private void BuildTree()
    {
        // The tree has its own facing. Its low limb reaches back towards the pavilion in either layout.
        Point root = Direction > 0 ? Plan.RightTreeRoot : Plan.LeftTreeRoot;
        Point soil = At(root.X, root.Y);
        foreach (var part in Plan.Tree)
        {
            Tile tile = Main.tile[soil + part.Offset];
            // Keep the room behind the retaining wall free for its furniture.
            if (tile.LiquidAmount != 0 || tile.WallType != WallID.None) continue;
            if (tile.HasTile && tile.TileType is not (TileID.Mud or TileID.JungleGrass or
                TileID.JunglePlants or TileID.JunglePlants2 or TileID.JungleVines)) continue;
            tile.ClearTile();
            tile.HasTile = true;
            tile.TileType = part.Tile;
            tile.HasActuator = part.Actuated;
            tile.IsActuated = part.Actuated;
        }
    }
}
