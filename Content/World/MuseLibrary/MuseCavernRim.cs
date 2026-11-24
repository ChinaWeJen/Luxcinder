namespace Luxcinder.Content.World.MuseLibrary;

// The western roof and banks can meet native rock earlier where a protected feature crosses the rim.
internal sealed class MuseCavernRim
{
    internal const int Clearance = 3;
    private readonly MuseCavernPlan plan;
    private readonly int[] top, bottom, roofLimit, bankLimit;

    internal MuseCavernRim(MuseCavernPlan plan)
    {
        this.plan = plan;
        int width = MuseCavernPlan.WestExtension;
        top = new int[width];
        bottom = new int[width];
        roofLimit = new int[width];
        bankLimit = new int[width];
        var wet = new List<int>();
        var fixedColumns = plan.Foreground.Keys.Concat(plan.Finishes.Keys).Select(p => p.X).ToHashSet();
        for (int x = 0; x < width; x++)
        {
            top[x] = plan.Height;
            bottom[x] = -1;
            bool spring = false;
            for (int y = 0; y < plan.Height; y++)
            {
                char cell = plan[x - width, y];
                if (cell == ' ') continue;
                top[x] = Math.Min(top[x], y);
                bottom[x] = y;
                if (cell is 'u' or '~') spring = true;
                else if (cell is not ('r' or 'K' or 'D' or 'N' or 'c')) fixedColumns.Add(x);
            }
            if (spring) wet.Add(x);
            if (fixedColumns.Contains(x)) continue;
            // Keep the far tip and the opening across the former west wall at their designed size.
            int taper = Math.Min(x - 18, width - 28 - x);
            roofLimit[x] = bankLimit[x] = Math.Max(0, Math.Min(taper, Math.Min(84, (bottom[x] - top[x]) / 3)));
        }
        // The entire spring, its rock arch and the lake retain their banks and supporting rock.
        foreach (int source in wet)
        {
            int first = Math.Max(0, source - 48), last = Math.Min(width - 1, source + 48);
            Array.Clear(bankLimit, first, last - first + 1);
        }
    }

    internal MuseCavernPlan MinimumFootprint() => Cut(roofLimit, bankLimit);

    internal MuseCavernPlan FollowTerrain(Point origin, MuseCavernSurvey survey)
    {
        int[] roof = Retreat(top, roofLimit, 1);
        int[] bank = Retreat(bottom, bankLimit, -1);
        return Cut(roof, bank);

        int[] Retreat(int[] edge, int[] limit, int direction)
        {
            var inset = new int[edge.Length];
            int diameter = Clearance * 2 + 1;
            for (int x = 0; x < edge.Length; x++)
            {
                int wx = origin.X + x - MuseCavernPlan.WestExtension;
                for (int depth = limit[x]; depth > 0; depth--)
                {
                    int wy = origin.Y + edge[x] + direction * (depth - 1);
                    if (!survey.Occupied(new Rectangle(wx - Clearance, wy - Clearance, diameter, diameter))) continue;
                    inset[x] = depth;
                    break;
                }
            }
            // Taper the two shoulders of each outcrop back into the original contour.
            for (int x = 1; x < inset.Length; x++)
                inset[x] = Math.Min(limit[x], Math.Max(inset[x], inset[x - 1] - 2));
            for (int x = inset.Length - 2; x >= 0; x--)
                inset[x] = Math.Min(limit[x], Math.Max(inset[x], inset[x + 1] - 2));
            return inset;
        }
    }

    private MuseCavernPlan Cut(int[] roof, int[] bank)
    {
        var rows = new string[plan.Height];
        for (int y = 0; y < plan.Height; y++)
        {
            char[] row = plan.Rows[y].ToCharArray();
            for (int x = 0; x < Math.Min(roof.Length, row.Length); x++)
            {
                if (row[x] == ' ') continue;
                int ceiling = top[x] + roof[x], floor = bottom[x] - bank[x];
                if (y < ceiling || y > floor)
                    row[x] = ' ';
                else if (row[x] == 'c' && (roof[x] > 0 && y < ceiling + 4 || bank[x] > 0 && y > floor - 4))
                    row[x] = y == ceiling || y == floor ? 'r' : 'K';
            }
            rows[y] = new string(row);
        }
        return plan.WithRows(rows);
    }
}
