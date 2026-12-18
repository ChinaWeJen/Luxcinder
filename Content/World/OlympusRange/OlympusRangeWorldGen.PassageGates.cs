using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private readonly record struct PassageGate(int Center, int Radius, int Base)
    {
        internal int Top => Base - 21;

        internal int Opening(int x)
        {
            float t = Math.Min(1f, Math.Abs(x - Center) / (float)(Radius - 2));
            return Base - 9 - (int)MathF.Round(6f * MathF.Sqrt(1f - t * t));
        }
    }

    private static PassageGate[] PlanPassageGates(PassageSlice[] slices)
    {
        int radius = slices.Length < 90 ? 6 : 9;
        return [PlanGate(radius), PlanGate(slices.Length - 1 - radius)];

        PassageGate PlanGate(int center)
        {
            int baseY = slices[center].Floor;
            for (int i = center - radius; i <= center + radius; i++)
                baseY = Math.Min(baseY, slices[i].Floor);

            var gate = new PassageGate(slices[center].X, radius, baseY);
            for (int i = center - radius; i <= center + radius; i++)
            {
                var slice = slices[i];
                int ceiling = Math.Min(slice.Ceiling, gate.Opening(slice.X));
                slices[i] = slice with { Ceiling = ceiling };
            }
            return gate;
        }
    }

    private static void BuildPassageGate(AncientPassage passage, PassageGate gate)
    {
        foreach (PassageSlice slice in GateSlices(passage, gate))
        {
            int x = slice.X;
            for (int y = gate.Top; y < slice.Floor; y++)
            {
                Tile tile = Main.tile[x, y];
                if (GateStone(gate, slice, y) is ushort stone)
                {
                    ClearTile(x, y);
                    ClearRootCaveWiring(tile);
                    SetTile(x, y, stone);
                    tile.TileColor = PaintID.None;
                }
                else if (y >= slice.Ceiling && GateBacking(gate, slice, y) is ushort wall)
                {
                    tile.WallType = wall;
                    tile.WallColor = PaintID.None;
                }
            }
        }
    }

    private static IEnumerable<PassageSlice> GateSlices(AncientPassage passage, PassageGate gate)
    {
        for (int x = gate.Center - gate.Radius; x <= gate.Center + gate.Radius; x++)
            yield return passage.Slices[(x - passage.Start) * passage.Direction];
    }

    private static ushort? GateStone(PassageGate gate, PassageSlice slice, int y)
    {
        if (y >= slice.Ceiling) return null;
        int distance = Math.Abs(slice.X - gate.Center);
        int height = gate.Base - y;
        int voussoir = gate.Opening(slice.X) - y;
        return height switch
        {
            21 when distance <= 2 => TileID.MarbleBlock,
            20 when distance <= gate.Radius - 2 => distance == 0 ? TileID.SandstoneBrick : TileID.GrayBrick,
            19 => TileID.StoneSlab,
            18 when distance < gate.Radius => distance % 3 == 0 ? TileID.MarbleBlock : TileID.GrayBrick,
            17 => TileID.StoneSlab,
            _ when y >= gate.Top && voussoir is >= 1 and <= 3 && distance < gate.Radius =>
                voussoir == 2 || distance == 0 ? TileID.MarbleBlock : TileID.GrayBrick,
            _ => null
        };
    }

    private static ushort? GateBacking(PassageGate gate, PassageSlice slice, int y)
    {
        int distance = Math.Abs(slice.X - gate.Center);
        int pier = gate.Radius - distance;
        int rise = slice.Floor - y;
        int aperture = y - gate.Opening(slice.X);

        // The jambs and plinths sit in the back wall so the stone gate stays walkable.
        if (pier <= 2 && rise <= 3) return rise == 2 ? WallID.StoneSlab : WallID.GrayBrick;
        if (pier <= 1)
            return aperture is 0 or 1 || rise == 4 ? WallID.MarbleBlock : pier == 0 ? WallID.GrayBrick : WallID.StoneSlab;
        if (aperture is >= 0 and <= 1) return distance % 3 == 0 ? WallID.MarbleBlock : WallID.StoneSlab;
        if (distance == 0 && aperture == 2) return WallID.SandstoneBrick;
        return null;
    }

    private static bool CompletePassageGates(AncientPassage passage, out string failure)
    {
        foreach (var gate in passage.Gates)
            foreach (var slice in GateSlices(passage, gate))
                for (int y = gate.Top; y < slice.Ceiling; y++)
                    if (GateStone(gate, slice, y) is ushort stone &&
                        (!WorldGen.SolidTile(slice.X, y) || Main.tile[slice.X, y].TileType != stone))
                    {
                        failure = $"ancient passage gate ({slice.X},{y})";
                        return false;
                    }
        failure = "";
        return true;
    }
}
