using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.ShimmerSluice;

// Each route moves one column toward a natural landing and changes elevation by at most one tile.
// A column only depends on the next column. Survey it once for all possible hall positions.
internal sealed class ShimmerSluicePassages(Rectangle area, int towardLanding)
{
    private const int MaxLength = 192;
    // One more column costs more than all elevation changes on an equally long route.
    private const int ColumnCost = MaxLength + 1;
    private const int Landing = 1;
    private readonly int[,] _cost = new int[area.Width, area.Height];

    internal void AddLanding(Point point)
    {
        if (area.Contains(point)) _cost[point.X - area.X, point.Y - area.Y] = Landing;
    }

    internal void Survey(ShimmerSluiceSurvey survey)
    {
        int start = towardLanding > 0 ? area.Width - 2 : 1;
        for (int x = start; x >= 0 && x < area.Width; x -= towardLanding)
        for (int y = ShimmerSluiceLayout.GalleryRoof; y < area.Height - 1; y++)
        {
            if (_cost[x, y] == Landing) continue;
            int next = NextFloor(x, y, out int cost);
            if (next < 0 || (cost - Landing) / ColumnCost + 1 >= MaxLength) continue;
            int wx = x + area.X, floor = y + area.Y, top = floor - ShimmerSluiceLayout.GalleryRoof;
            if (survey.Clear(wx, top, floor + 1, dry: true) && survey.Unreserved(new Rectangle(wx, top, 1, floor - top + 2)))
                _cost[x, y] = cost + ColumnCost;
        }
    }

    internal int LengthFrom(Point door)
    {
        int x = door.X - area.X, y = door.Y - area.Y;
        return NextFloor(x, y, out int cost) < 0 ? 0 : (cost - Landing) / ColumnCost + 1;
    }

    internal int[] Trace(Point door, int length)
    {
        var floors = new int[length + 1];
        int x = door.X - area.X, y = door.Y - area.Y;
        floors[0] = door.Y;
        for (int i = 1; i <= length; i++)
        {
            y = NextFloor(x, y, out _);
            x += towardLanding;
            floors[i] = area.Y + y;
        }
        return floors;
    }

    private int NextFloor(int x, int y, out int best)
    {
        int nextX = x + towardLanding;
        best = int.MaxValue;
        if ((uint)nextX >= area.Width || y < 1 || y + 1 >= area.Height) return -1;
        int nextY = -1;
        for (int dy = -1; dy <= 1; dy++)
        {
            int cost = _cost[nextX, y + dy];
            // Leave a full player width level at a low natural mouth before the first step.
            if (cost == 0 || cost <= Landing + ColumnCost && dy != 0) continue;
            cost += Math.Abs(dy);
            if (cost >= best) continue;
            best = cost;
            nextY = y + dy;
        }
        return nextY;
    }
}
