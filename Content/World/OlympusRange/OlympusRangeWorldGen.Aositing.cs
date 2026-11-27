using System;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private const int AositingHalfWidth = 52;

    // Heights relative to the portal plinth. The inner end breaks off above the portal.
    private static int AositingRingHeight(int offset)
    {
        double t = (offset + 50) / 42.0;
        return 15 + (int)Math.Round(25 * Math.Sqrt(Math.Clamp(t * (2 - t), 0, 1)));
    }

    private static int AositingClearance(int offset)
    {
        if (offset is >= -51 and <= -7) return AositingRingHeight(offset + 1) + 3;
        if (Math.Abs(offset) <= 4) return 40;
        return offset < 26 ? 30 : 15;
    }

    /// <summary>生成山谷传送门遗迹「奥斯庭」。</summary>
    private static void BuildAositing(PortalFoundationProfile foundation)
    {
        int cx = foundation.CenterX, floor = foundation.TopY;
        for (int dx = -50; dx <= -8; dx++)
        {
            int x = cx + dx, height = AositingRingHeight(dx);
            int pierCenter = dx < -39 ? -46 : -32;
            int pier = Math.Abs(dx - pierCenter);
            int cap = floor - AositingRingHeight(pierCenter) + 5;
            // The capitals have level beds. Buried courses spread the load at each foot.
            for (int y = floor - height + 2; y < foundation.BottomY; y++)
            {
                int baseDepth = y - (floor - 1);
                int width = y <= cap || baseDepth >= 3 ? 3 : y == cap + 1 || baseDepth >= 0 ? 2 : 1;
                if (pier <= width)
                {
                    bool seam = (y - cap) % 7 == 0 || (dx == pierCenter + 1 && y > cap + 2);
                    Main.tile[x, y].WallType = seam || baseDepth >= 3 ? WallID.GrayBrick : WallID.MarbleBlock;
                }
                else if (dx is > -44 and < -34 && y >= floor - 3 + Math.Abs(dx + 40) / 2)
                    Main.tile[x, y].WallType = WallID.StoneSlab;
            }

            // Joints follow the individual blocks through the curved ring.
            int depth = Math.Max(4, height - AositingRingHeight(dx - 1) + 2);
            for (int i = 0; i < depth; i++)
            {
                if (dx >= -11 && dx + 11 > (i == 1 ? 3 : i == 2 ? 2 : 0)) continue;
                int joint = (dx + 54 + i / 2) % 9;
                bool bronze = i == depth - 2 && joint > 1 && dx is not (>= -27 and <= -23);
                ushort stone = joint == 0 ? TileID.GrayBrick : joint < 3 ? TileID.StoneSlab : TileID.MarbleBlock;
                if (i == 0 && dx is >= -48 and <= -44 or -36 or -35)
                    stone = TileID.GreenMoss;
                SetTile(x, floor - height + i, bronze ? TileID.CopperBrick : stone);
            }
        }

        // One-tile risers join the valley floor to the west end of the plinth.
        for (int step = 1; step <= PortalFoundationRiseTiles; step++)
        {
            int x = cx - foundation.TopHalfWidth - step * 2;
            for (int y = floor + step; y <= foundation.BottomY; y++)
            {
                SetTile(x, y, TileID.StoneSlab);
                SetTile(x + 1, y, TileID.StoneSlab);
            }
        }

        for (int dx = foundation.TopHalfWidth; dx <= AositingHalfWidth; dx++)
        {
            int rise = Math.Min((dx - foundation.TopHalfWidth) / 2, AositingHalfWidth - dx - PortalFoundationRiseTiles);
            int surface = floor - rise;
            for (int y = surface; y <= foundation.BottomY; y++)
            {
                int layer = y - surface;
                bool joint = (dx + layer / 2) % 7 == 0;
                ushort material = layer switch
                {
                    0 when dx is 43 or 44 or >= 50 => TileID.GreenMoss,
                    1 when !joint && dx < 48 => TileID.CopperBrick,
                    < 4 when !joint => TileID.MarbleBlock,
                    _ => y >= floor + 4 ? TileID.Stone : TileID.GrayBrick
                };
                SetTile(cx + dx, y, material);
            }
        }

        // A single luminous inclusion sits inside the weathered bronze collar.
        for (int row = 0; row < 6; row++)
        {
            int halfWidth = row switch { 0 or 3 => 2, 1 or 2 => 3, 4 => 1, _ => 0 };
            for (int dx = -halfWidth; dx <= halfWidth; dx++)
            {
                ushort material = row == 2 && dx == 0 ? TileID.SapphireGemspark :
                    row == 1 || (row == 4 && dx == 0) ? TileID.CopperBrick : TileID.MarbleBlock;
                SetTile(cx + dx, floor - 38 + row, material);
            }
        }

        WorldGen.RangeFrame(cx - AositingHalfWidth - 1, floor - 42, cx + AositingHalfWidth + 1, foundation.BottomY + 1);
    }
}
