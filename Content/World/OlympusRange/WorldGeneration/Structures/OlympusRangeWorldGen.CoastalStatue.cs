using Luxcinder.Content.Tiles.Building.StoryRuins;
using Terraria.ID;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private const int StatueApron = 3;
    private const int StatueApproach = 5;
    private const int StatueTerraceWidth = FateEntrustedStatue.TileWidth + 2 * StatueApron;

    private sealed record CoastalStatueSite(Point TopLeft, int[] Ground, Column[] Footprint)
    {
        internal int Floor => TopLeft.Y + FateEntrustedStatue.TileHeight;
    }

    private static CoastalStatueSite PlanCoastalStatue(PlacementSurvey survey)
    {
        int shore = OlympusIsland.EastCoastX;
        const int Width = StatueTerraceWidth + 2 * StatueApproach;
        for (int center = shore - Width / 2 - 1; center >= shore - 95; center--)
        {
            int left = center - Width / 2;
            int[] ground = survey.Ground[left..(left + Width)];
            if (ground.Contains(0) || ground.Max() >= OlympusIsland.CoastalSeaLevel)
                continue;

            var terrace = ground.Skip(StatueApproach).Take(StatueTerraceWidth);
            int floor = terrace.Min();
            if (terrace.Max() - floor > 8)
                continue;

            Point topLeft = new(left + StatueApproach + StatueApron, floor - FateEntrustedStatue.TileHeight);
            var footprint = new Column[Width];
            for (int i = 0; i < Width; i++)
                footprint[i] = new(left + i, Math.Min(topLeft.Y - 3, ground[i] - 2), ground[i] + 2);
            if (!Fits(footprint, survey, out _) ||
                footprint.Any(c => !GenVars.structures.CanPlace(c.Area, survey.ValidTiles)))
                continue;

            return new(topLeft, ground, footprint);
        }

        return null;
    }

    private static bool BuildCoastalStatue(CoastalStatueSite site)
    {
        for (int i = 0; i < site.Ground.Length; i++)
        {
            int x = site.Footprint[i].X;
            int ground = site.Ground[i];
            int edgeDistance = Math.Min(i, site.Ground.Length - 1 - i);
            if (edgeDistance == 0)
                continue;

            bool terrace = edgeDistance >= StatueApproach;
            int surface = terrace ? site.Floor : LerpInt(ground, site.Floor, edgeDistance / (float)StatueApproach);
            for (int y = surface; y <= ground; y++)
                SetTile(x, y, terrace && y == surface ? TileID.StoneSlab : TileID.Stone);
        }

        return RuinsBuildingPlacement.TryPlacePreparedSite(RuinsSiteId.FateEntrustedStatue, site.TopLeft, register: false);
    }
}
