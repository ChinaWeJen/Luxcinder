using Terraria.ID;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private readonly record struct RidgePoint(float Position, float Relief);

    // Each flank has a different ridge line. The outer flanks contain smaller
    // summits and passes, and the inner walls rise in uneven steps from the valley.
    private static readonly RidgePoint[] WestInner =
        [new(0, 0), new(.19f, .33f), new(.37f, .46f), new(.53f, .40f), new(.74f, .74f), new(1, 1)];
    private static readonly RidgePoint[] EastInner =
        [new(0, 0), new(.26f, .23f), new(.45f, .55f), new(.64f, .51f), new(.84f, .68f), new(1, 1)];
    private static readonly RidgePoint[] WestOuter =
        [new(0, 1), new(.16f, .69f), new(.30f, .52f), new(.48f, .72f), new(.61f, .33f), new(.78f, .45f), new(.88f, .18f), new(1, 0)];
    private static readonly RidgePoint[] EastOuter =
        [new(0, 1), new(.14f, .62f), new(.31f, .85f), new(.46f, .39f), new(.61f, .57f), new(.76f, .24f), new(.87f, .32f), new(1, 0)];

    private static int IslandSummitRise(bool west) => west ? 98 : 85;

    private static void PlanIslandRidge(OlympusRangeRegion region, int[] ground, int[] targets,
        int valleyX, int peakX, int toeX, int peakY, int saddleY, int seed, bool west)
    {
        int direction = west ? -1 : 1;
        RidgePoint[] inner = west ? WestInner : EastInner;
        RidgePoint[] outer = west ? WestOuter : EastOuter;
        int summitRise = IslandSummitRise(west);
        float innerCrestWidth = (west ? 132f : 116f) * OlympusIsland.MountainFlankWidthScale;
        float outerCrestWidth = (west ? 106f : 88f) * OlympusIsland.MountainFlankWidthScale;
        int previous = saddleY;
        for (int x = valleyX; x != toeX + direction; x += direction)
        {
            int index = x - region.StartX;
            bool outside = (x - peakX) * direction > 0;
            float t = outside
                ? (x - peakX) / (float)(toeX - peakX)
                : (x - valleyX) / (float)(peakX - valleyX);
            float relief = RidgeRelief(outside ? outer : inner, t);
            float baseY = outside ? MathHelper.Lerp(saddleY + 26, ground[index], SmoothStep(t)) : saddleY;
            float taper = MathF.Sin(t * MathHelper.Pi);
            float warpedX = x + 25f * (Fbm1D(seed + 17, x, 2, 2f, .5f, 1f / 155f) - .5f);
            float ridges = RidgedFbm1D(seed, warpedX, 4, 2f, .55f, 1f / 124f) - .45f;
            float gullies = Fbm1D(seed + 31, x, 3, 2f, .48f, 1f / 38f) - .5f;
            float detail = Fbm1D(seed + 59, x, 2, 2f, .5f, 1f / 9f) - .5f;
            float exposure = .38f + .62f * relief;
            float erosion = (ridges * 65f + gullies * 21f + detail * 5f) * taper * exposure;
            // Taper the crest into the shoulder while keeping a pointed crown at the ridge apex.
            float crestDistance = Math.Abs(x - peakX) / (outside ? outerCrestWidth : innerCrestWidth);
            float crest = summitRise * MathF.Pow(Math.Max(0f, 1f - crestDistance), 1.7f);
            float scree = (RidgedFbm1D(seed + 89, x, 2, 2f, .45f, 1f / 39f) - .4f) * 14f * taper * relief;
            int target = (int)MathF.Round(MathHelper.Lerp(baseY, peakY, relief) - erosion - crest - scree);
            target = Math.Clamp(target, previous - 5, previous + 5);
            targets[index] = previous = Math.Clamp(target, peakY - summitRise, ground[index]);
        }
    }

    private static float RidgeRelief(RidgePoint[] profile, float position)
    {
        for (int i = 1; i < profile.Length; i++)
        {
            RidgePoint to = profile[i];
            if (position > to.Position) continue;
            RidgePoint from = profile[i - 1];
            float t = (position - from.Position) / (to.Position - from.Position);
            return MathHelper.SmoothStep(from.Relief, to.Relief, t);
        }
        return profile[^1].Relief;
    }

    private static ushort IslandRidgeTile(OlympusRangeContext ctx, int index, int y)
    {
        int x = ctx.Region.StartX + index;
        int surface = ctx.MountainSurfaceTargets[index];
        int depth = y - surface;
        int grade = Math.Abs(ctx.MountainSurfaceTargets[Math.Min(ctx.Region.Width - 1, index + 2)] -
            ctx.MountainSurfaceTargets[Math.Max(0, index - 2)]);
        float elevation = GetMountainHeightT(surface, ctx.BaseSurfaceY, ctx.Settings);
        float snowLine = .63f + .06f * MathF.Sin(x * .017f) + .035f * MathF.Sin(x * .061f);
        int drift = (int)MathHelper.Lerp(2f, 27f, SmoothStep((elevation - snowLine) / .27f)) - grade / 2;
        if (elevation > snowLine && depth < drift) return TileID.SnowBlock;
        if (elevation > snowLine + .09f && depth < drift + 5 && MathF.Sin(x * .095f + surface * .14f) > .26f)
            return TileID.IceBlock;

        int soil = Math.Max(0, (int)(10f * (1f - elevation) + 3f * MathF.Sin(x * .043f)) - grade / 2);
        if (depth < soil && elevation < snowLine)
            return depth == 0 ? TileID.Grass : TileID.Dirt;
        if (depth == 0) return TileID.Stone;
        float bedding = y + .12f * x + 17f * MathF.Sin(x * .0045f) + 4f * MathF.Sin(x * .024f);
        float seams = MathF.Sin(bedding * .24f) + .37f * MathF.Sin(bedding * .12f + x * .019f);
        return seams > 1.15f ? TileID.Granite : seams < -1.27f ? TileID.Marble : TileID.Stone;
    }
}
