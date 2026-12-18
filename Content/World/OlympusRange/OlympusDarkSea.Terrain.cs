using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusDarkSea
{
    private static int[] ScaleSeepSites(int width)
    {
        float widthScale = width / (float)OriginalSeaWidth;
        return Array.ConvertAll(OriginalSeepSites, x => (int)MathF.Round(x * widthScale));
    }

    internal static int SeaFloorY(int x)
    {
        if (At(x * 16f))
        {
            if (ModContent.GetInstance<OlympusDarkSeaSeafloor>().FloorYAt(x) is int floor)
                return floor;
            if (VoyageActive && (uint)x < (uint)Main.maxTilesX)
                return OlympusDarkSeaSeafloor.ScanFloorY(x);
            if (Main.maxTilesY == PreviousSeaHeight)
                return PreviousSeaFloorY(x, CurrentSeaWidth);
        }

        return DeepSeaFloorY(x, CurrentSeaWidth) + WaterY - LegacyWaterY;
    }

    private static int DeepSeaFloorY(int x, int width)
    {
        int previousDepth = PreviousSeaFloorY(x, width) - LegacyWaterY;
        float relief = Math.Clamp((previousDepth - PreviousShallowWaterDepth) /
            (float)(MaxDeepSeaDepth - PreviousShallowWaterDepth), 0f, 1f);
        return LegacyWaterY + (int)MathF.Round(MathHelper.Lerp(MinDeepSeaDepth, MaxDeepSeaDepth, relief));
    }

    private static int CalculateSeaHeight(int width)
    {
        int waterTiles = 0;
        for (int x = 0; x < width; x++)
            waterTiles += DeepSeaFloorY(x, width) - LegacyWaterY;

        return LegacyWaterY + (int)Math.Round(waterTiles * 100d / (width * WaterTilePercent));
    }

    private static int PreviousSeaFloorY(int x, int width)
    {
        float widthScale = width / (float)OriginalSeaWidth;
        float edgeDistance = Math.Min(x, width - 1 - x) / widthScale;
        float layoutX = x / widthScale;
        float shelf = MathHelper.SmoothStep(0f, 1f, (edgeDistance - 18f) / 220f);
        float broadRidge = ReefRidgeAt(layoutX);
        float trench = TrenchAt(layoutX);
        float undulation = MathF.Sin(layoutX * .012f + 1.1f) * 8f +
            MathF.Sin(layoutX * .031f + MathF.Sin(layoutX * .006f) * 1.4f) * 4f +
            MathF.Sin(layoutX * .097f + .8f) * 2f;
        float outcrop = SeepOutcrop(layoutX);
        float floor = 165f + shelf * 435f + trench * 102f - broadRidge * 42f + undulation - outcrop;
        if (width != OriginalSeaWidth)
            floor = LegacyWaterY + (floor - LegacyWaterY) * SeaDepthScale;

        return Math.Clamp((int)MathF.Round(floor), LegacyWaterY + 18, PreviousSeaHeight - 20);
    }

    private static float ReefRidgeAt(float x)
    {
        float westRidge = MathF.Exp(-MathF.Pow((x - 164f) / 35f, 2f));
        float eastRidge = MathF.Exp(-MathF.Pow((x - 436f) / 39f, 2f));
        return Math.Max(westRidge, eastRidge);
    }

    private static float TrenchAt(float x) => MathF.Exp(-MathF.Pow((x - 300f) / 72f, 2f));

    private static float SeepOutcrop(float x)
    {
        float rise = 0f;
        for (int i = 0; i < OriginalSeepSites.Length; i++)
            rise = Math.Max(rise, MathHelper.SmoothStep(1f, 0f, Math.Abs(x - OriginalSeepSites[i]) / (5f + i)) * (6f + i * 2f));
        return rise;
    }

    private static void BuildRoute(int seed)
    {
        Main.spawnTileX = WestMooring;
        Main.spawnTileY = DeckY;
        Main.worldSurface = DeckY;
        Main.rockLayer = WaterY + MinDeepSeaDepth;

        var seafloor = OlympusDarkSeaSeafloor.CreateProfile(seed, SeaWidth, WaterY, SeaHeight, ExpandedSeepSites);
        for (int x = 0; x < SeaWidth; x++)
            WriteSeafloorColumn(x, WaterY, SeaHeight, seafloor[x]);

        FrameSeafloor(seed, seafloor, WaterY, SeaHeight);
        Liquid.ReInit();
        WorldGen.WaterCheck();
    }

    internal static void WriteSeafloorColumn(int x, int waterY, int height, OlympusDarkSeaSeafloor.Column column)
    {
        for (int y = waterY; y < height; y++)
        {
            if (column.IsSolidAt(y))
            {
                SetTile(x, y, column.TileAt(y));
                continue;
            }

            Tile tile = Main.tile[x, y];
            tile.LiquidType = LiquidID.Water;
            tile.LiquidAmount = byte.MaxValue;
        }
    }

    internal static void FrameSeafloor(int seed, OlympusDarkSeaSeafloor.Column[] seafloor, int waterY, int height,
        int firstColumn = 1, int lastColumn = int.MaxValue)
    {
        int stop = Math.Min(lastColumn, seafloor.Length - 1);
        for (int x = firstColumn; x < stop; x++)
        {
            var column = seafloor[x];
            // On the taller island, only frame the exposed shelf and the sides of the overhang.
            int lastSurface = Math.Max(column.FloorY, Math.Max(seafloor[x - 1].FloorY, seafloor[x + 1].FloorY));
            int lastUndercut = Math.Max(column.UndercutBottom, Math.Max(seafloor[x - 1].UndercutBottom, seafloor[x + 1].UndercutBottom));
            int end = height == SeaHeight ? height - 1 : Math.Min(height - 1, Math.Max(lastSurface, lastUndercut) + 2);
            for (int y = column.FloorY; y < end; y++)
                if (column.IsSolidAt(y))
                    WorldGen.TileFrame(x, y);
        }

        ModContent.GetInstance<OlympusDarkSeaSeafloor>().Record(seafloor);
        OlympusMarineEcology.DecorateCrossing(seed, waterY, seafloor, firstColumn, stop);
    }

    private static void SetTile(int x, int y, ushort type)
    {
        Tile tile = Main.tile[x, y];
        tile.HasTile = true;
        tile.TileType = type;
        tile.LiquidAmount = 0;
    }
}
