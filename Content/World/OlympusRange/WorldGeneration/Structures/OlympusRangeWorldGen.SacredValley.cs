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
        private readonly struct SacredValleyProfile
        {
            public readonly int CenterX;
            public readonly int TopY;
            public readonly int PlainHalfWidth;
            public readonly int FillBottomY;
            public readonly IslandBounds Bounds;

            public SacredValleyProfile(int centerX, int topY, int plainHalfWidth, int fillBottomY, IslandBounds bounds)
            {
                CenterX = centerX;
                TopY = topY;
                PlainHalfWidth = plainHalfWidth;
                FillBottomY = fillBottomY;
                Bounds = bounds;
            }
        }

        private readonly struct PortalFoundationProfile
        {
            public readonly int CenterX;
            public readonly int TopY;
            public readonly int TopHalfWidth;
            public readonly int BottomHalfWidth;
            public readonly int Height;

            public int TopLeft => CenterX - TopHalfWidth;
            public int TopRight => CenterX + TopHalfWidth;
            public int BottomLeft => CenterX - BottomHalfWidth;
            public int BottomRight => CenterX + BottomHalfWidth;
            public int BottomY => TopY + Height - 1;

            public PortalFoundationProfile(
                int centerX,
                int topY,
                int topHalfWidth,
                int bottomHalfWidth,
                int height)
            {
                CenterX = centerX;
                TopY = topY;
                TopHalfWidth = topHalfWidth;
                BottomHalfWidth = bottomHalfWidth;
                Height = height;
            }
        }

        private enum SacredValleyTreeKind
        {
            Sakura,
            YellowWillow
        }

        private static int GetMainlandCentralGapHalfWidth(int coreWidth) =>
            ClampInt((int)Math.Round(coreWidth * 0.11f), 50, coreWidth / 4);

        private static int GetMainlandMountainEdgeBuffer(int coreWidth) =>
            ClampInt((int)Math.Round(coreWidth * 0.01f), 4, 13);

        private static int GetMainlandValleyHalfWidth(int coreWidth) =>
            Math.Max(40, GetMainlandCentralGapHalfWidth(coreWidth) + GetMainlandMountainEdgeBuffer(coreWidth));

        private static SacredValleyProfile ComputeSacredValleyProfile(int centerX, int baseSurfaceY, OlympusRangeSettings settings)
        {
            int plainHalfWidth = Math.Max(40, settings.CentralGapHalfWidth + settings.MountainEdgeBuffer);
            int topY = ComputeSacredSaddleY(baseSurfaceY, settings);
            int fillBottomY = ClampInt(
                baseSurfaceY + settings.MountainFillDepth,
                topY + 60,
                Main.maxTilesY - 180);

            int left = ClampInt(centerX - plainHalfWidth, 10, Main.maxTilesX - 10);
            int right = ClampInt(centerX + plainHalfWidth, 10, Main.maxTilesX - 10);
            int top = ClampInt(topY, 10, Main.maxTilesY - 10);
            IslandBounds bounds = new IslandBounds(left, right, top, top + 8);
            return new SacredValleyProfile(centerX, top, plainHalfWidth, fillBottomY, bounds);
        }

        private static void PlaceAncientDeepLightPortalInValley(SacredValleyProfile profile)
        {
            int width = AncientDeepLightPortalShared.Width;
            int height = AncientDeepLightPortalShared.Height;
            int centerX = profile.CenterX;
            PortalFoundationProfile foundation = ComputePortalFoundationProfile(profile);
            int baseY = foundation.TopY;

            int left = centerX - AncientDeepLightPortalShared.OriginX;
            int right = left + width - 1;
            int top = baseY - height;

            if (left < 10 || right > Main.maxTilesX - 10)
                return;
            if (top < 10 || baseY > Main.maxTilesY - 10)
                return;

            ClearTilesAndWallsInRect(left - 1, right + 1, top - 2, baseY - 1);

            BuildPortalFoundation(foundation);

            int placeY = baseY - 1;
            int tileType = AncientDeepLightPortalShared.BrokenTileType;
            bool placed = WorldGen.PlaceObject(centerX, placeY, tileType);
            if (!placed)
                return;

            BuildAositing(foundation);
            BuildingStudioIntegrations.Apply("Aositing",
                new(centerX - AositingHalfWidth, baseY - 42, 2 * AositingHalfWidth + 3, foundation.Height + 44),
                // The imported terrace was authored against a different saddle grade.
                preserveBlock: p => p.Y >= _context.MountainSurfaceTargets[p.X - _context.Region.StartX]);

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= baseY + 1; y++)
                {
                    WorldGen.SquareTileFrame(x, y, true);
                }
            }
        }

        private static void DecorateSacredValley(SacredValleyProfile profile)
        {
            GetPortalReservedBounds(profile, out int portalLeft, out int portalRight, out _, out _);
            int availableWidth = Math.Max(1, profile.Bounds.Right - profile.Bounds.Left - (portalRight - portalLeft));
            int treeTarget = ClampInt(availableWidth / 9, 10, 18);
            int treesPlaced = 0;
            int attempts = treeTarget * 14;

            for (int attempt = 0; attempt < attempts && treesPlaced < treeTarget; attempt++)
            {
                int x = WorldGen.genRand.Next(profile.Bounds.Left + 4, profile.Bounds.Right - 3);
                if (x >= portalLeft - 6 && x <= portalRight + 6)
                    continue;
                if (!TryFindSurfaceY(x, profile.TopY - 8, profile.TopY + 14, out int surfaceY))
                    continue;
                if (!HasTreeSpacing(x, profile.TopY - 28, profile.TopY + 4, 7))
                    continue;

                float sakuraChance = x < profile.CenterX ? 0.84f : 0.34f;
                SacredValleyTreeKind treeKind = WorldGen.genRand.NextFloat() < sakuraChance
                    ? SacredValleyTreeKind.Sakura
                    : SacredValleyTreeKind.YellowWillow;
                if (ForceGrowVanityTree(x, surfaceY, treeKind))
                    treesPlaced++;
            }

            for (int x = profile.Bounds.Left + 3; x <= profile.Bounds.Right - 3; x++)
            {
                if (x >= portalLeft && x <= portalRight)
                    continue;
                if (WorldGen.genRand.NextFloat() >= 0.16f)
                    continue;
                if (!TryFindSurfaceY(x, profile.TopY - 8, profile.TopY + 14, out int surfaceY))
                    continue;

                Tile above = Framing.GetTileSafely(x, surfaceY - 1);
                if (!above.HasTile && above.LiquidAmount == 0)
                    WorldGen.PlaceTile(x, surfaceY - 1, TileID.Plants, mute: true, forced: true);
            }
        }

        private static bool HasTreeSpacing(int x, int top, int bottom, int radius)
        {
            int left = ClampInt(x - radius, 10, Main.maxTilesX - 10);
            int right = ClampInt(x + radius, 10, Main.maxTilesX - 10);
            int scanTop = ClampInt(top, 10, Main.maxTilesY - 10);
            int scanBottom = ClampInt(bottom, 10, Main.maxTilesY - 10);
            for (int checkX = left; checkX <= right; checkX++)
            {
                for (int y = scanTop; y <= scanBottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(checkX, y);
                    if (tile.HasTile &&
                        (tile.TileType == TileID.VanityTreeSakura ||
                         tile.TileType == TileID.VanityTreeYellowWillow))
                        return false;
                }
            }

            return true;
        }

        private static bool ForceGrowVanityTree(
            int x,
            int surfaceY,
            SacredValleyTreeKind treeKind)
        {
            if (!TreeFits(x, surfaceY, 28) || !TryPrepareTreeSoil(x, surfaceY, snowTree: false))
                return false;

            int top = Math.Max(5, surfaceY - 28);
            for (int clearX = x - 2; clearX <= x + 2; clearX++)
            {
                for (int y = surfaceY - 1; y >= top; y--)
                    if (!Main.tile[clearX, y].HasTile || IsVanillaEcologyDecoration(Main.tile[clearX, y].TileType) &&
                        !TileID.Sets.IsATreeTrunk[Main.tile[clearX, y].TileType])
                        Main.tile[clearX, y].ClearTile();
            }

            WorldGen.RangeFrame(x - 3, top - 1, x + 3, surfaceY);
            return GrowVanityTree(x, surfaceY, treeKind == SacredValleyTreeKind.YellowWillow);
        }

        internal static bool GrowVanityTree(int x, int surfaceY, bool willow = false)
        {
            return WorldGen.TryGrowingTreeByType(
                willow ? TileID.VanityTreeYellowWillow : TileID.VanityTreeSakura, x, surfaceY);
        }

        private static void GetPortalReservedBounds(SacredValleyProfile profile, out int left, out int right, out int top, out int bottom)
        {
            PortalFoundationProfile foundation = ComputePortalFoundationProfile(profile);
            int topLeftY = foundation.TopY - AncientDeepLightPortalShared.OriginY;

            left = profile.CenterX - AositingHalfWidth - 2;
            right = profile.CenterX + AositingHalfWidth + 2;
            top = topLeftY - 3;
            bottom = foundation.BottomY + 2;
        }

        private static PortalFoundationProfile ComputePortalFoundationProfile(SacredValleyProfile profile)
        {
            int minimumTopHalfWidth = AncientDeepLightPortalShared.Width / 2 + 4;
            int desiredTopHalfWidth = AncientDeepLightPortalShared.Width / 2 + 7;
            int availableBottomHalfWidth = Math.Max(
                AncientDeepLightPortalShared.Width / 2 + 4,
                profile.PlainHalfWidth - 4);
            int topHalfWidth = Math.Min(
                desiredTopHalfWidth,
                Math.Max(minimumTopHalfWidth, availableBottomHalfWidth * 2 / 3));
            int bottomHalfWidth = Math.Min(
                availableBottomHalfWidth,
                topHalfWidth + 12);
            bottomHalfWidth = Math.Max(topHalfWidth, bottomHalfWidth);

            int height = PortalFoundationRiseTiles + 1;
            return new PortalFoundationProfile(
                profile.CenterX,
                profile.TopY - PortalFoundationRiseTiles,
                topHalfWidth,
                bottomHalfWidth,
                height);
        }

        private static void BuildPortalFoundation(PortalFoundationProfile foundation)
        {
            for (int depth = 0; depth < foundation.Height; depth++)
            {
                int y = foundation.TopY + depth;
                float expansionProgress = depth < 2 ? 0f : depth < 5 ? 0.5f : 1f;
                int halfWidth = (int)Math.Round(MathHelper.Lerp(
                    foundation.TopHalfWidth,
                    foundation.BottomHalfWidth,
                    expansionProgress));
                int left = foundation.CenterX - halfWidth;
                int right = foundation.CenterX + halfWidth;

                for (int x = left; x <= right; x++)
                {
                    bool coping = depth is 0 or 2 or 5;
                    SetTile(x, y, coping ? TileID.StoneSlab : TileID.GrayBrick);
                }
            }

            WorldGen.RangeFrame(
                foundation.BottomLeft - 1,
                foundation.TopY - 1,
                foundation.BottomRight + 1,
                foundation.BottomY + 1);
        }
    }
}
