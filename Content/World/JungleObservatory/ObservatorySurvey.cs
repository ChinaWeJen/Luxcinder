using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.JungleObservatory;

internal sealed class ObservatorySurvey
{
    private readonly Rectangle area;
    private readonly int[,] blocked;
    private readonly bool[] allTiles = new bool[TileLoader.TileCount];
    internal readonly int[] Ground = new int[Main.maxTilesX];
    internal readonly int[] SurfaceCoverTop = new int[Main.maxTilesX];
    private const int SurfaceOverhangClearance = 72;
    internal readonly int[] DistanceToJungle = new int[Main.maxTilesX];
    internal int West => area.Left;
    internal int East => area.Right - 1;
    internal int JungleLeft { get; }
    internal int JungleRight { get; }

    internal ObservatorySurvey(ObservatoryPlan plan)
    {
        // Vanilla only records the final jungle bounds when it spreads grass. The mud body
        // and its generation origin already exist when the site is first reserved.
        int radius = Main.maxTilesX / 8;
        bool known = GenVars.jungleMaxX - GenVars.jungleMinX > ObservatoryPlan.EastBank;
        JungleLeft = Math.Max(170, (known ? GenVars.jungleMinX : GenVars.jungleOriginX - radius) - 80);
        JungleRight = Math.Min(Main.maxTilesX - 170, (known ? GenVars.jungleMaxX : GenVars.jungleOriginX + radius) + 80);
        int left = Math.Max(50, JungleLeft - Math.Max(210, plan.Width)), right = Math.Min(Main.maxTilesX - 50, JungleRight + Math.Max(210, plan.Width));
        int top = Math.Max(10, (int)GenVars.worldSurfaceLow - 100);
        int bottom = Math.Min(Main.UnderworldLayer - 4, (int)Main.worldSurface + plan.Height + 50);
        area = new Rectangle(left, top, Math.Max(1, right - left + 1), Math.Max(1, bottom - top + 1));
        blocked = new int[area.Width, area.Height + 1];
        int landHeight = Math.Min(area.Height, (int)Main.worldSurface + 65 - top);
        var land = new bool[area.Width, landHeight];
        Array.Fill(allTiles, true);
        bool[] natural = new bool[allTiles.Length];
        for (int i = 0; i < TileID.Count; i++)
        {
            bool scenery = Main.tileCut[i] || TileID.Sets.BreakableWhenPlacing[i] || TileID.Sets.IsATreeTrunk[i] ||
                i is TileID.Bamboo or TileID.Pots or TileID.SmallPiles or TileID.LargePiles or TileID.LargePiles2 or
                    TileID.Stalactite or TileID.ExposedGems or TileID.WaterDrip or TileID.SandDrip;
            natural[i] = (scenery || !Main.tileFrameImportant[i] && (TileID.Sets.GeneralPlacementTiles[i] ||
                TileID.Sets.Ore[i] || i is TileID.Mud or TileID.JungleGrass or TileID.LivingMahogany or TileID.LivingMahoganyLeaves)) &&
                i is not (TileID.Hive or TileID.LihzahrdBrick);
        }
        for (int i = 0; i < area.Width; i++)
        {
            int x = left + i, total = 0;
            for (int j = 0; j < area.Height; j++)
            {
                int y = top + j;
                Tile t = Main.tile[x,y];
                if (j < landHeight)
                {
                    land[i,j] = t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType] &&
                        t.TileType is not (TileID.LivingMahogany or TileID.LivingMahoganyLeaves or TileID.LeafBlock or TileID.Cloud or TileID.RainCloud);
                }
                int wall = t.WallType;
                if (t.HasTile && !natural[t.TileType] || wall >= WallID.Count || Main.wallDungeon[wall] || Main.wallHouse[wall] ||
                    wall is WallID.Hive or WallID.HiveUnsafe or WallID.LihzahrdBrick or WallID.LihzahrdBrickUnsafe ||
                    t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire || t.HasActuator ||
                    t.LiquidAmount > 0 && t.LiquidType != LiquidID.Water) total++;
                blocked[i,j + 1] = total;
            }
        }
        FindMainland(land, Ground, area.Left, area.Top, (int)Main.worldSurface + 29);
        // Floating trees and stone shelves are disconnected from the mainland, so a
        // flood-fill of surface terrain cannot discover them. Survey each column from
        // just above its native ground to catch those overhangs and their attached walls.
        for (int i = 0; i < area.Width; i++)
        {
            int x = area.Left + i;
            int ground = Ground[x];
            if (ground == 0) continue;
            int start = Math.Max(area.Top, ground - SurfaceOverhangClearance);
            for (int y = start; y < ground && y < area.Bottom; y++)
            {
                Tile tile = Main.tile[x, y];
                if (!tile.HasTile && tile.WallType == WallID.None && tile.LiquidAmount == 0) continue;
                SurfaceCoverTop[x] = y;
                break;
            }
        }
        // Either pond can meet the jungle edge if another structure occupies its center.
        int distance = Main.maxTilesX;
        for (int x = JungleLeft; x <= JungleRight; x++)
            DistanceToJungle[x] = distance = JungleSurface(x) ? 0 : distance + 1;
        for (int x = JungleRight - 1; x >= JungleLeft; x--)
            DistanceToJungle[x] = Math.Min(DistanceToJungle[x], DistanceToJungle[x + 1] + 1);
    }

    // Follow contiguous terrain up from below the surface. A sky island above a shore
    // must not become the assumed elevation of that end of the bridge.
    internal static void FindMainland(bool[,] land, int[] ground, int left, int top, int ceilingLimit)
    {
        int width = land.GetLength(0), height = land.GetLength(1);
        var frontier = new Queue<Point>();
        for (int x = 0; x < width; x++) Visit(x, height - 1);
        while (frontier.TryDequeue(out var p))
        {
            Visit(p.X - 1, p.Y);
            Visit(p.X + 1, p.Y);
            Visit(p.X, p.Y - 1);
            Visit(p.X, p.Y + 1);
        }

        void Visit(int x, int y)
        {
            if ((uint)x >= width || (uint)y >= height || !land[x, y]) return;
            land[x, y] = false;
            int wx = left + x, wy = top + y;
            if (wy < ceilingLimit && (ground[wx] == 0 || ground[wx] > wy)) ground[wx] = wy;
            frontier.Enqueue(new Point(x, y));
        }
    }

    internal bool Clear(Rectangle r)
    {
        if (!area.Contains(r)) return false;
        int top = r.Top - area.Top, end = r.Bottom - area.Top;
        for (int x = r.Left - area.Left; x < r.Right - area.Left; x++)
            if (blocked[x,end] != blocked[x,top]) return false;
        return true;
    }

    internal bool Unreserved(Rectangle r) => GenVars.structures.CanPlace(r, allTiles, 0);

    internal bool IsJungleColumn(int x)
    {
        if (x < JungleLeft || x > JungleRight)
            return false;
        return DistanceToJungle[x] == 0;
    }

    internal bool CoversJungle(int originX, int direction, int width)
    {
        for (int i = 0; i < width; i++)
            if (!IsJungleColumn(originX + direction * i))
                return false;
        return true;
    }

    private bool JungleSurface(int x)
    {
        int ground = Ground[x];
        if (ground == 0) return false;
        ushort surface = Main.tile[x, ground].TileType;
        if (surface is TileID.JungleGrass or TileID.Mud) return true;
        if (surface is not (TileID.Dirt or TileID.Grass or TileID.Stone or TileID.ClayBlock)) return false;
        // Jungle margins often have a dirt cap, especially where another landmark raised the surface.
        int mud = 0;
        for (int dx = -22; dx <= 22; dx += 4)
        for (int dy = 2; dy <= 82; dy += 5)
        {
            Tile t = Main.tile[x+dx,ground+dy];
            if (t.HasTile && t.TileType is TileID.Mud or TileID.JungleGrass && ++mud >= 12) return true;
        }
        return false;
    }

    internal Point? Bank(int edge, int deck, int outward)
    {
        for (int n = 3; n <= 72; n++)
        {
            int x = edge + n * outward;
            if (x < West + 3 || x > East - 3) break;
            int y = Ground[x];
            if (y == 0 || Math.Abs(y - deck) > n - 1 || !DryLanding(x,y,outward,3,4)) continue;
            return new Point(x,y);
        }
        return null;
    }

    internal Point? Cave(int edge, int floor, int outward)
    {
        for (int n = 2; n <= 116; n++)
        {
            int x = edge + n * outward;
            if (x < West + 32 || x > East - 32) break;
            int reach = Math.Min(n - 1, 46);
            for (int dy = -reach; dy <= reach; dy++)
            {
                int y = floor + dy;
                if (y <= Main.worldSurface + 8 || !DryLanding(x,y,outward,4,4) ||
                    !JungleNearby(x,y,outward) || !CaveBeyond(x,y,outward)) continue;
                return new Point(x,y);
            }
        }
        return null;
    }

    private static bool Dry(int x, int y)
    {
        Tile t = Main.tile[x,y];
        return t.LiquidAmount == 0 && (!t.HasTile || !Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType]);
    }

    private static bool DryLanding(int x, int y, int sign, int w, int h)
    {
        if (!WorldGen.SolidTile(x,y) && !WorldGen.SolidTile(x,y+1)) return false;
        for (int dx = 0; dx < w; dx++)
        for (int dy = 1; dy <= h; dy++)
            if (!Dry(x + dx*sign,y-dy)) return false;
        return true;
    }

    private static bool JungleNearby(int x, int floor, int sign)
    {
        int mud = 0;
        for (int dx = 0; dx < 12; dx++)
        for (int dy = -4; dy <= 6; dy++)
        {
            Tile t = Main.tile[x + dx*sign,floor + dy];
            if (t.HasTile && t.TileType == TileID.JungleGrass ||
                t.WallType is WallID.JungleUnsafe or >= WallID.JungleUnsafe1 and <= WallID.JungleUnsafe4) return true;
            if (t.HasTile && t.TileType == TileID.Mud && ++mud >= 12) return true;
        }
        return false;
    }

    // A dry landing must lead outward into player-sized space beyond the excavation.
    private static bool CaveBeyond(int x, int floor, int sign)
    {
        var queue = new Queue<Point>();
        var visited = new bool[24,31];
        Visit(0,0);
        while (queue.TryDequeue(out Point p))
        {
            if (p.X >= 12 || Math.Abs(p.Y) >= 9) return true;
            Visit(p.X-1,p.Y); Visit(p.X+1,p.Y); Visit(p.X,p.Y-1); Visit(p.X,p.Y+1);
        }
        return false;

        void Visit(int dx, int dy)
        {
            if ((uint)dx >= 24 || dy < -15 || dy > 15 || visited[dx,dy+15]) return;
            visited[dx,dy+15] = true;
            for (int i = 0; i < 2; i++)
            for (int j = 1; j <= 3; j++)
                if (!Dry(x + (dx+i)*sign,floor+dy-j)) return;
            queue.Enqueue(new Point(dx,dy));
        }
    }
}
