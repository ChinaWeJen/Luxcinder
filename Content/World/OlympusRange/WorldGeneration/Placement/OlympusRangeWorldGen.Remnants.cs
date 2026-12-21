using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    // Remnants 2.x sows this harvestable 1x2 plant on ordinary forest grass.
    // Keep both original frames (including the harvested/ripe variant). Its other content stays protected.
    private sealed record ForestPlant(Point Foot, ushort Type, short TopFrame, short BottomFrame);

    private static List<ForestPlant> PlanForestPlants(PlacementSurvey survey, OlympusRangeContext ctx, Column[] footprint)
    {
        var result = new List<ForestPlant>();
        foreach (var foot in survey.ForestPlants)
        {
            int i = foot.X - ctx.Region.StartX;
            if ((uint)i >= ctx.Region.Width) continue;
            var span = Array.Find(footprint, c => c.X == foot.X && c.Top <= foot.Y && c.Bottom >= foot.Y - 1);
            if (span == default) continue;
            Tile top = Main.tile[foot.X, foot.Y - 1], bottom = Main.tile[foot.X, foot.Y];
            if (span.Top > foot.Y - 1 || span.Bottom < foot.Y || !top.HasTile || !bottom.HasTile ||
                top.TileType != survey.ForestPlantType || bottom.TileType != top.TileType || top.TileFrameY != 0 || bottom.TileFrameY != 16 ||
                ctx.NativeToe[i] || Borrowed(ctx, i) || foot.Y + 1 != ctx.SurfaceCache[i]) return null;
            result.Add(new(foot, top.TileType, top.TileFrameX, bottom.TileFrameX));
        }
        return result;
    }

    private static bool TransplantForestPlants(Site site)
    {
        var ctx = site.Terrain;
        foreach (var plant in site.Plants)
        {
            bool placed = false;
            for (int distance = 0; distance <= 96 && !placed; distance++)
                for (int dir = -1; dir <= 1 && !placed; dir += 2)
                {
                    int x = plant.Foot.X + dir * distance, i = x - ctx.Region.StartX;
                    if ((uint)i >= ctx.Region.Width || Borrowed(ctx, i) || ctx.NativeToe[i] ||
                        Math.Abs(x - ctx.Region.CenterX) <= ctx.ValleyProfile.PlainHalfWidth + 15) continue;
                    int floor = ctx.MountainSurfaceTargets[i];
                    if (IsInSpaceLayer(floor) || ctx.SurfaceAirTop[i] > floor - 2 ||
                        Main.tile[x, floor].TileType is not (TileID.Grass or TileID.JungleGrass) ||
                        Main.tile[x, floor - 1].HasTile || Main.tile[x, floor - 2].HasTile) continue;
                    for (int layer = 0; layer < 2; layer++)
                    {
                        Tile t = Main.tile[x, floor - 2 + layer];
                        t.HasTile = true;
                        t.TileType = plant.Type;
                        t.TileFrameX = layer == 0 ? plant.TopFrame : plant.BottomFrame;
                        t.TileFrameY = (short)(layer * 16);
                    }
                    placed = true;
                }
            if (!placed) return false;
        }
        return true;
    }
}
