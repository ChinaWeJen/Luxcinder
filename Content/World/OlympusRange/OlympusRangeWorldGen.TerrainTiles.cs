using System;
using System.Collections.Generic;
using Luxcinder;
using Luxcinder.Configs;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.Utilities;
using Terraria.WorldBuilding;
namespace Luxcinder.Content.World.OlympusRange
{
    public static partial class OlympusRangeWorldGen
    {
        private static bool IsJungleTile(ushort tileType)
        {
            return tileType == TileID.JungleGrass
                   || tileType == TileID.Mud
                   || tileType == TileID.JunglePlants
                   || tileType == TileID.JunglePlants2
                   || tileType == TileID.JungleVines
                   || tileType == TileID.Hive
                   || tileType == TileID.HoneyBlock
                   || tileType == TileID.LivingMahogany;
        }

        private static bool IsDesertTile(ushort tileType)
        {
            return tileType == TileID.Sand
                   || tileType == TileID.Sandstone
                   || tileType == TileID.HardenedSand
                   || tileType == TileID.FossilOre
                   || tileType == TileID.CorruptSandstone
                   || tileType == TileID.CrimsonSandstone
                   || tileType == TileID.CorruptHardenedSand
                   || tileType == TileID.CrimsonHardenedSand
                   || tileType == TileID.Ebonsand
                   || tileType == TileID.Crimsand;
        }

        private static bool IsSnowTile(ushort tileType)
        {
            return tileType == TileID.SnowBlock
                   || tileType == TileID.IceBlock
                   || tileType == TileID.CorruptIce
                   || tileType == TileID.FleshIce
                   || tileType == TileID.HallowedIce;
        }

        private static bool IsDungeonTile(ushort tileType)
        {
            return tileType == TileID.BlueDungeonBrick ||
                tileType == TileID.GreenDungeonBrick ||
                tileType == TileID.PinkDungeonBrick ||
                tileType == TileID.LihzahrdBrick;
        }

        private static bool TryFindSurfaceY(int x, int startY, int endY, out int surfaceY)
        {
            surfaceY = -1;
            int top = ClampInt(startY, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(endY, 10, Main.maxTilesY - 10);
            if (bottom < top)
                return false;

            for (int y = top; y <= bottom; y++)
            {
                Tile tile = Framing.GetTileSafely(x, y);
                if (tile.HasTile)
                {
                    surfaceY = y;
                    return true;
                }
            }

            return false;
        }

        private static void ClearTilesAndWallsInRect(int left, int right, int top, int bottom)
        {
            int clampedLeft = ClampInt(left, 10, Main.maxTilesX - 10);
            int clampedRight = ClampInt(right, 10, Main.maxTilesX - 10);
            int clampedTop = ClampInt(top, 10, Main.maxTilesY - 10);
            int clampedBottom = ClampInt(bottom, 10, Main.maxTilesY - 10);
            if (clampedRight < clampedLeft || clampedBottom < clampedTop)
                return;

            for (int x = clampedLeft; x <= clampedRight; x++)
            {
                for (int y = clampedTop; y <= clampedBottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    ClearTile(x, y);
                    if (tile.WallType != 0)
                    {
                        tile.WallType = 0;
                        tile.WallColor = 0;
                    }
                }
            }

            WorldGen.RangeFrame(clampedLeft - 1, clampedTop - 1, clampedRight + 1, clampedBottom + 1);
        }

        private static void SetTile(int x, int y, ushort tileType)
        {
            if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                return;

            Tile tile = Framing.GetTileSafely(x, y);

            if (tile.HasTile && IsDungeonTile(tile.TileType))
                return;

            if (tile.HasTile && tile.TileType != tileType && IsFrameImportant(tile.TileType))
                tile.ClearTile();

            tile.HasTile = true;
            tile.TileType = tileType;
            tile.IsHalfBlock = false;
            tile.Slope = SlopeType.Solid;
            tile.LiquidAmount = 0;
        }

        private static void ClearTile(int x, int y)
        {
            if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                return;

            Tile tile = Framing.GetTileSafely(x, y);

            tile.ClearTile();

            tile.HasTile = false;
            tile.LiquidAmount = 0;
        }

        private static bool IsFrameImportant(ushort tileType)
        {
            return tileType < Main.tileFrameImportant.Length && Main.tileFrameImportant[tileType];
        }

        private static int AverageSurfaceY(int[] surfaceCache, int centerIndex, int radius)
        {
            if (surfaceCache.Length == 0)
                return 0;

            int left = Math.Max(0, centerIndex - radius);
            int right = Math.Min(surfaceCache.Length - 1, centerIndex + radius);
            int count = 0;
            int sum = 0;

            for (int i = left; i <= right; i++)
            {
                sum += surfaceCache[i];
                count++;
            }

            return count == 0 ? 0 : sum / count;
        }

        private static int LerpInt(int a, int b, float t)
        {
            if (t <= 0f)
                return a;
            if (t >= 1f)
                return b;
            return (int)Math.Round(a + (b - a) * t);
        }

        private static float SmoothStep(float t)
        {
            if (t <= 0f)
                return 0f;
            if (t >= 1f)
                return 1f;
            return t * t * (3f - 2f * t);
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (min > max)
            {
                int swap = min;
                min = max;
                max = swap;
            }

            if (value < min)
                return min;
            if (value > max)
                return max;
            return value;
        }

        private static bool TryFindSurfaceY(int x, out int surfaceY)
        {
            int i = x - _context.Region.StartX;
            surfaceY = (uint)i < _context.Region.Width ? _context.MountainSurfaceTargets[i] : -1;
            return surfaceY > 0;
        }
    }
}
