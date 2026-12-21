using Terraria.ID;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

internal static partial class OlympusMinorRuins
{
    internal enum Kind { TideGauge, BrokenChannel, RopeShelter, SnowSurvey, Cistern, MineRamp, CliffBeacon, MooringGate }

    internal sealed record Site(Kind Type, Point Floor, int[] Ground, int Height, bool Mirror)
    {
        internal Rectangle Bounds => new(Floor.X, Floor.Y - Height, Ground.Length, Ground.Max() - Floor.Y + Height + 2);
    }

    internal static (int Width, int Height) Size(Kind kind) => kind switch
    {
        Kind.TideGauge => (14, 7), Kind.BrokenChannel => (26, 9), Kind.RopeShelter => (15, 11),
        Kind.SnowSurvey => (SnowArchWidth, SnowArchHeight), Kind.Cistern => (20, 11), Kind.MineRamp => (24, 13),
        Kind.CliffBeacon => (16, 10), _ => (19, 10)
    };

    internal static Site SurveyShelf(Kind kind, int center, Func<int, int> surface, int maxRise, bool mirror)
    {
        var (width, height) = Size(kind);
        int left = center - width / 2;
        int[] ground = Enumerable.Range(left, width).Select(surface).ToArray();
        int floor = ground.Min();
        if (ground.Max() - floor > maxRise || ground[0] - floor > 4 || ground[^1] - floor > 4 ||
            Math.Abs(surface(left - 2) - floor) > 5 || Math.Abs(surface(left + width + 1) - floor) > 5)
            return null;
        return new(kind, new(left, floor), ground, height, mirror);
    }

    internal static bool Place(Site site, bool wet = false)
    {
        if (!GenVars.structures.CanPlace(site.Bounds, padding: 2) || !HasRoom(site, wet)) return false;
        Build(site);
        GenVars.structures.AddProtectedStructure(site.Bounds, 2);
        OlympusIslandExplorationWorld.Record(site.Type, site.Floor);
        return true;
    }

    private static bool HasRoom(Site site, bool wet)
    {
        Rectangle area = site.Bounds;
        for (int x = area.Left; x < area.Right; x++)
            for (int y = area.Top; y <= site.Ground[x - area.Left]; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile && (y < site.Ground[x - area.Left] || !NaturalGround(tile.TileType))) return false;
                if (wet != (tile.LiquidAmount > 0) && y < site.Ground[x - area.Left]) return false;
            }
        return true;
    }

    internal static bool NaturalRock(ushort type) => type is TileID.Stone or TileID.Granite or TileID.Marble;

    private static bool NaturalGround(ushort type) => NaturalRock(type) || type is TileID.Grass or TileID.Dirt or
        TileID.Sand or TileID.Silt or TileID.SnowBlock or TileID.IceBlock;

    internal static void Build(Site site)
    {
        int width = site.Ground.Length;
        bool wet = site.Type == Kind.MooringGate;
        for (int i = 0; i < width; i++)
        {
            int x = site.Floor.X + i;
            for (int y = site.Floor.Y; y <= site.Ground[i]; y++)
            {
                // Keep the top course flush with the approach and leave exposed natural rock at the ends.
                if (y == site.Ground[i] && y > site.Floor.Y && Main.tile[x, y].HasTile) continue;
                ushort type = (i + y) % 7 == 0 ? TileID.GrayBrick : TileID.StoneSlab;
                Put(x, y, type);
            }
        }

        switch (site.Type)
        {
            case Kind.TideGauge:
                Pier(2, 4); Pier(10, 2);
                Back(3, 1, 1, 3, WallID.CopperBrick);
                Back(4, 1, 5, 2);
                Supply(7, ItemID.Rope, 24, ItemID.Torch, 8);
                break;
            case Kind.BrokenChannel:
                Pier(2, 2); Pier(23, 1);
                Back(3, 2, 8, 3); Back(15, 1, 8, 2);
                Back(3, 5, 8, 1, WallID.StoneSlab); Back(15, 3, 8, 1, WallID.StoneSlab);
                break;
            case Kind.RopeShelter:
                Pier(2, 2); Pier(11, 1);
                Back(3, 1, 7, 4); Back(3, 5, 1, 2, WallID.Wood); Back(9, 5, 1, 2, WallID.Wood);
                Back(2, 7, 9, 1, WallID.Wood);
                Supply(7, ItemID.Torch, 12, ItemID.WoodPlatform, 12);
                break;
            case Kind.SnowSurvey:
                BuildSnowArch(site);
                break;
            case Kind.Cistern:
                Pier(2, 2); Pier(16, 2);
                Back(3, 1, 12, 3); Back(3, 4, 4, 1, WallID.StoneSlab);
                Supply(12, ItemID.Glowstick, 12, ItemID.Rope, 24);
                break;
            case Kind.MineRamp:
                Back(3, 1, 10, 2); Back(13, 3, 8, 2); Back(5, 3, 1, 4, WallID.Wood); Back(19, 5, 1, 3, WallID.Wood);
                for (int i = 8; i < 21; i++) WorldGen.PlaceTile(At(i), site.Floor.Y - 2 - (i - 8) / 5, TileID.Platforms, mute: true);
                break;
            case Kind.CliffBeacon:
                Pier(12, 3); Pier(2, 1);
                Back(5, 1, 7, 2);
                WorldGen.PlaceTile(At(12), site.Floor.Y - 4, TileID.Torches, mute: true);
                Supply(6, ItemID.GillsPotion, 2, ItemID.Glowstick, 12);
                break;
            case Kind.MooringGate:
                Pier(5, 4, TileID.Coralstone); Pier(13, 2, TileID.Coralstone);
                Back(5, 3, 2, 3); Back(7, 5, 7, 1, WallID.StoneSlab); Back(12, 3, 2, 2);
                break;
        }

        Rectangle area = site.Bounds;
        WorldGen.RangeFrame(area.Left - 1, area.Top - 1, area.Right, area.Bottom);

        int At(int offset) => site.Floor.X + (site.Mirror ? width - 1 - offset : offset);

        void Pier(int offset, int height, ushort material = TileID.GrayBrick)
        {
            for (int dy = 1; dy <= height; dy++)
                Put(At(offset), site.Floor.Y - dy, material);
            if (height > 1 && !wet) Put(At(offset + 1), site.Floor.Y - 1, TileID.StoneSlab);
        }

        void Back(int offset, int bottom, int length, int height, ushort wall = WallID.GrayBrick)
        {
            // Recess the silhouette into the wall so the walking line stays open.
            for (int i = offset; i < offset + length; i++)
                for (int dy = bottom; dy < bottom + height; dy++) Main.tile[At(i), site.Floor.Y - dy].WallType = wall;
        }

        void Supply(int offset, int first, int count, int second, int otherCount)
        {
            int x = Math.Min(At(offset), At(offset + 1));
            int index = WorldGen.PlaceChest(x, site.Floor.Y - 1, TileID.Containers, notNearOtherChests: false);
            if (index < 0) return;
            Main.chest[index].item[0].SetDefaults(first);
            Main.chest[index].item[0].stack = count;
            Main.chest[index].item[1].SetDefaults(second);
            Main.chest[index].item[1].stack = otherCount;
        }
    }

    internal static void Put(int x, int y, ushort type)
    {
        Tile tile = Main.tile[x, y];
        if (tile.HasTile) tile.ClearTile();
        tile.HasTile = true;
        tile.TileType = type;
        tile.IsHalfBlock = false;
        tile.Slope = SlopeType.Solid;
        tile.LiquidAmount = 0;
    }
}
