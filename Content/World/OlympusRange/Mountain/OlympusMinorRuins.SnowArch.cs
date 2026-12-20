using Terraria.ID;

namespace Luxcinder.Content.World.OlympusRange;

internal static partial class OlympusMinorRuins
{
    private const int SnowArchWidth = 47;
    private const int SnowArchHeight = 42;

    private static void BuildSnowArch(Site site)
    {
        const int Center = 22;
        const int Spring = 21;
        const int PassageHeight = 5;
        var roof = new int[SnowArchWidth];

        for (int row = 1; row <= 39; row++)
        {
            // The right-hand return is darker and wider so the arch reads as a deep stone gate.
            (int left, int right) = row switch
            {
                <= 2 => (3, 44),
                <= 5 => (4, 43),
                <= 7 => (5, 42),
                <= 20 => (6, 41),
                <= 23 => (5, 42),
                <= 33 => (6, 41),
                34 => (5, 42),
                35 or 36 => (3, 43),
                37 => (2, 44),
                38 => (4, 42),
                _ => (7, 38)
            };
            float rise = Math.Clamp((row - Spring) / 12f, 0f, 1f);
            int opening = row < 33 ? (int)MathF.Round(10f * MathF.Sqrt(1f - rise * rise)) : -1;

            for (int x = left; x <= right; x++)
            {
                int distance = Math.Abs(x - Center);
                if (distance <= opening || row == 39 && x is 8 or 29 or 37 ||
                    row == 38 && x is >= 39 and <= 41 ||
                    row is >= 29 and <= 31 && x == 41)
                    continue;

                // The footings continue through the background at walking height.
                Tile tile = Main.tile[At(x), Y(row)];
                if (row < PassageHeight)
                {
                    tile.WallType = row == 3 || x is 5 or 38 ? WallID.StoneSlab : WallID.GrayBrick;
                    if (x >= 38) tile.WallColor = PaintID.GrayPaint;
                    continue;
                }

                bool reveal = row <= 33 && distance <= opening + 2;
                bool cornice = row is 5 or 7 or 21 or 23 or 34 or 37 or 39;
                bool returnFace = x >= right - 3;
                bool joint = reveal && (row + distance / 2) % 5 == 0;
                bool chip = (row * 19 + x * 13) % 43 <= 2;
                ushort stone = returnFace || joint ? TileID.Granite
                    : reveal || cornice ? TileID.StoneSlab
                    : chip ? TileID.Stone : TileID.GrayBrick;
                Put(At(x), Y(row), stone);
                if (returnFace && row is not (5 or 21 or 37))
                    tile.TileColor = PaintID.GrayPaint;
                roof[x] = row;
            }
        }

        // Recessed easterly panels, dark roundels and a carved band beneath the coping.
        for (int row = 9; row <= 18; row++)
        {
            for (int x = 7; x <= 9; x++)
                Inlay(x, row, x == 8 && row is not (9 or 18) ? TileID.Granite : TileID.StoneSlab);
            for (int x = 34; x <= 37; x++)
                Inlay(x, row, x is 35 or 36 && row is not (9 or 18) ? TileID.Granite : TileID.StoneSlab);
        }
        for (int x = 8; x <= 36; x++)
            if (x % 4 != 3)
                Inlay(x, 35, x % 4 == 1 ? TileID.StoneSlab : TileID.Granite);
        foreach (int x in new[] { 9, 35 })
        {
            Inlay(x, 26, TileID.CopperBrick, PaintID.BrownPaint);
            Inlay(x - 1, 26, TileID.Granite);
            Inlay(x + 1, 26, TileID.Granite);
            Inlay(x, 25, TileID.Granite);
            Inlay(x, 27, TileID.Granite);
        }

        // Connected drifts sit on the crown, with shorter deposits on the projecting shoulders.
        for (int x = 2; x <= 44; x++)
        {
            int cap = roof[x];
            if (cap < 34 || x is 2 or 18 or 41 or 44) continue;
            int depth = x is >= 8 and <= 15 or >= 25 and <= 32 ? 2 : 1;
            if (x is 11 or 29) depth++;
            for (int n = 1; n <= depth; n++)
                Put(At(x), Y(cap + n), TileID.SnowBlock);
        }
        foreach (int x in new[] { 5, 39, 42 })
            if (!Main.tile[At(x), Y(24)].HasTile && Main.tile[At(x), Y(23)].HasTile)
                Put(At(x), Y(24), TileID.SnowBlock);
        foreach (int x in new[] { 1, 2, 4, 43, 44, 45 })
            Put(At(x), Y(1), x is 1 or 45 ? TileID.StoneSlab : TileID.SnowBlock);

        WorldGen.PlaceTile(At(12), Y(10), TileID.Torches, mute: true);
        WorldGen.PlaceTile(At(32), Y(10), TileID.Torches, mute: true);

        int At(int x) => site.Floor.X + (site.Mirror ? SnowArchWidth - 1 - x : x);
        int Y(int row) => site.Floor.Y - row;

        void Inlay(int x, int row, ushort stone, byte paint = PaintID.None)
        {
            Put(At(x), Y(row), stone);
            Tile tile = Main.tile[At(x), Y(row)];
            tile.TileColor = paint;
        }
    }
}
