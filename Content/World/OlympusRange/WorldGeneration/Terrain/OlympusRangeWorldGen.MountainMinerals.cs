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
        private static void PopulateMountainMinerals(OlympusRangeContext context)
        {
            OlympusRangeRegion region = context.Region;
            OlympusRangeSettings settings = context.Settings;
            int baseSurfaceY = context.BaseSurfaceY;

            int edgeBuffer = settings.MountainEdgeBuffer;
            int leftStart = region.StartX;
            int leftEnd = region.CenterX - settings.CentralGapHalfWidth - edgeBuffer;
            int rightStart = region.CenterX + settings.CentralGapHalfWidth + edgeBuffer;
            int rightEnd = region.EndX;

            int maxY = ClampInt(baseSurfaceY + settings.MountainFillDepth + 80, 10, Main.maxTilesY - 10);

            ScatterCommonOresInRange(region, context.MountainSurfaceTargets, region.StartX, region.EndX, maxY);
            if (settings.IslandRange)
            {
                bool west = WorldGen.genRand.NextBool();
                TryScatterRareGoldVein(region, context.MountainSurfaceTargets, west ? leftStart : rightStart,
                    west ? leftEnd : rightEnd, maxY, .38f, ResolveWorldOre(WorldGen.SavedOreTiers.Gold, TileID.Gold));
            }
            else
            {
                TryScatterRareGoldVein(region, context.MountainSurfaceTargets, leftStart, leftEnd, maxY);
                TryScatterRareGoldVein(region, context.MountainSurfaceTargets, rightStart, rightEnd, maxY);
            }
            ScatterGemsInRange(region, context.MountainSurfaceTargets, leftStart, leftEnd, maxY);
            ScatterGemsInRange(region, context.MountainSurfaceTargets, rightStart, rightEnd, maxY);
        }

        private static void ScatterCommonOresInRange(
            OlympusRangeRegion region,
            int[] surfaceCache,
            int startX,
            int endX,
            int maxY)
        {
            if (endX <= startX)
                return;

            int left = ClampInt(startX, 10, Main.maxTilesX - 10);
            int right = ClampInt(endX, 10, Main.maxTilesX - 10);
            int clusterCount = ClampInt((right - left + 1) / 26, 18, 72);
            ushort[] commonOres =
            {
                ResolveWorldOre(WorldGen.SavedOreTiers.Copper, TileID.Copper),
                ResolveWorldOre(WorldGen.SavedOreTiers.Copper, TileID.Copper),
                ResolveWorldOre(WorldGen.SavedOreTiers.Iron, TileID.Iron),
                ResolveWorldOre(WorldGen.SavedOreTiers.Iron, TileID.Iron),
                ResolveWorldOre(WorldGen.SavedOreTiers.Silver, TileID.Silver)
            };

            for (int i = 0; i < clusterCount; i++)
            {
                int x = WorldGen.genRand.Next(left, right + 1);
                int surfaceIndex = x - region.StartX;
                if (surfaceIndex < 0 || surfaceIndex >= surfaceCache.Length)
                    continue;

                int surfaceY = surfaceCache[surfaceIndex];
                int minOreY = ClampInt(surfaceY + 12, 20, maxY - 12);
                int maxOreY = ClampInt(surfaceY + 190, minOreY + 1, maxY - 6);
                int y = WorldGen.genRand.Next(minOreY, maxOreY + 1);
                ushort oreType = commonOres[WorldGen.genRand.Next(commonOres.Length)];
                double strength = WorldGen.genRand.NextFloat(2.6f, 5.4f);
                int steps = WorldGen.genRand.Next(5, 15);
                PlaceMountainOre(x, y, strength, steps, oreType);
            }
        }

        private static void TryScatterRareGoldVein(
            OlympusRangeRegion region,
            int[] surfaceCache,
            int startX,
            int endX,
            int maxY, float chance = .22f, ushort ore = TileID.Gold)
        {
            if (endX <= startX || WorldGen.genRand.NextFloat() >= chance)
                return;

            int left = ClampInt(startX, 20, Main.maxTilesX - 20);
            int right = ClampInt(endX, 20, Main.maxTilesX - 20);
            int x = WorldGen.genRand.Next(left, right + 1);
            int surfaceIndex = x - region.StartX;
            if (surfaceIndex < 0 || surfaceIndex >= surfaceCache.Length)
                return;

            int surfaceY = surfaceCache[surfaceIndex];
            int minOreY = ClampInt(surfaceY + 36, 30, maxY - 24);
            int maxOreY = ClampInt(surfaceY + 210, minOreY + 1, maxY - 12);
            Vector2 cursor = new(x, WorldGen.genRand.Next(minOreY, maxOreY + 1));
            Vector2 direction = WorldGen.genRand.NextVector2Unit();
            direction.Y *= 0.55f;
            int nodes = WorldGen.genRand.Next(4, 9);

            for (int node = 0; node < nodes; node++)
            {
                PlaceMountainOre(
                    (int)cursor.X,
                    (int)cursor.Y,
                    WorldGen.genRand.NextFloat(2.2f, 4.4f),
                    WorldGen.genRand.Next(4, 10),
                    ore);

                direction = direction.RotatedBy(WorldGen.genRand.NextFloat(-0.72f, 0.72f));
                direction.Y = MathHelper.Clamp(direction.Y, -0.65f, 0.65f);
                cursor += Vector2.Normalize(direction) * WorldGen.genRand.NextFloat(5f, 12f);
                cursor.X = MathHelper.Clamp(cursor.X, left + 4f, right - 4f);
                cursor.Y = MathHelper.Clamp(cursor.Y, minOreY, maxOreY);
            }
        }

        private static ushort ResolveWorldOre(int savedOreType, ushort fallback)
        {
            return savedOreType > 0 && savedOreType <= ushort.MaxValue
                ? (ushort)savedOreType
                : fallback;
        }

        private static void ScatterGemsInRange(OlympusRangeRegion region, int[] surfaceCache, int startX, int endX, int maxY)
        {
            if (endX <= startX)
                return;

            int left = ClampInt(startX, 10, Main.maxTilesX - 10);
            int right = ClampInt(endX, 10, Main.maxTilesX - 10);
            int width = Math.Max(1, right - left + 1);
            int clusters = ClampInt(width / 180, 3, 10);

            ushort[] gemTypes =
            {
                TileID.Amethyst,
                TileID.Topaz,
                TileID.Sapphire,
                TileID.Emerald,
                TileID.Ruby,
                TileID.Diamond
            };

            for (int i = 0; i < clusters; i++)
            {
                int x = WorldGen.genRand.Next(left, right + 1);
                int surfaceIndex = x - region.StartX;
                if (surfaceIndex < 0 || surfaceIndex >= surfaceCache.Length)
                    continue;
                int surfaceY = surfaceCache[surfaceIndex];
                int minY = ClampInt(surfaceY + 8, 20, maxY - 10);
                int maxYLocal = ClampInt(surfaceY + 140, minY + 6, maxY - 10);
                int y = WorldGen.genRand.Next(minY, maxYLocal + 1);

                ushort gem = gemTypes[WorldGen.genRand.Next(gemTypes.Length)];
                double strength = WorldGen.genRand.NextFloat(2.2f, 4.0f);
                int steps = WorldGen.genRand.Next(6, 12);
                PlaceMountainOre(x, y, strength, steps, gem);
            }
        }
    }
}
