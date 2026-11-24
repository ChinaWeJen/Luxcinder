using Luxcinder.Content.World.FangCrimson.Fear;
using Microsoft.Xna.Framework;

internal static class FangFearTerrainChecks
{
    private const int Width = FangPursuitRules.ShaftWidth, Height = FangPursuitRules.GateSpacing;
    private const int TileSize = 16;

    internal static void Run(Action<bool, string> check)
    {
        int period = FangPursuitRules.RecenterTiles;
        int rows = period / Height;
        var shapes = new HashSet<string>();
        int bypasses = 0, vents = 0;
        for (int sequence = 0; sequence < rows; sequence++)
        {
            int row = FangPursuitRules.GateStartY + sequence * Height;
            int shiftedRow = row - period;
            shapes.Add(FangFearTerrain.ChamberName(row));

            Rectangle vent = FangFearTerrain.VentBounds(row);
            Rectangle copy = FangFearTerrain.VentBounds(shiftedRow);
            if (!vent.IsEmpty)
            {
                vents++;
                copy.Offset(0, period * TileSize);
                check(vent == copy && vent.Top >= (row + 9) * TileSize && vent.Bottom <= (row + Height - 5) * TileSize,
                    "vent footprint repeats across the recenter and stays away from membranes");
                var phases = new int[Enum.GetValues<FangFearVentPhase>().Length];
                for (int tick = 0; tick < 156; tick++)
                {
                    var phase = FangFearTerrain.VentPhase(row, 0, tick);
                    phases[(int)phase]++;
                    check(phase == FangFearTerrain.VentPhase(shiftedRow, period * TileSize, tick), "recenter preserves the live vent phase");
                    if (phase == FangFearVentPhase.Firing && FangFearTerrain.VentPhase(row, 0, tick + 155) != phase)
                        check(FangFearTerrain.VentPhase(row, 0, tick + 155) == FangFearVentPhase.Warning, "every burst follows a warning");
                }
                check(phases[(int)FangFearVentPhase.Warning] == 44 && phases[(int)FangFearVentPhase.Firing] == 40,
                    "vent provides a readable charge and leaves an opening between bursts");
            }
            else check(copy.IsEmpty, "relief chambers remain calm after recenter");

            var blocked = new bool[Width, Height];
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                {
                    var tile = FangFearTerrain.TileAt(x, row + y);
                    check(tile == FangFearTerrain.TileAt(x, shiftedRow + y), "physical rib tiles match on both sides of the recenter");
                    bool onVent = vent.Contains((FangPursuitRules.ShaftLeft + x) * TileSize + 8, (row + y) * TileSize + 8);
                    check(!onVent || tile == FangFearTerrainTile.Air, "jet art and damaging space remain clear of solid terrain");
                    if (y < 9) check(tile == FangFearTerrainTile.Air, "every segment has headroom beside the membrane");
                    blocked[x, y] = onVent || tile != FangFearTerrainTile.Air;
                }

            for (int segment = 0; segment < FangPursuitRules.Segments; segment++)
            {
                bool hasMembrane = FangFearTerrain.HasMembrane(sequence, segment);
                if (!hasMembrane) bypasses++;
                check(hasMembrane == FangFearTerrain.HasMembrane(sequence + rows, segment), "natural membrane slits stay aligned with the repeating terrain");
                int startX = FangPursuitRules.GateBounds(sequence, segment, 0).Center.X / TileSize - FangPursuitRules.ShaftLeft;
                check(CanDescend(blocked, startX), $"{FangFearTerrain.ChamberName(row)} offers a route from segment {segment} with the vent firing");
            }
        }
        check(shapes.Count == 6 && bypasses == 8 && vents == 12, "a full loop includes six layouts, eight bypasses and three calm chambers");

        int spawn = (int)FangPursuitRules.SpawnX / TileSize - FangPursuitRules.ShaftLeft;
        for (int y = FangPursuitRules.StartY - 2; y < FangPursuitRules.GateStartY; y++)
            check(FangFearTerrain.TileAt(spawn, y) == FangFearTerrainTile.Air &&
                  FangFearTerrain.TileAt(spawn - 1, y) == FangFearTerrainTile.Air, "spawn can descend directly to the first breakable membrane");
        Console.WriteLine($"TERRAIN: {rows} chambers, {shapes.Count} layouts, {bypasses} open membrane slits, {vents} telegraphed vents");
    }

    // Sweep a two-by-three-tile player footprint down and along ledges. Treat an active jet as solid space to avoid.
    private static bool CanDescend(bool[,] blocked, int startX)
    {
        var visited = new bool[Width, Height];
        var pending = new Queue<Point>();
        Add(startX, FangPursuitRules.GateThickness);
        while (pending.TryDequeue(out Point position))
        {
            int x = position.X, y = position.Y;
            if (y == Height - 3) return true;
            bool falling = Open(x, y + 1);
            Add(x, y + 1);
            for (int side = -1; side <= 1; side += 2)
                if (Open(x + side, y)) Add(x + side, falling ? y + 1 : y);
        }
        return false;

        bool Open(int x, int y)
        {
            if (x < 0 || x + 1 >= Width || y + 2 >= Height) return false;
            for (int offset = 0; offset < 3; offset++)
                if (blocked[x, y + offset] || blocked[x + 1, y + offset]) return false;
            return true;
        }

        void Add(int x, int y)
        {
            if (!Open(x, y) || visited[x, y]) return;
            visited[x, y] = true;
            pending.Enqueue(new Point(x, y));
        }
    }
}
