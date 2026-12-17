using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private const int PassageFloorDepth = 2;
    private readonly record struct PassageSlice(int X, int Ceiling, int Floor, int Surface, bool Fissure);
    private readonly record struct PassageArch(int Center, int Radius, int Rise, int BreakLeft, int BreakRight);
    private sealed record AncientPassage(PassageSlice[] Slices, PassageArch[] Arches, Point Inscription, Point[] Torches, Point[] Landing)
    {
        internal int Start => Slices[0].X;
        internal int End => Slices[^1].X;

        internal IEnumerable<Column> Footprint => Slices.Select(s => new Column(s.X, s.Ceiling - 2, s.Floor + PassageFloorDepth))
            .Concat(Landing.Select(p => new Column(p.X, p.Y - 4, p.Y)));

        internal bool Carves(int x, int y) => x >= Start && x <= End &&
            y >= Slices[x - Start].Ceiling && y < Slices[x - Start].Floor;
    }

    private static AncientPassage PlanAncientPassage(OlympusRangeContext ctx, CavePlan cave, PlacementSurvey survey)
    {
        // The roots stay below the public route, including a stone buffer under its paving.
        var rootCeilings = cave?.Layout.Air.GroupBy(p => p.X).ToDictionary(g => g.Key, g => g.Min(p => p.Y));
        int Surface(int x) => ctx.MountainSurfaceTargets[x - ctx.Region.StartX];

        int outerLimit = Math.Max(ctx.Region.StartX + 8, ctx.Region.StartX + ctx.LeftToe + 3);
        int valleyEdge = ctx.ValleyProfile.Bounds.Left;
        int outerPeak = ctx.LeftPeak - 6;
        foreach (int end in Enumerable.Range(valleyEdge - 24, 18).Reverse())
        {
            int endY = Surface(end);
            Point[] landing = PlanValleyLanding(end, endY);
            if (landing == null) continue;
            int lastStart = Math.Min(outerPeak, end - 55);
            if (lastStart < outerLimit) continue;

            var starts = Enumerable.Range(outerLimit, lastStart - outerLimit + 1)
                .Where(x => Math.Abs(Surface(x) - Surface(x - 1)) <= 1)
                .OrderBy(x => 4 * Math.Abs(Surface(x) - endY - 3) + Math.Abs(end - x - 108));
            foreach (int start in starts.Take(24))
            {
                var passage = MakePassage(start, end, Surface(start), endY, landing);
                if (passage != null && Fits(passage.Footprint, survey, out _)) return passage;
            }
        }
        return null;

        Point[] PlanValleyLanding(int end, int endY)
        {
            int valley = valleyEdge + 16;
            int length = valley - end;
            var steps = new int[length + 1];
            for (int i = 0; i <= length; i++)
                steps[i] = Math.Min(Surface(end + i), LerpInt(endY, Surface(valley), i / (float)length));
            for (int i = 1; i <= length; i++) steps[i] = Math.Min(steps[i], steps[i - 1] + 1);
            for (int i = length - 1; i >= 0; i--) steps[i] = Math.Min(steps[i], steps[i + 1] + 1);
            if (steps[0] != endY || steps[^1] != Surface(valley) || Math.Abs(steps[^1] - Surface(valley + 1)) > 1) return null;
            return Enumerable.Range(1, length).Select(i => new Point(end + i, steps[i])).ToArray();
        }

        AncientPassage MakePassage(int start, int end, int startY, int endY, Point[] landing)
        {
            int length = end - start;
            if (Math.Abs(endY - startY) > length / 2) return null;
            int[] floor = new int[length + 1];
            for (int i = 0; i <= length; i++)
            {
                int x = start + i;
                int index = x - ctx.Region.StartX;
                if (ctx.NativeToe[index] || Borrowed(ctx, index)) return null;
                float t = i / (float)length;
                float blend = MathF.Sin(t * MathF.PI);
                float unevenness = length > 180 ? 2.5f * MathF.Sin(t * 6f * MathF.PI) : 0f;
                int grade = LerpInt(startY, endY, t) + (int)MathF.Round((5f + unevenness) * blend);
                int maximum = SurfaceBottom(ctx, index) - PassageFloorDepth;
                if (rootCeilings != null && rootCeilings.TryGetValue(x, out int rootRoof))
                    maximum = Math.Min(maximum, rootRoof - PassageFloorDepth - 2);
                floor[i] = Math.Max(Surface(x) - 2, Math.Min(grade, maximum));
            }

            // Two passes remove cliffs without suspending the floor over shallow saddles.
            for (int i = 1; i <= length; i++) floor[i] = Math.Max(floor[i], floor[i - 1] - 1);
            for (int i = length - 1; i >= 0; i--) floor[i] = Math.Max(floor[i], floor[i + 1] - 1);
            if (floor[0] != startY || floor[^1] != endY) return null;

            int center = start + length / 2;
            int chamberRadius = Math.Min(15, length / 6);
            var slices = new PassageSlice[length + 1];
            for (int i = 0; i <= length; i++)
            {
                int x = start + i, surface = Surface(x);
                int rockBottom = floor[i] + PassageFloorDepth;
                if (rockBottom > SurfaceBottom(ctx, x - ctx.Region.StartX) ||
                    rootCeilings != null && rootCeilings.TryGetValue(x, out int rootRoof) && rockBottom >= rootRoof - 1)
                    return null;

                int chamber = Math.Max(0, chamberRadius - Math.Abs(x - center));
                int relief = (int)MathF.Round(MathF.Sin(x * .26f) + MathF.Sin(x * .61f));
                int ceiling = floor[i] - 11 - (chamber * 3 / 4) - relief;
                slices[i] = new(x, ceiling, floor[i], surface, false);
            }

            int vent = Enumerable.Range(center - chamberRadius / 2, chamberRadius + 1)
                .Where(x => slices[x - start].Ceiling - Surface(x) is >= 3 and <= 13)
                .OrderBy(x => Math.Abs(x - center)).FirstOrDefault();
            if (vent != 0)
                for (int x = vent - 1; x <= vent + 2; x++)
                {
                    var slice = slices[x - start];
                    int top = Math.Min(slice.Ceiling, slice.Surface + (x == vent + 2 ? 2 : 0));
                    slices[x - start] = slice with { Ceiling = top, Fissure = true };
                }

            var arches = new List<PassageArch>
            {
                new(start + 8, 7, 8, -2, 1),
                new(center, chamberRadius, 13, -1, 4),
                new(end - 9, 8, 8, 1, 4)
            };
            for (int x = start + 29; x < end - 25; x += 37 + (int)(PassageGrain(x, center) % 18))
                if (Math.Abs(x - center) >= chamberRadius + 15)
                    arches.Add(new(x, 9, 9, -4, -1));

            Point AtFloor(int x, int above) => new(x, floor[x - start] - above);
            return new(slices, arches.ToArray(), AtFloor(center + 5, 7),
                [AtFloor(start + 8, 4), AtFloor(center - chamberRadius + 2, 4), AtFloor(end - 12, 4)], landing);
        }
    }

    private static void BuildAncientPassage(AncientPassage passage)
    {
        foreach (var slice in passage.Slices)
        {
            int x = slice.X, floor = slice.Floor;
            int offset = x - passage.Start;
            int edge = Math.Min(offset, passage.End - x);
            for (int y = slice.Ceiling; y < floor; y++)
            {
                ClearTile(x, y);
                Tile tile = Main.tile[x, y];
                ClearRootCaveWiring(tile);
                tile.WallColor = PaintID.None;
                tile.WallType = PassageBacking(passage, slice, y, edge);
            }

            // Two interrupted courses tie the paved stair into native rock.
            int dampPatch = 9 + (int)(PassageGrain(offset / 31, passage.Start) % 12);
            bool glowMoss = slice.Ceiling > slice.Surface + 5 && Math.Abs(offset % 31 - dampPatch) <= 1 &&
                passage.Torches.All(torch => Math.Abs(x - torch.X) > 18);
            for (int depth = 0; depth <= PassageFloorDepth; depth++)
            {
                int y = floor + depth;
                Tile tile = Main.tile[x, y];
                if (edge < 3 && tile.HasTile && Main.tileSolid[tile.TileType]) continue;
                uint grain = PassageGrain(x / 3, y);
                ushort stone = depth switch
                {
                    0 when glowMoss => TileID.XenonMossBrick,
                    0 when edge < 8 && grain % 5 == 0 => TileID.GreenMossBrick,
                    0 => grain % 8 == 0 ? TileID.GrayBrick : TileID.StoneSlab,
                    1 when grain % 4 != 0 => TileID.GrayBrick,
                    _ => TileID.Stone
                };
                SetTile(x, y, stone);
                tile.TileColor = PaintID.None;
            }

            if (slice.Fissure) continue;
            for (int y = slice.Ceiling - 2; y < slice.Ceiling; y++)
            {
                if (y < slice.Surface || !WorldGen.SolidTile(x, y)) continue;
                if (!passage.Arches.Any(a => Math.Abs(x - a.Center) <= a.Radius &&
                        (x - a.Center < a.BreakLeft || x - a.Center > a.BreakRight))) continue;
                uint grain = PassageGrain(x / 2, y);
                SetTile(x, y, grain % 7 == 0 ? TileID.MarbleBlock : grain % 3 == 0 ? TileID.GrayBrick : TileID.StoneSlab);
            }
        }

        int inscriptionType = ModContent.TileType<AncientPassageInscription>();
        var data = TileObjectData.GetTileData(inscriptionType, 0);
        Point inscription = passage.Inscription;
        for (int dx = 0; dx < data.Width; dx++)
            for (int dy = 0; dy < data.Height; dy++)
                Main.tile[inscription.X - data.Origin.X + dx, inscription.Y - data.Origin.Y + dy].WallType = WallID.StoneSlab;
        WorldGen.PlaceObject(inscription.X, inscription.Y, inscriptionType, mute: true);

        foreach (Point torch in passage.Torches)
        {
            Main.tile[torch.X, torch.Y].WallType = WallID.GrayBrick;
            WorldGen.PlaceTile(torch.X, torch.Y, TileID.Torches, mute: true);
        }

        foreach (var slice in passage.Slices)
            for (int y = slice.Ceiling; y < slice.Floor; y++)
                if (Main.tile[slice.X, y].WallType != WallID.None) Framing.WallFrame(slice.X, y);

        // Fallen masonry left a gap at the root-cave mouth. The old stone
        // crossing keeps a walkable grade and still allows dropping into the cave.
        int platformStyle = ContentSamples.ItemsByType[ItemID.StonePlatform].placeStyle;
        foreach (Point tread in passage.Landing)
        {
            Tile tile = Main.tile[tread.X, tread.Y];
            if (IsPassageTread(tile)) continue;
            ClearTile(tread.X, tread.Y);
            SetTile(tread.X, tread.Y, TileID.Platforms);
            tile.TileFrameX = 0;
            tile.TileFrameY = (short)(18 * platformStyle);
        }
    }

    private static ushort PassageBacking(AncientPassage passage, PassageSlice slice, int y, int edge)
    {
        int x = slice.X;
        int aboveFloor = slice.Floor - y;
        uint grain = PassageGrain(x, y);
        bool open = y < slice.Surface;
        if (slice.Fissure && (aboveFloor > 14 || grain % 5 == 0)) return WallID.None;

        foreach (var arch in passage.Arches)
        {
            int dx = x - arch.Center, distance = Math.Abs(dx);
            if (distance > arch.Radius + 2) continue;

            bool pier = distance >= arch.Radius - (dx < 0 ? 2 : 1);
            if (pier && (aboveFloor <= 2 || aboveFloor is 5 or 6 || aboveFloor is >= 3 and <= 4 && distance <= arch.Radius))
                return aboveFloor is 2 or 6 ? WallID.StoneSlab : WallID.GrayBrick;

            float t = Math.Min(distance, arch.Radius) / (float)arch.Radius;
            int ring = 6 + (int)MathF.Round(arch.Rise * MathF.Sqrt(1f - t * t));
            if (aboveFloor >= ring && aboveFloor <= ring + 2 && (dx < arch.BreakLeft || dx > arch.BreakRight))
            {
                if (aboveFloor == ring + 2 && grain % 5 == 0) break;
                return aboveFloor == ring || grain % 7 == 0 ? WallID.MarbleBlock : WallID.StoneSlab;
            }
        }

        if (open) return WallID.None;
        var chamber = passage.Arches[1];
        int fracture = x - chamber.Center - aboveFloor / 5;
        if (aboveFloor >= 8 && fracture is >= -2 and <= 1) return WallID.Cave2Unsafe;
        int bedding = (y + x / 4) / 5;
        int patch = (x + 2 * bedding) / 9;
        uint material = PassageGrain(patch, bedding);
        if (aboveFloor <= 2 && edge > 3 && PassageGrain(x / 4, slice.Floor) % 7 != 0) return WallID.GrayBrick;
        if (material % 9 < 2) return WallID.StoneSlab;
        return material % 9 < 5 ? WallID.Cave2Unsafe : WallID.CaveUnsafe;
    }

    private static uint PassageGrain(int x, int y) => HashLattice(unchecked((uint)x * 397u ^ (uint)y * 3137u));

    private static bool CompleteAncientPassage(AncientPassage passage, out string failure)
    {
        Point valley = passage.Landing[^1];
        if (!StepReachesTerrain(passage.Start - 1, passage.Slices[0].Floor) || !StepReachesTerrain(valley.X + 1, valley.Y))
        { failure = "ancient passage approach is blocked"; return false; }
        int previousFloor = passage.Slices[0].Floor;
        foreach (var slice in passage.Slices)
        {
            int x = slice.X;
            if (Math.Abs(previousFloor - slice.Floor) > 1 || !WorldGen.SolidTile(x, slice.Floor))
            { failure = $"ancient passage paving ({x},{slice.Floor})"; return false; }
            // Include headroom over the adjoining stair tread, in both directions.
            int nextFloor = x == passage.End ? passage.Landing[0].Y : passage.Slices[x + 1 - passage.Start].Floor;
            int clearance = Math.Min(Math.Min(previousFloor, nextFloor), slice.Floor) - 3;
            for (int y = clearance; y < slice.Floor; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.LiquidAmount == 0 && !WorldGen.SolidTile(x, y)) continue;
                failure = $"ancient passage clearance ({x},{y})";
                return false;
            }
            previousFloor = slice.Floor;
        }

        foreach (Point tread in passage.Landing)
        {
            Tile tile = Main.tile[tread.X, tread.Y];
            if (Math.Abs(previousFloor - tread.Y) > 1 || !IsPassageTread(tile))
            { failure = $"ancient passage valley crossing {tread} tile={(tile.HasTile ? tile.TileType : -1)}"; return false; }
            for (int y = Math.Min(previousFloor, tread.Y) - 3; y < tread.Y; y++)
                if (WorldGen.SolidTile(tread.X, y) || Main.tile[tread.X, y].LiquidAmount > 0)
                { failure = $"ancient passage valley clearance ({tread.X},{y})"; return false; }
            previousFloor = tread.Y;
        }

        int type = ModContent.TileType<AncientPassageInscription>();
        Tile inscription = Main.tile[passage.Inscription.X, passage.Inscription.Y];
        if (!inscription.HasTile || inscription.TileType != type)
        { failure = $"ancient passage inscription {passage.Inscription}"; return false; }
        foreach (Point torch in passage.Torches)
            if (!Main.tile[torch.X, torch.Y].HasTile || Main.tile[torch.X, torch.Y].TileType != TileID.Torches)
            { failure = $"ancient passage torch {torch}"; return false; }
        failure = "";
        return true;

        static bool StepReachesTerrain(int x, int landing)
        {
            for (int floor = landing - 1; floor <= landing + 1; floor++)
            {
                if (!WorldGen.SolidTile(x, floor)) continue;
                for (int y = Math.Min(floor, landing) - 3; y < floor; y++)
                    if (WorldGen.SolidTile(x, y) || Main.tile[x, y].LiquidAmount > 0) return false;
                return true;
            }
            return false;
        }
    }

    private static bool IsPassageTread(Tile tile) => tile.HasTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]);
}
