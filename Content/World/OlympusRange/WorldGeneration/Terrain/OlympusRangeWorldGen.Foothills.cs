using Terraria;
using Terraria.ID;
using Biome = Luxcinder.Content.World.OlympusRange.OlympusFoothills.Biome;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private sealed record OuterSlope(int Rim, int Inward, int Width, int Height, int Ground, int Seed,
        Biome Kind, int Strength, OlympusFoothills.Edge Edge)
    {
        // A hollow at the boundary cannot turn the higher face behind it into a second foothill.
        internal float Elevation(int nativeGround, int surface) => Math.Max(0, Math.Max(nativeGround, Ground) - surface) / (float)Height;
    }

    private static OuterSlope[] PlanOuterSlopes(OlympusRangeContext ctx, PlacementSurvey survey, int seed)
    {
        var slopes = new OuterSlope[2];
        for (int side = 0; side < slopes.Length; side++)
        {
            int inward = side == 0 ? 1 : -1;
            int rim = side == 0 ? ctx.Region.StartX : ctx.Region.EndX;
            int peak = side == 0 ? ctx.LeftPeak : ctx.RightPeak;
            int toe = side == 0 ? ctx.LeftToe : ctx.RightToe;
            int flankSeed = (int)(HashLattice((uint)seed ^ (uint)rim * 2654435761u) & 0xffff);
            var edge = new OlympusFoothills.Edge { StrataSeed = flankSeed };
            for (int d = 2; d <= 66; d += 4)
            {
                int x = rim - inward * d;
                if (x < survey.West || x > survey.East) break;
                edge.Samples.Add(new(x, survey.Ground[x]));
            }
            var (kind, strength) = edge.Sample();
            int ground = AverageSurfaceY(ctx.SurfaceCache, rim - ctx.Region.StartX + inward * 4, 4);
            int relief = ground - ctx.MountainSurfaceTargets[peak - ctx.Region.StartX];
            var flank = slopes[side] = new(rim, inward, Math.Clamp(Math.Abs(peak - rim) * 86 / 100, 1, 148),
                Math.Clamp(relief * 48 / 100, 1, 112), ground, flankSeed, kind, strength, edge);
            if (kind == Biome.Forest) continue;

            for (int d = toe + 1; d < flank.Width; d++)
            {
                int x = rim + inward * d, i = x - ctx.Region.StartX;
                int groundY = ctx.SurfaceCache[i], oldY = ctx.MountainSurfaceTargets[i];
                if (ctx.NativeToe[i] || oldY >= groundY) continue;
                float elevation = flank.Elevation(groundY, oldY);
                float blend = SmoothStep((d - toe) / 12f) * SmoothStep((flank.Width - d) / (flank.Width * .22f)) *
                    SmoothStep((1f - elevation) / .28f) * strength / 100f;
                if (blend <= 0) continue;
                int proposed = oldY - (int)MathF.Round(blend * ShoulderRelief(flank, d, oldY));
                int previousY = ctx.MountainSurfaceTargets[i - inward];
                int y = Math.Clamp(proposed, previousY - 7, previousY + 7);
                SetOuterSurface(ctx, flank, survey, i, y);
            }
            PlanLedges(ctx, flank, survey);
        }
        return slopes;
    }

    private static void SetOuterSurface(OlympusRangeContext ctx, OuterSlope flank, PlacementSurvey survey, int i, int y)
    {
        int ground = ctx.SurfaceCache[i], before = ctx.MountainSurfaceTargets[i], x = ctx.Region.StartX + i;
        y = Math.Clamp(y, Math.Max(12, Math.Max(ground, flank.Ground) - flank.Height), ground - 1);
        // Check the extra sky before raising a ledge under an existing overhang.
        if (y >= before || survey.Clear(x, Math.Min(y - 3, survey.AvailableTop(x, y)), before, out _))
            ctx.MountainSurfaceTargets[i] = y;
    }

    private static void PlanLedges(OlympusRangeContext ctx, OuterSlope flank, PlacementSurvey survey)
    {
        // Use a continuous stretch of new low ground. Neither a borrowed toe nor a natural cave lip can be a landing.
        int run = 0, longest = 0, first = 0;
        for (int d = 0; d < flank.Width; d++)
        {
            int i = flank.Rim + flank.Inward * d - ctx.Region.StartX;
            int y = ctx.MountainSurfaceTargets[i], native = ctx.SurfaceCache[i];
            run = !Borrowed(ctx, i) && !ctx.NativeToe[i] && native - y >= 4 && flank.Elevation(native, y) < .90f ? run + 1 : 0;
            if (run <= longest) continue;
            longest = run;
            first = d - run + 1;
        }
        if (longest < 13) return;
        bool two = (flank.Kind is Biome.Jungle or Biome.Corruption) && longest >= 29;
        int radius = Math.Min(two ? 10 : 15, longest / (two ? 4 : 2));
        int center = first + (two ? longest / 4 : longest / 2);
        ShapeLedge(center);
        if (two) ShapeLedge(first + longest * 3 / 4);

        void ShapeLedge(int d0)
        {
            int bias = flank.Kind is Biome.Crimson or Biome.Corruption ? radius / 3 : 0;
            int anchor = ctx.MountainSurfaceTargets[flank.Rim + flank.Inward * (d0 + bias) - ctx.Region.StartX];
            for (int k = 1 - radius; k < radius; k++)
            {
                int i = flank.Rim + flank.Inward * (d0 + k) - ctx.Region.StartX;
                float u = k / (float)radius;
                float mix = SmoothStep((1f - Math.Abs(u)) / .38f) * flank.Strength / 100f;
                float cap = flank.Kind switch
                {
                    Biome.Snow => 3f * u * u - 2f,
                    Biome.Desert => -3.5f * u,
                    Biome.Crimson or Biome.Corruption => -4f * u + Math.Abs(u) * 2f,
                    _ => -MathF.Round(u)
                };
                int oldY = ctx.MountainSurfaceTargets[i];
                int proposed = oldY + (int)MathF.Round(mix * Math.Clamp(anchor + cap - oldY, -22f, 22f));
                SetOuterSurface(ctx, flank, survey, i, proposed);
            }
        }
    }

    private static float ShoulderRelief(OuterSlope flank, int d, int y)
    {
        float phase = (flank.Seed & 31) / 32f;
        float period = flank.Kind switch { Biome.Snow => 35f, Biome.Jungle => 29f, Biome.Desert => 38f, _ => 21f };
        float cycle = d / period + phase;
        float u = cycle - MathF.Floor(cycle);
        float swell = .5f - .5f * MathF.Cos(u * MathHelper.TwoPi);
        float altitude = flank.Ground - y + 5f * phase;
        float step = flank.Kind == Biome.Jungle ? 15f : 10f;
        float level = altitude / step;
        float f = level - MathF.Floor(level);
        float terrace = (SmoothStep((f - .54f) / .46f) - f) * step;
        return flank.Kind switch
        {
            Biome.Snow => 18f * swell - 3f + terrace * .25f,
            Biome.Jungle => 15f * SmoothStep((swell - .21f) / .5f) - 4f + terrace,
            Biome.Desert => 14f * (u < .74f ? SmoothStep(u / .74f) : 1f - SmoothStep((u - .74f) / .26f)) - 3f + terrace * .75f,
            Biome.Crimson => 19f * swell * swell - 5f + terrace * .85f,
            Biome.Corruption => 18f * (1f - Math.Abs(2f * u - 1f)) - 6f + terrace,
            _ => 11f * swell + terrace * .65f
        };
    }

    private static OlympusFoothills.Edge[] PlanFoothillSoil(OlympusRangeContext ctx, OuterSlope[] slopes)
    {
        foreach (var flank in slopes)
        {
            var cells = flank.Edge.Cells;
            cells.Clear();
            for (int d = 0; d < flank.Width; d++)
            {
                int x = flank.Rim + flank.Inward * d, i = x - ctx.Region.StartX;
                int y = ctx.MountainSurfaceTargets[i], rise = ctx.SurfaceCache[i] - y;
                if (ctx.NativeToe[i] && !ctx.NativeGrass[i] || rise <= 0 && !ctx.NativeGrass[i]) continue;
                float elevation = flank.Elevation(ctx.SurfaceCache[i], y);
                if (elevation >= 1f) continue;
                float fringe = Math.Max(SmoothStep((d / (float)flank.Width - .43f) / .57f), SmoothStep((elevation - .37f) / .63f));
                float lobe = Fbm1D(flank.Seed, x, 2, 2f, .30f, 1f / 19f);
                float threshold = 5f + fringe * 106f + (.5f - lobe) * 54f;
                int layers = ctx.NativeGrass[i] ? 1 : Math.Min(OlympusFoothills.MaxLayers, rise);
                for (int depth = 0; depth < layers; depth++)
                {
                    int cutoff = Math.Max(0, (int)(threshold + depth * (8f + 6f * fringe + 4f * (1f - lobe))));
                    if (cutoff >= 100) break;
                    Point p = new(x, y + depth);
                    cells[p] = new() { P = p, Depth = depth, Cutoff = cutoff };
                }
            }
        }
        return new[] { slopes[0].Edge, slopes[1].Edge };
    }

    private static void DecorateFoothills(OlympusRangeContext ctx, OlympusFoothills.Edge[] edges)
    {
        foreach (var edge in edges)
        {
            int lastTree = int.MinValue / 2;
            foreach (var cell in edge.Cells.Values.Where(c => c.Depth == 0).OrderBy(c => c.P.X))
            {
                Point p = cell.P;
                int i = p.X - ctx.Region.StartX;
                if (ctx.NativeToe[i] || Borrowed(ctx, i) || Main.tile[p.X, p.Y - 1].HasTile) continue;
                bool snow = cell.Current == TileID.SnowBlock;
                if (!snow && cell.Current != TileID.JungleGrass) continue;
                float grove = ValueNoise2D(edge.StrataSeed.Value, p.X / 15f, 0f);
                if (grove > .32f && p.X - lastTree >= (snow ? 9 : 7) && ForceGrowTree(p.X, p.Y, 18, snow))
                    lastTree = p.X;
                else if (!snow && WorldGen.genRand.NextFloat() < .32f + .54f * grove)
                    WorldGen.PlaceTile(p.X, p.Y - 1, WorldGen.genRand.NextBool(3) ? TileID.JunglePlants2 : TileID.JunglePlants, mute: true);
            }
        }
    }
}
