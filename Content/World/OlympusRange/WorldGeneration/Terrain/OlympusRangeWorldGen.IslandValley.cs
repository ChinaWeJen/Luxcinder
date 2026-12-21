using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Terraria.ID;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    internal const int IslandValleyHalfWidth = 227;

    private static void GrowIslandValley(Site site)
    {
        var ctx = site.Terrain;
        var valley = ctx.ValleyProfile;
        GetPortalReservedBounds(valley, out int portalLeft, out int portalRight, out _, out _);
        float phase = WorldGen.genRand.NextFloat() * MathHelper.TwoPi;

        // Cluster the trees and ground cover along both sides of the courtyard.
        int nextTree = valley.Bounds.Left;
        for (int x = valley.Bounds.Left + 6; x <= valley.Bounds.Right - 6; x++)
        {
            if (x < nextTree || x >= portalLeft - 7 && x <= portalRight + 7 || NearCaveMouth(x, 15)) continue;

            int column = x - ctx.Region.StartX;
            int floor = ctx.MountainSurfaceTargets[column];
            if (!GrassyFloor(x, floor) || PatchAt(x) < -.38f) continue;

            bool willow = WorldGen.genRand.NextFloat() < (x < valley.CenterX ? .20f : .64f);
            var tree = willow ? WorldGen.GrowTreeSettings.Profiles.VanityTree_Willow
                : WorldGen.GrowTreeSettings.Profiles.VanityTree_Sakura;
            int top = floor - tree.TreeHeightMax - tree.TreeTopPaddingNeeded - 1;
            bool hasClearance = true;
            for (int dx = -2; dx <= 2; dx++)
                hasClearance &= ctx.SurfaceAirTop[column + dx] > 0 && ctx.SurfaceAirTop[column + dx] <= top;
            if (hasClearance && GrowVanityTree(x, floor, willow))
                nextTree = x + WorldGen.genRand.Next(5, 8);
        }

        for (int x = valley.Bounds.Left + 5; x <= valley.Bounds.Right - 5; x++)
        {
            if (x >= portalLeft - 2 && x <= portalRight + 2 || NearCaveMouth(x, 10)) continue;

            int floor = ctx.MountainSurfaceTargets[x - ctx.Region.StartX];
            Tile air = Main.tile[x, floor - 1];
            if (air.HasTile || air.LiquidAmount != 0 || !GrassyFloor(x, floor)) continue;

            float patch = PatchAt(x);
            float cover = MathHelper.Lerp(.24f, .88f, MathHelper.Clamp((patch + .85f) / 1.7f, 0f, 1f));
            if (WorldGen.genRand.NextFloat() >= cover) continue;

            const int DaybloomStyle = 0;
            if (patch > .22f && WorldGen.genRand.NextBool(12) && WorldGen.PlaceAlch(x, floor - 1, DaybloomStyle)) continue;

            WorldGen.PlaceTile(x, floor - 1, WorldGen.genRand.NextBool(patch > 0f ? 2 : 5)
                ? TileID.Plants2 : TileID.Plants, mute: true);
        }

        float PatchAt(int x)
        {
            int offset = x - valley.CenterX;
            return MathF.Sin(offset * .14f + phase) + .42f * MathF.Sin(offset * .05f - phase);
        }

        bool NearCaveMouth(int x, int buffer) => site.Cave is { } cave &&
            (Math.Abs(x - cave.Mouths.LeftMouth.X) <= buffer || Math.Abs(x - cave.Mouths.RightMouth.X) <= buffer);

        static bool GrassyFloor(int x, int y)
        {
            Tile tile = Main.tile[x, y];
            return tile.HasTile && tile.TileType == TileID.Grass && !tile.IsHalfBlock && tile.Slope == SlopeType.Solid;
        }
    }

    internal static bool TryGetIslandValleyCenter(out Point center)
    {
        center = default;
        return OlympusIsland.Present && TryGetSacredValleyCenter(out center);
    }

    internal static bool TryGetSacredValleyCenter(out Point center)
    {
        center = default;
        if (!LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int x, out int y)) return false;

        center = new Point(x + AncientDeepLightPortalShared.OriginX,
            y + AncientDeepLightPortalShared.Height + PortalFoundationRiseTiles);
        return true;
    }

    internal static bool IsIslandValleyMeadow(Point center, int x, int floor)
    {
        int offset = Math.Abs(x - center.X);
        return offset > AositingHalfWidth + 4 && offset <= OlympusIsland.ValleyMeadowHalfWidth && Math.Abs(floor - center.Y) <= 5;
    }

    internal static int GetSacredValleyHalfWidth(int rangeWidth) =>
        OlympusIsland.Present
            ? OlympusIsland.ValleyMeadowHalfWidth + IslandMountainEdgeBuffer
            : GetMainlandValleyHalfWidth(rangeWidth);
}
