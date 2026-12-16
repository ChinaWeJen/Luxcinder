using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.ShimmerSluice;

internal readonly record struct ShimmerSluiceLayout(
    ShimmerSluicePlan Plan, Point Origin, int Inward, Point Inlet, Point Outlet,
    int[] CaveFloors = null, int[] ShoreFloors = null)
{
    internal const int ApproachFloor = 32;
    internal const int ExitFloor = 44;
    // Five empty rows under the roof keep two adjacent columns traversable on consecutive one-tile steps.
    internal const int GalleryRoof = 6;
    internal const int StoreChestX = 15, StoreFloor = 51;
    internal const int ArchiveChestX = 52, ArchiveFloor = 26;
    internal const int LeverX = 112, LeverFloor = 60;

    internal Point ToWorld(int x, int y) => new(Origin.X + x * Inward, Origin.Y + y);
    private int InletX => (Inlet.X - Origin.X) * Inward;
    private int OutletX => (Outlet.X - Origin.X) * Inward;

    private ShimmerSluicePlan.Column Span(int x)
    {
        if (x >= ShimmerSluicePlan.Left && x <= Plan.Right) return Plan.Span(x);
        int floor = JoinFloor(x);
        return new(floor - GalleryRoof, floor + 1);
    }

    private int JoinFloor(int x)
    {
        if (x == ShimmerSluicePlan.Left) return ApproachFloor;
        if (x == Plan.Right) return ExitFloor;
        bool entrance = x < ShimmerSluicePlan.Left;
        var floors = entrance ? CaveFloors : ShoreFloors;
        if (floors != null)
            return floors[entrance ? ShimmerSluicePlan.Left - x : x - Plan.Right] - Origin.Y;
        int start = entrance ? InletX : Plan.Right;
        int end = entrance ? ShimmerSluicePlan.Left : OutletX;
        int firstY = entrance ? Inlet.Y - Origin.Y : ExitFloor;
        int lastY = entrance ? ApproachFloor : Outlet.Y - Origin.Y;
        return firstY + (int)Math.Round((lastY - firstY) * (x - start) / (double)(end - start));
    }

    internal bool CanBuild(ShimmerSluiceSurvey survey, int first, int last, bool allowEnclosedWater = false)
    {
        // The top, bottom and exposed sides must stay dry even when displacing an enclosed water pocket.
        for (int x = first; x <= last; x++)
        {
            var span = Span(x);
            int wx = Origin.X + x * Inward;
            int top = Origin.Y + span.Top, bottom = Origin.Y + span.Bottom;
            if (!survey.Clear(wx, top, bottom, !allowEnclosedWater)) return false;
            if (!allowEnclosedWater) continue;
            if (!survey.Clear(wx, top - 1, top, true) || !survey.Clear(wx, bottom, bottom + 1, true)) return false;
            for (int side = -1; side <= 1; side += 2)
            {
                int nx = x + side, nextWorldX = wx + side * Inward;
                if (nx < first || nx > last)
                {
                    if (!survey.Clear(nextWorldX, top, bottom, true)) return false;
                    continue;
                }

                var adjacent = Span(nx);
                if (span.Top < adjacent.Top && !survey.Clear(nextWorldX, top, Origin.Y + adjacent.Top - 1, true) ||
                    span.Bottom > adjacent.Bottom && !survey.Clear(nextWorldX, Origin.Y + adjacent.Bottom + 1, bottom, true))
                    return false;
            }
        }
        // Group equal columns so a natural cave, protected outside the masonry, stays available.
        for (int x = first; x <= last;)
        {
            var span = Span(x);
            int end = x;
            while (end < last && Span(end + 1) == span) end++;
            var region = WorldStrip(x, end, span);
            if (!survey.Unreserved(region)) return false;
            x = end + 1;
        }
        return true;
    }

    private Rectangle WorldStrip(int first, int last, ShimmerSluicePlan.Column span)
    {
        int left = ToWorld(Inward > 0 ? first : last, span.Top).X;
        return new(left, Origin.Y + span.Top, last - first + 1, span.Bottom - span.Top + 1);
    }

    internal void Build()
    {
        for (int x = InletX; x <= OutletX; x++)
        {
            var span = Span(x);
            bool station = x >= ShimmerSluicePlan.Left && x <= Plan.Right;
            for (int y = span.Top; y <= span.Bottom; y++)
            {
                var p = ToWorld(x, y);
                Tile tile = Main.tile[p];
                tile.ClearEverything();
                if (station) WriteCell(tile, Plan.At(x, y));
                else WriteJoin(tile, x, y);
            }
        }

        // The plan leaves the rightmost exit column to the host terrain; native placements can
        // sit in an open cave there, so bridge the join roof into the station at the exit seam.
        for (int y = ExitFloor - GalleryRoof - 1; y <= ExitFloor - GalleryRoof; y++)
        {
            Tile roof = Main.tile[ToWorld(Plan.Right, y)];
            roof.ClearTile();
            roof.HasTile = true;
            roof.TileType = TileID.GrayBrick;
            roof.TileColor = 0;
        }

        foreach (var (cell, finish) in Plan.Finishes)
            finish.Apply(Main.tile[ToWorld(cell.X + ShimmerSluicePlan.Left, cell.Y + ShimmerSluicePlan.Top)], Inward < 0);
        foreach (Rectangle bounds in Footprint())
            WorldGen.RangeFrame(bounds.Left - 1, bounds.Top - 1, bounds.Right, bounds.Bottom);
    }

    internal IEnumerable<Rectangle> Footprint()
    {
        // Follow the galleries so long ramps don't claim the caverns above or below them.
        for (int x = InletX; x < ShimmerSluicePlan.Left; x += 12)
            yield return Bounds(x, Math.Min(x + 11, ShimmerSluicePlan.Left - 1));
        yield return Bounds(ShimmerSluicePlan.Left, Plan.Right);
        for (int x = Plan.Right + 1; x <= OutletX; x += 12)
            yield return Bounds(x, Math.Min(x + 11, OutletX));
    }

    private Rectangle Bounds(int first, int last)
    {
        int top = int.MaxValue, bottom = int.MinValue;
        for (int x = first; x <= last; x++)
        {
            var span = Span(x);
            top = Math.Min(top, Origin.Y + span.Top);
            bottom = Math.Max(bottom, Origin.Y + span.Bottom);
        }
        return new Rectangle(ToWorld(Inward > 0 ? first : last, 0).X, top, last - first + 1, bottom - top + 1);
    }

    internal void DrainLakePassage()
    {
        // Liquid settling happens after the Aether pass. Empty only the masonry-lined inspection passage.
        for (int x = 116; x < OutletX; x++)
        {
            int floor = x < 136 ? 43 : x <= Plan.Right ? ExitFloor : JoinFloor(x);
            for (int y = floor - 5; y < floor; y++)
            {
                Tile tile = Main.tile[ToWorld(x, y)];
                if (tile.LiquidType == LiquidID.Water) tile.LiquidAmount = 0;
            }
        }
    }

    private void WriteCell(Tile tile, ShimmerSluicePlan.Cell cell)
    {
        tile.WallType = cell.Wall.Id;
        tile.WallColor = cell.Wall.Paint;
        if (cell.Shape == '.') return;
        tile.HasTile = true;
        tile.TileType = cell.Tile.Id;
        tile.TileColor = cell.Tile.Paint;
        if (cell.Shape is '/' or '\\' or '<' or '>')
        {
            bool solidRight = cell.Shape is '/' or '<';
            tile.Slope = solidRight == (Inward == 1) ? SlopeType.SlopeDownRight : SlopeType.SlopeDownLeft;
        }
    }

    private void WriteJoin(Tile tile, int x, int y)
    {
        int floor = JoinFloor(x);
        int distance = x < ShimmerSluicePlan.Left ? x - InletX : OutletX - x;
        tile.WallType = distance < 4 ? WallID.CaveUnsafe : WallID.StoneSlab;
        if (y == floor - GalleryRoof)
        {
            tile.HasTile = true;
            tile.TileType = TileID.GrayBrick;
            return;
        }
        if (y < floor) return;
        tile.HasTile = true;
        tile.TileType = y == floor ? TileID.StoneSlab : TileID.GrayBrick;
        if (y != floor) return;
        if (JoinFloor(x - 1) > floor) tile.Slope = Inward == 1 ? SlopeType.SlopeDownRight : SlopeType.SlopeDownLeft;
        else if (JoinFloor(x + 1) > floor) tile.Slope = Inward == 1 ? SlopeType.SlopeDownLeft : SlopeType.SlopeDownRight;
    }
}
