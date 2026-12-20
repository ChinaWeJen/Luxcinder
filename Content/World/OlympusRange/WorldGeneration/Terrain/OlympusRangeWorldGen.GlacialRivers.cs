using Terraria.ID;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private const int RiverIceThickness = 5;
    private readonly record struct RiverColumn(int X, int Floor, int Waterline = 0);

    private static Dictionary<int, RiverColumn> PlanGlacialRivers(Site site)
    {
        var ctx = site.Terrain;
        var region = ctx.Region;
        var obstacles = (site.Cave is null ? Enumerable.Empty<Column>() : CaveFootprint(site.Cave))
            .Concat(site.Passages.SelectMany(passage => passage.Footprint))
            .GroupBy(column => column.X)
            .ToDictionary(group => group.Key, group => group.Min(column => column.Top));
        var ropes = site.TrailRopes.Select(rope => rope.X).ToHashSet();
        var snowArch = site.MinorRuins.FirstOrDefault(ruin => ruin.Type == OlympusMinorRuins.Kind.SnowSurvey);
        var river = new Dictionary<int, RiverColumn>();

        AddRiver(region.StartX + ctx.LeftToe + 12, ctx.ValleyProfile.Bounds.Left - 18, ctx.LeftPeak);
        AddRiver(ctx.ValleyProfile.Bounds.Right + 18, region.EndX - ctx.RightToe - 12, ctx.RightPeak);
        return river;

        void AddRiver(int left, int right, int peak)
        {
            // Ice sills join the pools along the slope and hold the vanilla water at separate levels.
            int[][] poolLayouts = ctx.Settings.IslandRange ? [[29, 34, 42], [22, 28, 35], [16, 22, 29]]
                : [[17, 21, 28], [12, 17, 22], [10, 14]];
            foreach (int[] widths in poolLayouts)
            {
                int length = widths.Sum() + (widths.Length - 1) * 5 + 19;
                RiverColumn[] best = [];
                float bestScore = float.NegativeInfinity;
                for (int start = left; start + length <= right; start++)
                {
                    int end = start + length;
                    if (start <= peak && end >= peak) continue;
                    int direction = end < peak ? -1 : 1;
                    int source = direction > 0 ? start : end;
                    int fall = Surface(source + direction * length) - Surface(source);
                    if (fall < 6 || fall > length * .88f) continue;
                    float elevation = GetMountainHeightT(Surface(source), ctx.BaseSurfaceY, ctx.Settings);
                    if (elevation is < .45f or > .94f) continue;

                    float score = -MathF.Abs(elevation - .67f) * 150f - MathF.Abs(fall - length * .43f)
                        + MathF.Sin(source * .052f) * 4f;
                    if (snowArch is not null && snowArch.Floor.X >= left && snowArch.Floor.X <= right)
                    {
                        int distance = Math.Max(start - snowArch.Bounds.Right, snowArch.Bounds.Left - end);
                        score += Math.Max(0f, 36f - Math.Abs(distance - 36) * .24f);
                    }
                    if (score <= bestScore) continue;
                    var candidate = new RiverColumn[length + 1];
                    if (!Shape(candidate, source, direction, widths)) continue;
                    best = candidate;
                    bestScore = score;
                }

                if (best.Length == 0) continue;
                foreach (RiverColumn column in best)
                    river.Add(column.X, column);
                return;
            }
        }

        bool Shape(RiverColumn[] columns, int source, int direction, int[] widths)
        {
            int offset = 7;
            int lastWaterline = 0;
            foreach (int width in widths)
            {
                int start = offset;
                int end = start + width;
                int upstream = Surface(source + direction * (start - 1));
                int downstream = Surface(source + direction * end);
                int waterline = Math.Max(upstream, downstream) + 1;
                if (downstream < upstream - 3 || Math.Abs(downstream - upstream) > 17 ||
                    waterline < lastWaterline + 2) return false;

                int wetColumns = 0;
                for (; offset < end; offset++)
                {
                    int x = source + direction * offset;
                    int fromUpperBank = offset - start + 1;
                    int fromLowerBank = end - offset;
                    int depth = 2 + Math.Min(5, (Math.Min(fromUpperBank, fromLowerBank) - 1) / 3);
                    int ramp = Math.Min(upstream + fromUpperBank * 2, downstream + fromLowerBank * 2);
                    int floor = Math.Max(Surface(x), Math.Min(waterline + depth, ramp));
                    if (floor - Surface(x) > 19 || floor - waterline > 9) return false;
                    if (floor > waterline) wetColumns++;
                    columns[offset] = new(x, floor, floor > waterline ? waterline : 0);
                }
                if (wetColumns * 2 < width) return false;
                lastWaterline = waterline;
                offset += 5;
            }

            for (int i = 0; i < columns.Length; i++)
            {
                int x = source + direction * i;
                int index = x - region.StartX;
                if (columns[i].Floor == 0) columns[i] = new(x, Surface(x));
                int bottom = columns[i].Floor + RiverIceThickness - 1;
                if (ctx.NativeToe[index] || Borrowed(ctx, index) || ctx.NearMinorRuin(x) || ropes.Contains(x) ||
                    bottom > SurfaceBottom(ctx, index) || obstacles.TryGetValue(x, out int roof) && bottom + 5 >= roof)
                    return false;
            }
            return true;
        }

        int Surface(int x) => ctx.MountainSurfaceTargets[x - region.StartX];
    }

    private static void BuildGlacialRivers(OlympusRangeContext ctx)
    {
        foreach (RiverColumn column in ctx.GlacialRiver.Values)
        {
            int x = column.X;
            int oldFloor = ctx.MountainSurfaceTargets[x - ctx.Region.StartX];
            bool snowyBank = column.Waterline == 0 && oldFloor == column.Floor &&
                Main.tile[x, oldFloor].TileType == TileID.SnowBlock && MathF.Sin(x * .173f + oldFloor * .048f) > .20f;
            int top = column.Waterline > 0 ? Math.Min(oldFloor, column.Waterline) : oldFloor;
            for (int y = top; y < column.Floor; y++)
            {
                Tile tile = Main.tile[x, y];
                tile.ClearTile();
                tile.WallType = WallID.None;
                tile.LiquidType = LiquidID.Water;
                tile.LiquidAmount = column.Waterline > 0 && y >= column.Waterline ? byte.MaxValue : (byte)0;
            }

            for (int depth = 0; depth < RiverIceThickness; depth++)
            {
                int y = column.Floor + depth;
                SetTile(x, y, depth == 0 && snowyBank ? TileID.SnowBlock : TileID.IceBlock);
                Main.tile[x, y].LiquidAmount = 0;
            }
        }
    }
}
