using Terraria.ID;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private readonly record struct RidgePoint(float Position, float Relief);

    // Each flank has a different ridge line. The outer flanks contain smaller
    // summits and passes, and the inner walls rise in uneven steps from the valley.
    private static readonly RidgePoint[] WestInner =
        [new(0, 0), new(.18f, .31f), new(.39f, .48f), new(.55f, .45f), new(.76f, .76f), new(1, 1)];
    private static readonly RidgePoint[] EastInner =
        [new(0, 0), new(.20f, .28f), new(.43f, .55f), new(.61f, .52f), new(.81f, .79f), new(1, 1)];
    private static readonly RidgePoint[] WestOuter =
        [new(0, 1), new(.16f, .84f), new(.33f, .56f), new(.47f, .67f), new(.64f, .38f), new(.78f, .27f), new(.88f, .18f), new(1, 0)];
    private static readonly RidgePoint[] EastOuter =
        [new(0, 1), new(.13f, .79f), new(.31f, .82f), new(.47f, .46f), new(.59f, .58f), new(.76f, .24f), new(.87f, .32f), new(1, 0)];

    private static int IslandSummitRise(bool west) => west ? 205 : 202;

    private static OlympusMinorRuins.Site[] PlanIslandRidgeRuins(OlympusRangeContext ctx, PlacementSurvey survey, int seed)
    {
        List<OlympusMinorRuins.Site> ruins = [];
        int westShoulder = LerpInt(ctx.LeftPeak, ctx.Region.StartX, .37f);
        int eastShoulder = LerpInt(ctx.RightPeak, ctx.Region.EndX, .29f);
        Place(OlympusMinorRuins.Kind.RopeShelter, westShoulder, 145, shoulder: 9, maxGrading: 16, minimumElevation: .42f);
        if (!Place(OlympusMinorRuins.Kind.SnowSurvey, eastShoulder, 175, shoulder: 15, maxGrading: 21, minimumElevation: .62f))
            Place(OlympusMinorRuins.Kind.SnowSurvey, eastShoulder, 270, shoulder: 15, maxGrading: 26, minimumElevation: .54f);
        return ruins.ToArray();

        bool Place(OlympusMinorRuins.Kind kind, int centerX, int radius, int shoulder, int maxGrading, float minimumElevation)
        {
            var (width, height) = OlympusMinorRuins.Size(kind);
            int left = Math.Max(centerX - radius, ctx.Region.StartX + width / 2 + shoulder);
            int right = Math.Min(centerX + radius, ctx.Region.EndX - width / 2 - shoulder - 1);
            int target = centerX + (seed & 15) - 7;
            if (left > right) return false;
            var candidates = Enumerable.Range(left, right - left + 1)
                .Where(x => !ctx.NativeToe[x - ctx.Region.StartX])
                .OrderBy(x => Math.Abs(x - target) + Math.Abs(Surface(x - width / 2) - Surface(x + width / 2)) * 4);
            foreach (int center in candidates)
            {
                int floor = Surface(center);
                if (GetMountainHeightT(floor, ctx.BaseSurfaceY, ctx.Settings) < minimumElevation) continue;
                int start = center - width / 2;
                int end = start + width - 1;
                var grading = new List<(int X, int Y)>();
                for (int x = start - shoulder; x <= end + shoulder; x++)
                {
                    float blend = 1f - Math.Max(0, Math.Max(start - x, x - end)) / (float)shoulder;
                    int graded = (int)MathF.Round(MathHelper.Lerp(Surface(x), floor, blend));
                    if (ctx.NativeToe[x - ctx.Region.StartX] || InSacredValley(ctx, x) || Math.Abs(graded - Surface(x)) > maxGrading ||
                        !survey.Clear(x, Math.Min(graded, Surface(x)) - 4, Math.Max(graded, Surface(x)), out _)) break;
                    grading.Add((x, graded));
                }
                if (grading.Count != width + shoulder * 2) continue;
                var site = new OlympusMinorRuins.Site(kind, new(start, floor), Enumerable.Repeat(floor, width).ToArray(), height,
                    kind == OlympusMinorRuins.Kind.RopeShelter);
                if (!Fits(RuinColumns(site), survey, out _) || !GenVars.structures.CanPlace(site.Bounds)) continue;
                foreach (var (x, y) in grading) ctx.MountainSurfaceTargets[x - ctx.Region.StartX] = y;
                ruins.Add(site);
                return true;
            }
            return false;
        }

        int Surface(int x) => ctx.MountainSurfaceTargets[x - ctx.Region.StartX];
    }

    private static IEnumerable<Column> RuinColumns(OlympusMinorRuins.Site site)
    {
        var bounds = site.Bounds;
        for (int x = bounds.Left; x < bounds.Right; x++) yield return new(x, bounds.Top, bounds.Bottom - 1);
    }

    private static Column[] PlanIslandRidgeRopes(OlympusRangeContext ctx, PlacementSurvey survey)
    {
        var shelter = ctx.MinorRuins.FirstOrDefault(site => site.Type == OlympusMinorRuins.Kind.RopeShelter);
        if (shelter is null) return [];

        List<Column> ropes = [];
        for (int x = shelter.Bounds.Left - 18; x <= shelter.Bounds.Right + 18; x++)
        {
            if (x >= shelter.Bounds.Left - 3 && x < shelter.Bounds.Right + 3) continue;
            int ix = x - ctx.Region.StartX;
            int floor = ctx.MountainSurfaceTargets[ix];
            int ledge = ctx.MountainSurfaceTargets[ix + 2];
            if (floor - ledge is < 5 or > 12) continue;
            var rope = new Column(x, ledge - 1, floor - 1);
            if (!survey.Clear(x, rope.Top, rope.Bottom, out _)) continue;
            ropes.Add(rope);
            x += 8;
        }
        return ropes.ToArray();
    }

    private static void PlanIslandRidge(OlympusRangeRegion region, int[] ground, int[] targets,
        int valleyX, int peakX, int toeX, int peakY, int saddleY, int seed, bool west)
    {
        int direction = west ? -1 : 1;
        RidgePoint[] inner = west ? WestInner : EastInner;
        RidgePoint[] outer = west ? WestOuter : EastOuter;
        int summitRise = IslandSummitRise(west);
        float innerCrestWidth = west ? 226f : 211f;
        float outerCrestWidth = west ? 191f : 187f;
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

    private static ushort IslandRidgeTile(OlympusRangeContext ctx, int index, int y, int grade, float elevation)
    {
        int x = ctx.Region.StartX + index;
        int surface = ctx.MountainSurfaceTargets[index];
        int depth = y - surface;
        int soil = Math.Max(0, (int)(10f * (1f - elevation) + 3f * MathF.Sin(x * .043f)) - grade / 2);
        if (depth < soil)
            return depth == 0 ? TileID.Grass : TileID.Dirt;
        if (depth == 0) return TileID.Stone;
        float bedding = y + .12f * x + 17f * MathF.Sin(x * .0045f) + 4f * MathF.Sin(x * .024f);
        float seams = MathF.Sin(bedding * .24f) + .37f * MathF.Sin(bedding * .12f + x * .019f);
        return seams > 1.15f ? TileID.Granite : seams < -1.27f ? TileID.Marble : TileID.Stone;
    }
}
