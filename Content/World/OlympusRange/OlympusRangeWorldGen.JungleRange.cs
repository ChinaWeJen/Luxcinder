using Terraria;
using Terraria.ID;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private static bool IsLargeOlympusWorld => Main.maxTilesX >= 8400;

    private static IEnumerable<Band> JungleSpans(PlacementSurvey survey)
    {
        const int MaxClearingWidth = 110;
        const int MinRangeWidth = 440;
        var spans = new List<Band>();
        foreach (Band band in survey.Bands)
        {
            if (band.Kind != Habitat.Jungle) continue;

            if (spans.Count > 0 && band.First - spans[^1].Last - 1 <= MaxClearingWidth &&
                !survey.Bands.Any(other => other.Kind != Habitat.Jungle &&
                    other.First > spans[^1].Last && other.Last < band.First))
                spans[^1] = spans[^1] with { Last = band.Last };
            else
                spans.Add(band);
        }

        return spans.Where(span => span.Width >= MinRangeWidth &&
                (span.Last < Main.spawnTileX - 64 || span.First > Main.spawnTileX + 64))
            .OrderBy(span => Math.Max(0, Math.Max(span.First - GenVars.jungleOriginX, GenVars.jungleOriginX - span.Last)))
            .ThenByDescending(span => span.Width);
    }

    private static bool InSacredValley(OlympusRangeContext ctx, int x) =>
        x >= ctx.ValleyProfile.Bounds.Left && x <= ctx.ValleyProfile.Bounds.Right;

    private static bool TryKeepJungleRidge(OlympusRangeContext ctx, PlacementSurvey survey, int i)
    {
        const int NativeHeadroom = 18;
        int x = ctx.Region.StartX + i, surface = ctx.MountainSurfaceTargets[i];
        if (ctx.FoundationCeilings == null || InSacredValley(ctx, x) ||
            ctx.SurfaceCache[i] - surface < 2 * NativeHeadroom)
            return false;

        int bottom = SurfaceBottom(ctx, i);
        if (bottom - surface < NativeHeadroom) return false;
        if (survey.Clear(x, surface - 3, bottom, out Point hit)) return true;
        // Leave headroom above native objects. The new rock stops before the
        // protected cell and the resulting column still goes through validation.
        if (hit.Y - surface < 2 * NativeHeadroom) return false;
        ctx.FoundationCeilings[i] = hit.Y - NativeHeadroom;
        return true;
    }

    private static void FitJunglePasses(OlympusRangeContext ctx, PlacementSurvey survey)
    {
        // Trim isolated high steps into landings without raising the checked slope
        // into an overhang or changing a protected native column.
        const int Step = 5;
        int[] targets = ctx.MountainSurfaceTargets;
        for (int i = 0; i < targets.Length; i++)
            RetainNativeGround(i);

        // A roof that becomes too thin can expose another native landing during
        // the first pass. Blend back toward those landings from both directions.
        Smooth(1);
        Smooth(-1);
        Smooth(1);
        Smooth(-1);

        void RetainNativeGround(int i)
        {
            int x = ctx.Region.StartX + i;
            if (InSacredValley(ctx, x)) return;

            int y = targets[i], ground = ctx.SurfaceCache[i], bottom = SurfaceBottom(ctx, i);
            if (!ctx.NativeToe[i] && y <= bottom && y < ground &&
                (y < ground - 2 || !survey.NativeLandings[x] && survey.Clear(x, y - 3, bottom, out _)))
                return;

            ctx.NativeToe[i] = true;
            targets[i] = ground;
        }

        void Smooth(int direction)
        {
            for (int i = direction > 0 ? 1 : targets.Length - 2; i > 0 && i < targets.Length - 1; i += direction)
            {
                int x = ctx.Region.StartX + i;
                if (ctx.NativeToe[i] || InSacredValley(ctx, x) ||
                    Math.Abs(x - ctx.LeftPeak) <= 2 || Math.Abs(x - ctx.RightPeak) <= 2)
                    continue;

                targets[i] = Math.Min(ctx.SurfaceCache[i], Math.Max(targets[i], targets[i - direction] - Step));
                RetainNativeGround(i);
            }
        }
    }

    private static Column[] PlanJungleTrail(OlympusRangeContext ctx, PlacementSurvey survey)
    {
        var ropes = new List<Column>();
        int[] floors = Enumerable.Range(0, ctx.Region.Width).Select(ProjectedFloor).ToArray();
        for (int i = 1; i < ctx.Region.Width - 2; i++)
        {
            int left = floors[i], right = floors[i + 1];
            if (Math.Abs(left - right) <= 6) continue;

            int step = left < right ? 1 : -1;
            int down = left < right ? i + 1 : i;
            int top = Math.Min(left, right) - 2;
            for (int offset = 0; offset <= 2; offset++)
            {
                int index = down + step * offset;
                if (index < 1 || index >= ctx.Region.Width - 1) break;

                int x = ctx.Region.StartX + index;
                int bottom = floors[index] - 1;
                if (bottom < top + 5 || Math.Abs(x - ctx.Region.CenterX) < 52 ||
                    ropes.Any(rope => Math.Abs(rope.X - x) <= 2 && rope.Top <= bottom && rope.Bottom >= top))
                    continue;

                if (!survey.Clear(x, top, bottom, out _) || !HasClimbingRoom(index, top, bottom)) continue;
                ropes.Add(new(x, top, bottom));
                break;
            }
        }
        return ropes.ToArray();

        int ProjectedFloor(int i)
        {
            int ground = ctx.NativeToe[i] ? ctx.SurfaceCache[i] : ctx.MountainSurfaceTargets[i];
            int top = Math.Max(8, ground - 84);
            int bottom = ctx.NativeToe[i] ? ground : Math.Min(ground, ctx.SurfaceAirTop[i]);
            int x = ctx.Region.StartX + i;
            for (int y = top; y < bottom; y++)
            {
                if (!WorldGen.SolidTile(x, y)) continue;
                ushort type = Main.tile[x, y].TileType;
                if (type is not (TileID.Cloud or TileID.RainCloud or TileID.SnowCloud or TileID.Sunplate))
                    return y;
            }
            return ground;
        }

        bool HasClimbingRoom(int i, int top, int bottom)
        {
            for (int y = top; y <= bottom; y++)
                if (!Open(i, y) || (!Open(i - 1, y) && !Open(i + 1, y)))
                    return false;
            return true;
        }

        bool Open(int i, int y)
        {
            if (!ctx.NativeToe[i] && y >= ctx.MountainSurfaceTargets[i]) return false;
            if (!ctx.NativeToe[i] && y >= ctx.SurfaceAirTop[i]) return true;
            int x = ctx.Region.StartX + i;
            return !WorldGen.SolidTile(x, y) && Main.tile[x, y].LiquidAmount == 0;
        }
    }

    private static ushort JungleRangeTile(OlympusRangeContext ctx, int i, int y)
    {
        int x = ctx.Region.StartX + i;
        int surface = ctx.MountainSurfaceTargets[i];
        int depth = y - surface;
        int relief = Math.Max(30, ctx.BaseSurfaceY - ctx.Settings.PeakTargetY);
        float snowLine = 0.50f + 0.034f * MathF.Sin(x * 0.026f) + 0.016f * MathF.Sin(x * 0.084f);
        float elevation = (ctx.BaseSurfaceY - surface) / (float)relief;
        if (elevation < snowLine)
        {
            if (depth == 0) return TileID.JungleGrass;
            int soil = 10 + (int)(3f * MathF.Sin(x * 0.12f));
            if (depth <= soil) return TileID.Mud;
            return SelectMountainBodyTile(x, y, surface, false, ctx.Settings);
        }

        float seam = MathF.Sin(x * 0.13f + surface * 0.053f) + 0.48f * MathF.Sin(x * 0.31f);
        int grade = Math.Abs(ctx.MountainSurfaceTargets[Math.Min(i + 1, ctx.Region.Width - 1)] -
            ctx.MountainSurfaceTargets[Math.Max(0, i - 1)]);
        float snowBelt = SmoothStep((elevation - snowLine) / .14f);
        int snowDepth = Math.Clamp((int)(19f + 27f * snowBelt + seam * 9f - grade), 4, 56);
        if (grade >= 8 && seam < -0.2f && depth <= 3) return TileID.Stone;
        if (depth <= snowDepth) return TileID.SnowBlock;
        if (depth <= snowDepth + 8 && seam > 0f) return TileID.IceBlock;
        return SelectMountainBodyTile(x, y, surface, false, ctx.Settings);
    }
}
