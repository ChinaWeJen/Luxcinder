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
        private readonly struct TempleProfile
        {
            public readonly int CenterX;
            public readonly int IslandHalfWidth;
            public readonly int IslandHeight;
            public readonly int PlateauTopY;
            public readonly IslandBounds Bounds;
            public readonly bool SnowCovered;

            public TempleProfile(int centerX, int islandHalfWidth, int islandHeight, int plateauTopY, IslandBounds bounds, bool snowCovered)
            {
                CenterX = centerX;
                IslandHalfWidth = islandHalfWidth;
                IslandHeight = islandHeight;
                PlateauTopY = plateauTopY;
                Bounds = bounds;
                SnowCovered = snowCovered;
            }
        }

        private static TempleProfile ComputeTempleProfile(OlympusRangeContext context)
        {
            int centerX = context.Region.CenterX;
            OlympusRangeSettings settings = context.Settings;
            int centralHalfWidth = settings.CentralGapHalfWidth + settings.CentralGapExtraWidth;
            int gap = ClampInt((int)(centralHalfWidth * 0.18f), 10, 18);
            int islandHalfWidth = Math.Max(14, centralHalfWidth - gap);
            int baseHeight = ClampInt((int)Math.Round(islandHalfWidth * 0.55f), 20, 60);
            int islandHeight = ClampInt((int)Math.Round(baseHeight * 0.30f), 8, 28);
            if (settings.IslandRange)
            {
                islandHalfWidth += (int)Math.Round(islandHalfWidth * 0.15f);
                islandHeight += 6;
            }
            int plateauOffset = (int)Math.Round(islandHeight * 0.85f);
            int centerDrop = (int)Math.Round(islandHeight * 0.30f);
            const int IslandCourtyardBelowSummit = 24;
            int topY = Math.Max(20, settings.IslandRange
                ? context.MountainSurfaceTargets.Min() + IslandCourtyardBelowSummit + centerDrop + plateauOffset - islandHeight
                : settings.PeakTargetY - 8);
            int centerY = ClampInt(topY + islandHeight, 30, Main.maxTilesY - 200);
            centerY = ClampInt(centerY - centerDrop, 30, Main.maxTilesY - 200);

            int left = ClampInt(centerX - islandHalfWidth, 10, Main.maxTilesX - 10);
            int right = ClampInt(centerX + islandHalfWidth, 10, Main.maxTilesX - 10);
            int top = ClampInt(centerY - islandHeight, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(centerY + islandHeight, 10, Main.maxTilesY - 10);

            IslandBounds bounds = new IslandBounds(left, right, top, bottom);
            int plateauTopY = ClampInt(centerY - plateauOffset, top, centerY);
            return new TempleProfile(centerX, islandHalfWidth, islandHeight, plateauTopY, bounds, settings.IslandRange);
        }

        private static void BuildTempleSanctuaryIsland(TempleProfile profile)
        {
            IslandBounds bounds = profile.Bounds;
            int left = bounds.Left;
            int right = bounds.Right;

            for (int x = left; x <= right; x++)
            {
                GetSanctuaryIslandColumn(profile, x, out int colTop, out int colBottom);
                for (int y = colTop; y <= colBottom; y++)
                    SetTile(x, y, GetSanctuaryIslandTile(profile, x, y, colTop, colBottom));
            }

            if (!profile.SnowCovered)
                DecorateTempleSanctuaryIsland(profile);
        }

        private static bool TryPlaceSpeechlessSeaRuins(TempleProfile profile)
        {
            const RuinsSiteId SiteId = RuinsSiteId.SpeechlessSeaRuins;
            const int Width = SpeechlessSeaRuins.TileWidth;
            const int Height = SpeechlessSeaRuins.TileHeight;
            int left = profile.CenterX - Width / 2;
            int right = left + Width - 1;
            int floorY = profile.PlateauTopY;
            int top = floorY - Height;
            if (left - 2 < profile.Bounds.Left || right + 2 > profile.Bounds.Right ||
                !WorldGen.InWorld(left - 2, top - 2, 12) ||
                !WorldGen.InWorld(right + 2, floorY + 2, 12))
                return false;

            for (int x = left; x <= right; x++)
            {
                Tile floor = Main.tile[x, floorY];
                if (!floor.HasTile || !Main.tileSolid[floor.TileType])
                    return false;

                for (int y = top; y <= floorY; y++)
                {
                    Tile tile = Main.tile[x, y];
                    if (tile.HasTile && (Main.tileFrameImportant[tile.TileType] || IsDungeonTile(tile.TileType)))
                        return false;
                }
            }

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y < floorY; y++)
                {
                    ClearTile(x, y);
                    Main.tile[x, y].LiquidAmount = 0;
                }
                SetTile(x, floorY, TileID.StoneSlab);
            }

            Point topLeft = new(left, top);
            if (!RuinsBuildingPlacement.TryPlacePreparedSite(SiteId, topLeft, register: false))
            {
                for (int x = left; x <= right; x++)
                    SetTile(x, floorY, profile.SnowCovered ? TileID.SnowBlock : TileID.Grass);
                return false;
            }

            ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Info(
                $"[OlympusRange] Island ruin {SiteId}: topLeft=({left},{top}), size={Width}x{Height}, floorY={floorY}.");
            return true;
        }

        private static void DecorateTempleSanctuaryIsland(TempleProfile profile)
        {
            const float PlantChance = 0.10f;
            const float SaplingChance = 0.08f;
            IslandBounds bounds = profile.Bounds;
            int ruinLeft = profile.CenterX - SpeechlessSeaRuins.TileWidth / 2;
            int ruinRight = ruinLeft + SpeechlessSeaRuins.TileWidth - 1;

            for (int x = bounds.Left + 2; x <= bounds.Right - 2; x++)
            {
                float roll = WorldGen.genRand.NextFloat();
                if (roll > (PlantChance + SaplingChance) || x >= ruinLeft - 2 && x <= ruinRight + 2)
                    continue;

                GetSanctuaryIslandColumn(profile, x, out int surfaceY, out _);
                if (Main.tile[x, surfaceY].TileType != TileID.Grass)
                    continue;

                Tile above = Main.tile[x, surfaceY - 1];
                if (above != null && (above.HasTile || above.LiquidAmount > 0))
                    continue;

                if (roll <= SaplingChance)
                {
                    ForceGrowTree(x, surfaceY, 20);
                }
                else
                {
                    WorldGen.PlaceTile(x, surfaceY - 1, TileID.Plants, true);
                }
            }

        }
    }
}
