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
        private static bool IsVanillaEcologyDecoration(ushort tileType)
        {
            return tileType == TileID.Trees ||
                tileType == TileID.PalmTree ||
                tileType == TileID.VanityTreeSakura ||
                tileType == TileID.VanityTreeYellowWillow ||
                tileType == TileID.Saplings ||
                tileType == TileID.VanityTreeSakuraSaplings ||
                tileType == TileID.Plants ||
                tileType == TileID.Plants2 ||
                tileType == TileID.JunglePlants ||
                tileType == TileID.JunglePlants2 ||
                tileType == TileID.Vines ||
                tileType == TileID.JungleVines ||
                tileType == TileID.HallowedVines ||
                tileType == TileID.CrimsonVines ||
                tileType == TileID.CorruptPlants ||
                tileType == TileID.CrimsonPlants ||
                tileType == TileID.HallowedPlants ||
                tileType == TileID.HallowedPlants2 ||
                tileType == TileID.SmallPiles ||
                tileType == TileID.LargePiles ||
                tileType == TileID.LargePiles2 ||
                tileType == TileID.Stalactite ||
                tileType == TileID.Pots ||
                tileType == TileID.Cobweb ||
                tileType == TileID.MushroomPlants ||
                tileType == TileID.MushroomVines ||
                tileType == TileID.Cactus ||
                tileType == TileID.DyePlants;
        }

        private enum MountainEcologyBand
        {
            Foothill,
            Montane,
            Alpine
        }

        private static void BuildMountainEcology(
            OlympusRangeRegion region,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            int noTreeHalfWidth = settings.CentralGapHalfWidth + settings.CentralGapExtraWidth + settings.MountainEdgeBuffer + 8;
            int leftStart = ClampInt(region.StartX + _context.LeftToe + 14, 10, Main.maxTilesX - 10);
            int leftEnd = ClampInt(region.CenterX - noTreeHalfWidth, 10, Main.maxTilesX - 10);
            int rightStart = ClampInt(region.CenterX + noTreeHalfWidth, 10, Main.maxTilesX - 10);
            int rightEnd = ClampInt(region.EndX - _context.RightToe - 14, 10, Main.maxTilesX - 10);

            if (leftEnd > leftStart)
                BuildMountainSideEcology(leftStart, leftEnd, baseSurfaceY, settings);
            if (rightEnd > rightStart)
                BuildMountainSideEcology(rightStart, rightEnd, baseSurfaceY, settings);
        }

        private static void BuildMountainSideEcology(
            int startX,
            int endX,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            DecorateMountainGroundCover(startX, endX, baseSurfaceY, settings);
            DecorateMountainTrees(startX, endX, baseSurfaceY, settings);
        }

        private static void DecorateMountainGroundCover(
            int startX,
            int endX,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            for (int x = startX; x <= endX; x++)
            {
                int index = x - _context.Region.StartX;
                if (_context.NativeToe[index] || _context.NearMinorRuin(x) || _context.GlacialRiver.ContainsKey(x) ||
                    !TryFindSurfaceY(x, out int surfaceY))
                    continue;

                Tile surface = Framing.GetTileSafely(x, surfaceY);
                Tile above = Framing.GetTileSafely(x, surfaceY - 1);
                if (!surface.HasTile || above.HasTile || above.LiquidAmount > 0)
                    continue;

                float heightT = GetMountainHeightT(surfaceY, baseSurfaceY, settings);
                if (surface.TileType == TileID.SnowBlock)
                {
                    DecorateSnowfield(x, surfaceY, heightT, SurfaceGrade(_context, index));
                    continue;
                }
                if (IsSnowTile(surface.TileType)) continue;

                MountainEcologyBand band = GetMountainEcologyBand(heightT);

                float plantChance = band switch
                {
                    MountainEcologyBand.Foothill => 0.34f,
                    MountainEcologyBand.Montane => 0.21f,
                    _ => 0.025f
                };
                float stoneDetailChance = band switch
                {
                    MountainEcologyBand.Foothill => 0.055f,
                    MountainEcologyBand.Montane => 0.12f,
                    _ => 0.20f
                };

                float roll = WorldGen.genRand.NextFloat();
                if (roll < plantChance && surface.TileType == TileID.Grass)
                {
                    ushort plantType = WorldGen.genRand.NextFloat() < 0.28f
                        ? TileID.Plants2
                        : TileID.Plants;
                    WorldGen.PlaceTile(x, surfaceY - 1, plantType, mute: true, forced: true);
                }
                else if (settings.JungleRange && surface.TileType == TileID.JungleGrass && roll < plantChance)
                {
                    ushort plantType = WorldGen.genRand.NextBool(3) ? TileID.JunglePlants2 : TileID.JunglePlants;
                    WorldGen.PlaceTile(x, surfaceY - 1, plantType, mute: true);
                }
                else if (roll < plantChance + stoneDetailChance)
                {
                    WorldGen.PlaceTile(x, surfaceY - 1, TileID.SmallPiles, mute: true, forced: true);
                }
            }
        }

        private static void DecorateMountainTrees(
            int startX,
            int endX,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            int lastTreeX = int.MinValue / 2;
            for (int x = startX; x <= endX; x++)
            {
                int index = x - _context.Region.StartX;
                if (_context.NativeToe[index] || _context.NearMinorRuin(x) ||
                    _context.GlacialRiver.ContainsKey(x) || _context.GlacialRiver.ContainsKey(x - 4) ||
                    _context.GlacialRiver.ContainsKey(x + 4) ||
                    !TryFindSurfaceY(x, out int surfaceY))
                    continue;

                float heightT = GetMountainHeightT(surfaceY, baseSurfaceY, settings);
                ushort surface = Main.tile[x, surfaceY].TileType;
                if (surface == TileID.SnowBlock)
                {
                    if (TryGrowSnowfieldTree(x, surfaceY, heightT, SurfaceGrade(_context, index), lastTreeX))
                        lastTreeX = x;
                    continue;
                }
                if (IsSnowTile(surface) || heightT >= AlpineTreeline ||
                    settings.JungleRange && surface != TileID.JungleGrass ||
                    settings.IslandRange && surface != TileID.Grass)
                    continue;

                MountainEcologyBand band = GetMountainEcologyBand(heightT);
                float density;
                int minSpacing;
                int minClearance;

                if (band == MountainEcologyBand.Foothill)
                {
                    density = MathHelper.Lerp(0.34f, 0.26f, heightT / 0.38f);
                    minSpacing = 5;
                    minClearance = 20;
                }
                else if (band == MountainEcologyBand.Montane)
                {
                    float bandProgress = MathHelper.Clamp((heightT - 0.38f) / 0.34f, 0f, 1f);
                    density = MathHelper.Lerp(0.27f, 0.16f, bandProgress);
                    minSpacing = (int)MathF.Round(MathHelper.Lerp(7f, 11f, bandProgress));
                    minClearance = (int)MathF.Round(MathHelper.Lerp(18f, 15f, bandProgress));
                }
                else
                {
                    float bandProgress = MathHelper.Clamp((heightT - 0.72f) / 0.28f, 0f, 1f);
                    density = MathHelper.Lerp(0.06f, 0.02f, bandProgress);
                    minSpacing = (int)MathF.Round(MathHelper.Lerp(17f, 24f, bandProgress));
                    minClearance = 14;
                }

                if (x - lastTreeX < minSpacing || WorldGen.genRand.NextFloat() > density)
                    continue;

                if (ForceGrowTree(x, surfaceY, minClearance))
                    lastTreeX = x;
            }
        }

        private static float GetMountainHeightT(
            int surfaceY,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            int heightSpan = Math.Max(30, baseSurfaceY - settings.PeakTargetY);
            return MathHelper.Clamp((baseSurfaceY - surfaceY) / (float)heightSpan, 0f, 1f);
        }

        private static MountainEcologyBand GetMountainEcologyBand(float heightT)
        {
            if (heightT < 0.38f)
                return MountainEcologyBand.Foothill;
            if (heightT < 0.72f)
                return MountainEcologyBand.Montane;
            return MountainEcologyBand.Alpine;
        }

        private static bool TryPrepareTreeSoil(int x, int surfaceY, bool snowTree)
        {
            if (surfaceY <= 5 || surfaceY >= Main.maxTilesY - 10)
                return false;

            Tile tile = Main.tile[x, surfaceY];
            if (tile == null || !tile.HasTile)
                return false;

            if (tile.TileType is TileID.Grass or TileID.JungleGrass)
                return !snowTree;

            if (snowTree)
            {
                if (!IsSnowTile(tile.TileType))
                    return false;

                tile.TileType = TileID.SnowBlock;
                tile.HasTile = true;
                tile.IsHalfBlock = false;
                tile.Slope = SlopeType.Solid;
                WorldGen.SquareTileFrame(x, surfaceY, true);
                return true;
            }

            if (tile.TileType == TileID.Dirt || tile.TileType == TileID.Stone)
            {
                tile.TileType = TileID.Grass;
                tile.HasTile = true;
                tile.IsHalfBlock = false;
                tile.Slope = SlopeType.Solid;
                WorldGen.SquareTileFrame(x, surfaceY, true);
                return true;
            }

            return false;
        }

        private static bool ForceGrowTree(int x, int surfaceY, int clearance, bool snowTree = false)
        {

            if (!TreeFits(x, surfaceY, clearance) || !TryPrepareTreeSoil(x, surfaceY, snowTree))
                return false;

            int top = Math.Max(5, surfaceY - Math.Max(6, clearance));
            const int TrunkClearanceHalfWidth = 2;
            for (int clearX = x - TrunkClearanceHalfWidth; clearX <= x + TrunkClearanceHalfWidth; clearX++)
            {
                for (int y = surfaceY - 1; y >= top; y--)
                    if (!Main.tile[clearX, y].HasTile || IsVanillaEcologyDecoration(Main.tile[clearX, y].TileType) &&
                        !TileID.Sets.IsATreeTrunk[Main.tile[clearX, y].TileType])
                        Main.tile[clearX, y].ClearTile();
            }

            WorldGen.RangeFrame(
                x - TrunkClearanceHalfWidth - 1,
                top - 1,
                x + TrunkClearanceHalfWidth + 1,
                surfaceY);

            WorldGen.GrowTree(x, surfaceY);
            Tile trunk = Main.tile[x, surfaceY - 1];
            if (trunk != null && trunk.HasTile && trunk.TileType == TileID.Trees)
                return true;

            WorldGen.GrowTree(x, surfaceY);
            trunk = Main.tile[x, surfaceY - 1];
            if (trunk != null && trunk.HasTile && trunk.TileType == TileID.Trees)
                return true;

            return false;
        }

        private static bool HasVerticalClearance(int x, int startY, int height)
        {
            int top = Math.Max(5, startY - height);
            for (int y = startY; y >= top; y--)
            {
                Tile t = Main.tile[x, y];
                if (t != null && (t.HasTile || t.LiquidAmount > 0))
                    return false;
            }

            return true;
        }
    }
}
