using Luxcinder.Configs;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Luxcinder.Content.World.FangCrimson;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private static bool FindClearSummits(OlympusRangeContext ctx, PlacementSurvey survey)
    {
        var valley = ctx.ValleyProfile;
        int margin = Math.Max(22, ctx.Region.Width / 24);
        const int Headroom = 3;
        int peakY = Math.Min(ctx.Settings.PeakTargetY, ctx.BaseSurfaceY - 30);
        int rightY = peakY + (int)Math.Round((ctx.BaseSurfaceY - peakY) * (1f - ctx.Settings.RightPeakHeightFactor));
        if (ctx.Settings.IslandRange)
        {
            peakY -= IslandSummitRise(west: true);
            rightY -= IslandSummitRise(west: false);
        }
        bool jungle = ctx.Settings.JungleRange;
        ctx.LeftPeak = Nearest(ctx.LeftPeak, ctx.Region.StartX + margin, valley.Bounds.Left - margin, peakY,
            jungle ? 18 : 0, out int leftSummit);
        ctx.RightPeak = Nearest(ctx.RightPeak, valley.Bounds.Right + margin, ctx.Region.EndX - margin, rightY,
            jungle ? Math.Min(92, valley.TopY - rightY - 28) : 0, out int rightSummit);
        if (jungle)
        {
            ctx.LeftSummitY = leftSummit;
            ctx.RightSummitY = rightSummit;
        }
        return ctx.LeftPeak >= 0 && ctx.RightPeak >= 0;

        int Nearest(int preferred, int start, int end, int height, int lowerLimit, out int summit)
        {
            int closest = -1, bestScore = int.MaxValue;
            summit = height;
            for (int x = start; x <= end; x++)
            {
                int clearanceY = survey.MinimumSlopeY[x] + Headroom;
                if (jungle)
                    for (int dx = -2; dx <= 2; dx++)
                        clearanceY = Math.Max(clearanceY, survey.MinimumSlopeY[x + dx] + Headroom);
                int drop = Math.Max(0, clearanceY - height);
                int score = Math.Abs(x - preferred) + drop * 3;
                if (drop > lowerLimit || score >= bestScore) continue;
                closest = x;
                summit = height + drop;
                bestScore = score;
            }
            return closest;
        }
    }

    private static bool FitMountainSlopes(OlympusRangeContext ctx, PlacementSurvey survey)
    {
        const int Crown = 2;
        const int MaxSaddleDip = 24;
        int west = ctx.LeftPeak - Crown, east = ctx.RightPeak + Crown;
        for (int x = west; x <= east; x++)
        {
            int i = x - ctx.Region.StartX;
            int target = ctx.MountainSurfaceTargets[i];
            int minimum = Math.Min(ctx.SurfaceCache[i], survey.MinimumSlopeY[x]);
            if (!survey.NativeLandings[x] && target >= minimum) continue;
            if (TryKeepJungleRidge(ctx, survey, i)) continue;
            if (!ctx.Settings.JungleRange && (x <= ctx.LeftPeak + Crown || x >= ctx.RightPeak - Crown)) return false;
            if ((x == ctx.LeftPeak || x == ctx.RightPeak) && survey.NativeLandings[x]) return false;
            // Keep the courtyard and both cave mouths at their designed height. Their actual
            // air and foundations are checked in SurfaceFootprint, including the gap to the island.
            if (x >= ctx.ValleyProfile.Bounds.Left - 3 && x <= ctx.ValleyProfile.Bounds.Right + 3) continue;
            // Leave occupied landings intact. The jungle profile can ease lower
            // landings into its longer inner slopes before checking the footprint.
            if (!ctx.Settings.JungleRange && minimum > ctx.ValleyProfile.TopY + MaxSaddleDip) return false;
            ctx.MountainSurfaceTargets[i] = minimum;
            if (minimum == ctx.SurfaceCache[i]) ctx.NativeToe[i] = true;
        }
        FitFlank(west - 1, ctx.Region.StartX, -1);
        FitFlank(east + 1, ctx.Region.EndX, 1);
        return true;

        void FitFlank(int start, int rim, int step)
        {
            int? landing = null;
            for (int x = start; x != rim + step; x += step)
            {
                int i = x - ctx.Region.StartX, ground = ctx.SurfaceCache[i], target = ctx.MountainSurfaceTargets[i];
                if (TryKeepJungleRidge(ctx, survey, i)) continue;
                int fitted = Math.Min(ground, Math.Max(target, survey.MinimumSlopeY[x]));
                if (survey.NativeLandings[x]) landing = x;
                // Once the hillside meets an occupied landing, continue outward as a
                // low foothill so a surface chest or tree is still approachable from the plains.
                if (!ctx.Settings.JungleRange && landing is int anchor)
                    fitted = Math.Max(fitted, ground - Math.Min(12, Math.Abs(x - anchor) / 3));
                if (fitted <= target && !survey.NativeLandings[x]) continue;
                if (fitted >= ground - 2)
                {
                    ctx.NativeToe[i] = true;
                    fitted = ground;
                }
                ctx.MountainSurfaceTargets[i] = fitted;
            }
        }
    }

    private static IEnumerable<CaveChoice> CaveLayouts(bool fitTerrain, bool compact)
    {
        // Try the west branch by itself before shifting or shortening the whole cave.
        if (!compact)
            foreach (int extension in WestCaveExtensions)
                yield return new(0, 0, false, false, extension);

        yield return default;
        if (fitTerrain)
        {
            yield return new(0, 0, true, false);
            yield return new(0, 0, false, true);
            yield return new(0, 0, true, true);
            yield return new(0, 24, false, false);
            yield return new(0, 24, true, true);
            foreach (int horizontal in FittedCaveOffsets.Skip(1))
                yield return new(horizontal, 0, true, false);
        }

        foreach (int depth in CaveOffsets.Skip(1))
            yield return new(0, depth, false, false);
    }

    private static void PlanSaddleAndToes(OlympusRangeContext ctx, PlacementSurvey survey)
    {
        var valley = ctx.ValleyProfile;
        int flat = ComputePortalFoundationProfile(valley).BottomRight - valley.CenterX;
        for (int i = 0; i < ctx.Region.Width; i++)
        {
            int x = ctx.Region.StartX + i, target = ctx.MountainSurfaceTargets[i];
            if (x >= valley.Bounds.Left && x <= valley.Bounds.Right)
            {
                float t = MathHelper.Clamp((Math.Abs(x - valley.CenterX) - flat) / (float)Math.Max(1, valley.PlainHalfWidth - flat), 0f, 1f);
                target = valley.TopY - (int)MathF.Round(MathF.Sin(t * MathHelper.Pi) * (x < valley.CenterX ? 3.8f : 2.5f));
            }
            if (Borrowed(ctx, i))
            {
                int tier = survey.Bands.First(b => x >= b.First && x <= b.Last).Tier;
                target = ctx.SurfaceCache[i] - survey.ToeRiseAt(x, Math.Min(i, ctx.Region.Width - 1 - i), tier);
            }
            // Reuse the original ground where the outermost slope already matches it within two tiles.
            if (Math.Min(i, ctx.Region.Width - i - 1) <= ctx.Region.Width / 12 && Math.Abs(target - ctx.SurfaceCache[i]) <= 2)
            {
                ctx.NativeToe[i] = true;
                target = ctx.SurfaceCache[i];
            }
            ctx.MountainSurfaceTargets[i] = Math.Min(ctx.SurfaceCache[i], Math.Max(12, target));
        }
        int leftApproach = valley.Bounds.Left - ctx.Region.StartX;
        int rightApproach = valley.Bounds.Right - ctx.Region.StartX;
        for (int n = 1; n <= 8; n++)
        {
            float blend = SmoothStep(n / 9f);
            ctx.MountainSurfaceTargets[leftApproach - n] = LerpInt(ctx.MountainSurfaceTargets[leftApproach],
                ctx.MountainSurfaceTargets[leftApproach - n], blend);
            ctx.MountainSurfaceTargets[rightApproach + n] = LerpInt(ctx.MountainSurfaceTargets[rightApproach],
                ctx.MountainSurfaceTargets[rightApproach + n], blend);
        }
        for (int i = ctx.LeftToe; ctx.LeftToe > 0 && i < ctx.Region.Width / 4; i++)
            if (!ctx.NativeToe[i]) ctx.MountainSurfaceTargets[i] = Math.Max(ctx.MountainSurfaceTargets[i], ctx.MountainSurfaceTargets[i - 1] - 5);
        for (int i = ctx.Region.Width - 1 - ctx.RightToe; ctx.RightToe > 0 && i > ctx.Region.Width * 3 / 4; i--)
            if (!ctx.NativeToe[i]) ctx.MountainSurfaceTargets[i] = Math.Max(ctx.MountainSurfaceTargets[i], ctx.MountainSurfaceTargets[i + 1] - 5);
    }

    private static bool Borrowed(OlympusRangeContext ctx, int i) => i < ctx.LeftToe || i >= ctx.Region.Width - ctx.RightToe;
    private static int SurfaceBottom(OlympusRangeContext ctx, int i)
    {
        int bottom = ctx.SurfaceCache[i] + (Borrowed(ctx, i) ? -1 : 2);
        int x = ctx.Region.StartX + i;
        return ctx.FoundationCeilings == null || InSacredValley(ctx, x) ? bottom : Math.Min(bottom, ctx.FoundationCeilings[i]);
    }

    private static IEnumerable<Column> SurfaceFootprint(OlympusRangeContext ctx, PlacementSurvey survey, bool fitTerrain)
    {
        for (int i = 0; i < ctx.Region.Width; i++)
        {
            int x = ctx.Region.StartX + i;
            int target = ctx.MountainSurfaceTargets[i];
            bool toe = Borrowed(ctx, i);
            if (ctx.NativeToe[i])
            {
                // An untouched, unoccupied forest sod inside the range can join the transition at ground level.
                // A tree, cave lip or reserved cell simply keeps its original surface.
                if (!ctx.Settings.JungleRange && !toe && !survey.RetainToe(x) && (!fitTerrain || !survey.NativeLandings[x]) &&
                    Main.tile[x, target].TileType is TileID.Grass or TileID.Dirt &&
                    !Main.tile[x, target - 1].HasTile && WorldGen.SolidTile(x, target + 1) &&
                    survey.Clear(x, target - 1, target + 1, out _))
                {
                    ctx.NativeGrass[i] = true;
                    yield return new(x, target, target);
                }
                continue;
            }
            if (toe && target >= ctx.SurfaceCache[i]) continue;
            int required = toe ? 0 : 3;
            if (Math.Abs(x - ctx.ValleyProfile.CenterX) <= AncientDeepLightPortalShared.Width / 2 + 4) required = 36;
            if (Math.Abs(Math.Abs(x - ctx.ValleyProfile.CenterX) - (ctx.ValleyProfile.PlainHalfWidth - 4)) <= 13) required = 17;
            int courtOffset = x - ctx.ValleyProfile.CenterX;
            if (Math.Abs(courtOffset) <= AositingHalfWidth + 1)
            {
                int courtFloor = ctx.ValleyProfile.TopY - PortalFoundationRiseTiles;
                required = Math.Max(required, target - courtFloor + AositingClearance(courtOffset));
            }
            ctx.SurfaceAirTop[i] = toe ? target : Math.Min(target - required, survey.AvailableTop(x, target));
            yield return new(x, ctx.SurfaceAirTop[i], SurfaceBottom(ctx, i));
        }
        var temple = ctx.TempleProfile;
        for (int x = temple.Bounds.Left - 3; x <= temple.Bounds.Right + 3; x++)
        {
            GetSanctuaryIslandColumn(temple, Math.Clamp(x, temple.Bounds.Left, temple.Bounds.Right), out int top, out int bottom);
            int required = Math.Abs(x - temple.CenterX) <= SpeechlessSeaRuins.TileWidth / 2 + 3 ? SpeechlessSeaRuins.TileHeight + 3 : 3;
            int airTop = Math.Min(top - required, survey.AvailableTop(x, top));
            ctx.IslandAirTop[x - ctx.Region.StartX] = airTop;
            yield return new(x, airTop, bottom + 2);
            // A second island, house or liquid pocket between the courtyard and the valley would block the route.
            // Keep this air column as clearance only. Nothing in the vertical gap is excavated.
            if (!ctx.Settings.JungleRange || Math.Abs(x - temple.CenterX) <= 24)
                yield return new(x, bottom + 3, ctx.MountainSurfaceTargets[x - ctx.Region.StartX] - 1);
        }
    }

    private static bool HasMountainShell(OlympusRangeContext ctx, CavePlan plan, out Point exposed)
    {
        foreach (Point p in plan.Layout.Air)
        {
            if (p.X - 2 >= ctx.Region.StartX && p.X + 2 <= ctx.Region.EndX &&
                (Math.Abs(p.X - plan.Mouths.LeftMouth.X) <= 20 || Math.Abs(p.X - plan.Mouths.RightMouth.X) <= 20 ||
                 p.Y >= ctx.MountainSurfaceTargets[p.X - ctx.Region.StartX] + 6)) continue;
            exposed = p;
            return false;
        }
        exposed = default;
        return true;
    }

    private static IEnumerable<Column> CaveFootprint(CavePlan cave)
    {
        foreach (var column in cave.Layout.Air.Concat(cave.Layout.Floor).GroupBy(p => p.X))
        {
            int top = -1, bottom = -2;
            foreach (int y in column.Select(p => p.Y).Distinct().Order())
            {
                if (y > bottom + 1)
                {
                    if (top >= 0) for (int dx = -2; dx <= 2; dx++) yield return new(column.Key + dx, top - 3, bottom + 3);
                    top = y;
                }
                bottom = y;
            }
            if (top >= 0) for (int dx = -2; dx <= 2; dx++) yield return new(column.Key + dx, top - 3, bottom + 3);
        }
    }

    private static IEnumerable<Column> Merge(IEnumerable<Column> spans)
    {
        foreach (var group in spans.GroupBy(c => c.X).OrderBy(g => g.Key))
        {
            int top = -1, bottom = -2;
            foreach (var column in group.OrderBy(c => c.Top))
            {
                if (column.Top > bottom + 1)
                {
                    if (top >= 0) yield return new(group.Key, top, bottom);
                    top = column.Top;
                }
                bottom = Math.Max(bottom, column.Bottom);
            }
            yield return new(group.Key, top, bottom);
        }
    }

    private static bool Fits(IEnumerable<Column> footprint, PlacementSurvey survey, out Point hit)
    {
        foreach (var c in footprint)
            if (!survey.Clear(c.X, c.Top, c.Bottom, out hit)) return false;
        hit = default;
        return true;
    }
}
