using System.IO;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World;

internal static class SunkenSanctumWorldGen
{
    internal static void Build()
    {
        var mod = ModContent.GetInstance<Luxcinder>();
        using var reader = new StreamReader(mod.GetFileStream("Content/World/SunkenSanctum/Layout.txt"));
        string[] rows = reader.ReadToEnd().TrimEnd().Replace("\r", "").Split('\n');
        Rectangle desert = GenVars.UndergroundDesertLocation;
        var anyTile = Enumerable.Repeat(true, TileLoader.TileCount).ToArray();
        Rectangle? best = null;
        int bestScore = -1;
        // Include the layer just below the desert for seeds whose entire hive is reserved.
        for (int dy = -26; dy <= 16; dy += 6)
        for (int x = Math.Max(20, desert.Left - 12); x + rows[0].Length < Math.Min(Main.maxTilesX - 20, desert.Right + 12); x += 5)
        {
            Rectangle site = new(x, desert.Bottom + dy, rows[0].Length, rows.Length);
            if (site.Top <= Main.worldSurface || site.Bottom >= Main.UnderworldLayer - 8 ||
                !GenVars.structures.CanPlace(site, anyTile, 2)) continue;

            int score = 0;
            for (int dx = -5; dx < 0; dx++)
            for (int y = 28; y <= 35; y++)
                if (!WorldGen.SolidTile(site.X + dx, site.Y + y)) score += 4;
            score += 30 - Math.Abs(dy + 16);
            if (score <= bestScore || !CanBuild(site, rows)) continue;
            best = site;
            bestScore = score;
        }

        if (best is not Rectangle area)
        {
            mod.Logger.Info("[SunkenSanctum] No safe desert-bottom site found.");
            return;
        }

        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
        {
            char cell = rows[y][x];
            if (cell == '_') continue;
            Tile tile = Main.tile[area.X + x, area.Y + y];
            tile.ClearEverything();
            if (cell != '-') tile.WallType = cell switch
            {
                'g' or 'P' => WallID.GoldBrick,
                'p' => WallID.SandstoneBrick,
                'b' => WallID.MarbleBlock,
                _ => WallID.SmoothSandstone
            };
            if (cell is '#' or '*' or 'G' or 's' or 'W')
            {
                tile.HasTile = true;
                tile.TileType = cell switch
                {
                    '*' => TileID.TopazGemspark,
                    'G' => TileID.GoldBrick,
                    's' => TileID.Sandstone,
                    _ => TileID.SandstoneBrick
                };
            }
        }
        // Place mechanisms after the supporting masonry and before framing.
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
        {
            char cell = rows[y][x];
            if (cell is not ('P' or 'W' or 'T')) continue;
            int i = area.X + x, j = area.Y + y;
            Tile tile = Main.tile[i, j];
            if (cell == 'P')
                WorldGen.PlaceTile(i, j, TileID.PressurePlates, mute: true, style: 2);
            else if (cell == 'T')
            {
                WorldGen.PlaceTile(i, j, TileID.Explosives, mute: true);
                tile.IsTileInvisible = true;
            }
            tile.RedWire = true;
        }
        for (int x = area.Left - 1; x <= area.Right; x++)
        for (int y = area.Top - 1; y <= area.Bottom; y++)
        {
            WorldGen.SquareTileFrame(x, y);
            WorldGen.SquareWallFrame(x, y);
        }
        BuildingStudioIntegrations.Apply("SunkenSanctum", area);
        GenVars.structures.AddProtectedStructure(area, 2);
        mod.Logger.Info($"[SunkenSanctum] Placed at {area.Center}.");
    }

    private static bool CanBuild(Rectangle area, string[] rows)
    {
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
        {
            if (rows[y][x] == '_') continue;
            Tile tile = Main.tile[area.X + x, area.Y + y];
            if (FinalStructurePlacement.IsImportant(tile) || tile.RedWire ||
                tile.HasTile && tile.TileType == TileID.MinecartTrack) return false;
        }
        return true;
    }
}
