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
    private static void SelectAndBuild(int seed, GenerationProgress progress, IReadOnlyList<int> deepAlignments,
        OlympusRangeRegion? islandRange = null)
    {
        if (GenVars.structures == null)
        {
            ModContent.GetInstance<Luxcinder>().Logger.Error("[OlympusRange] StructureMap was unavailable. Skipping Olympus placement to keep world generation running.");
            return;
        }
        var islands = islandRange.HasValue ? [] : SurveySkyIslands();
        var original = new PlacementSurvey(islands, islandTerrain: islandRange.HasValue);
        var coastalStatue = islandRange.HasValue ? PlanCoastalStatue(original) : null;
        if (islandRange.HasValue && coastalStatue == null)
            throw new InvalidOperationException($"Olympus seed {seed} has no dry, clear site for the statue near the east coast.");
        float scale = LuxcinderWorldGenConfig.Instance.OlympusRangeScale;
        var settings = new OlympusRangeSettings(scale, islandRange?.Width, islandRange: islandRange.HasValue,
            coreWidth: islandRange.HasValue ? OlympusIsland.MountainCoreWidth : null);
        if (original.FullExclusion is { } exclusion)
        {
            ModContent.GetInstance<Luxcinder>().Logger.Error("[OlympusRange] No safe placement area remains. Existing structure reservations were preserved. " + Text("EntireMap", settings.RegionWidth, exclusion.Name, exclusion.Area));
            return;
        }
        int candidateCount = 0;
        int layoutsChecked = 0, cavesChecked = 0;
        const int MaxLayoutChecks = 2400, MaxCaveChecks = 640;
        bool BudgetExhausted() => layoutsChecked >= MaxLayoutChecks || cavesChecked >= MaxCaveChecks;
        var conflicts = new Dictionary<string, int>();
        var contacts = new Dictionary<string, string>();
        void Miss(string reason, string detail = "", Point? location = null)
        {
            conflicts[reason] = conflicts.GetValueOrDefault(reason) + 1;
            if (detail.Length > 0 && contacts.Count < 8)
                contacts.TryAdd(reason, location is { } p ? $"{p} {detail}" : detail);
        }

        int widest = 0, run = 0;
        for (int x = original.West; x <= original.East; x++)
        {
            bool eligible = original.Ground[x] != 0 && Math.Abs(x - Main.spawnTileX) > 64 &&
                !original.Bands.Any(b => b.First <= x && x <= b.Last && (b.Kind == Habitat.Corruption ||
                    Math.Min(x - b.First + 1, b.Last - x + 1) > b.Allowance && !original.Mixed[x]));
            run = eligible ? run + 1 : 0;
            widest = Math.Max(widest, run);
        }
        int[] gaps = new int[original.Ground.Length + 1];
        for (int i = 0; i < original.Ground.Length; i++) gaps[i + 1] = gaps[i] + (original.Ground[i] == 0 ? 1 : 0);
        int fullWidth = settings.RegionWidth;
        int[] widths = [fullWidth, CompactWidth(9), CompactWidth(8), CompactWidth(7)];
        int[] compactWidths = [CompactWidth(8), CompactWidth(7)];
        int[] fittedWidths = [CompactWidth(6), CompactWidth(5), 420];
        int[] excavationWidths = [420, 384, 360];
        PlacementSurvey flexible = null, forced = null, excavation = null;

        if (islandRange is { } island)
        {
            uint tie = HashLattice((uint)seed ^ (uint)island.StartX);
            List<Candidate> sites = [new(island.StartX, 0, 0, 0, 0, 0, tie)];
            foreach (int lowerSummits in new[] { 0, 32, 64, 96 })
            {
                var profile = new OlympusRangeSettings(scale, island.Width, lowerSummits, islandRange: true,
                    coreWidth: OlympusIsland.MountainCoreWidth);
                if (Search(original, profile, sites, "island", fitTerrain: false) ||
                    Search(original, profile, sites, "island terrain fit", fitTerrain: true)) return;
            }
            throw new InvalidOperationException($"Olympus could not be built within island columns {island.StartX}..{island.EndX}.");
        }

        if (IsLargeOlympusWorld)
        {
            PlacementSurvey jungle = null, jungleFlexible = null;
            foreach (var span in JungleSpans(original))
            {
                jungle ??= new PlacementSurvey(islands, fillGroundGaps: true);
                if (jungle.Ground.AsSpan(span.First, span.Width).Contains(0)) continue;

                uint tie = HashLattice((uint)seed ^ (uint)span.First);
                List<Candidate> candidates = [new(span.First, 0, 0, 0, 0, 0, tie)];
                candidateCount++;
                foreach (int lowerSummits in new[] { 0, 32, 64, 96 })
                {
                    var profile = new OlympusRangeSettings(scale, span.Width, lowerSummits, jungleRange: true);
                    if (Search(jungle, profile, candidates, "jungle range", fitTerrain: true)) return;
                    jungleFlexible ??= new PlacementSurvey(islands, allowLooseChests: true, fillGroundGaps: true);
                    if (jungleFlexible.LooseChests.Count > 0 &&
                        Search(jungleFlexible, profile, candidates, "jungle range with loose chests", fitTerrain: true)) return;
                }
            }
        }

        foreach (int width in widths.Distinct())
            if (TryStandardWidth(width)) return;
        foreach (int width in compactWidths.Distinct())
            if (TryOpenWidth(width, "compact", adjustHeight: [0, 96])) return;
        foreach (int width in fittedWidths.Distinct())
            if (TryOpenWidth(width, "fitted", adjustHeight: [0, 48, 84], lowerSummits: true)) return;
        foreach (int width in excavationWidths)
            if (TryOpenWidth(width, "excavation", adjustHeight: [0, 48, 84], lowerSummits: true, excavate: true)) return;
        foreach (int width in excavationWidths)
            if (TryOpenWidth(width, "surface only", adjustHeight: [0, 48, 84], lowerSummits: true, excavate: true, surfaceOnly: true)) return;

        ModContent.GetInstance<Luxcinder>().Logger.Warn("[OlympusRange] Checking standalone ruin sites. " + Text("NoSite", string.Join(", ", widths.Concat(compactWidths).Concat(fittedWidths).Concat(excavationWidths).Distinct()), widest, candidateCount, Main.spawnTileX,
            string.Join(", ", conflicts.Select(kv => $"{kv.Key} {kv.Value}")),
            string.Join(" ", original.Bands.Select(b => $"{b.Kind}[{b.First}..{b.Last}]")),
            contacts.Count == 0 ? "" : Text("Contacts", string.Join(" / ", contacts.Values))));

        int CompactWidth(int tenths) => Math.Max(420, fullWidth * tenths / 10);

        bool TryStandardWidth(int width)
        {
            var profile = new OlympusRangeSettings(scale, width);
            var candidates = new List<Candidate>();
            for (int left = original.West + 3; left + width + 2 <= original.East; left++)
            {
                int right = left + width - 1;
                if (left <= Main.spawnTileX + 64 && right >= Main.spawnTileX - 64) { Miss("spawn"); continue; }
                if (gaps[right + 1] != gaps[left]) { Miss("surface void"); continue; }
                if (Rank(original, left, right, seed, out var candidate, out string reason)) candidates.Add(candidate);
                else Miss(reason);
            }
            candidateCount += candidates.Count;
            if (candidates.Count == 0)
            {
                ModContent.GetInstance<Luxcinder>().Logger.Debug($"[OlympusRange] No standard site at width={width}/{fullWidth}.");
                return false;
            }
            if (Search(original, profile, candidates, "standard", fitTerrain: false)) return true;
            if (Search(original, profile, candidates, "adapted", fitTerrain: true)) return true;
            flexible ??= new PlacementSurvey(islands, allowLooseChests: true);
            return flexible.LooseChests.Count > 0 &&
                Search(flexible, profile, candidates, "adapted with loose chests", fitTerrain: true);
        }

        bool TryOpenWidth(int width, string phase, int[] adjustHeight, bool lowerSummits = false,
            bool excavate = false, bool surfaceOnly = false)
        {
            var survey = excavate
                ? excavation ??= new PlacementSurvey(islands, allowLooseChests: true, forced: true, excavate: true)
                : forced ??= new PlacementSurvey(islands, allowLooseChests: true, forced: true);
            var candidates = survey.OpenSites(width, seed, original);
            candidateCount += candidates.Count;
            foreach (int height in adjustHeight)
            {
                var profile = new OlympusRangeSettings(scale, width, lowerSummits ? height : 0);
                if (Search(survey, profile, candidates, phase, fitTerrain: true, lift: lowerSummits ? 0 : height,
                    compactCave: excavate, surfaceOnly: surfaceOnly)) return true;
            }
            return false;
        }

        bool Search(PlacementSurvey survey, OlympusRangeSettings profile, List<Candidate> candidates, string phase,
            bool fitTerrain, int lift = 0, bool compactCave = false, bool surfaceOnly = false)
        {
            layoutsChecked = cavesChecked = 0;
            var failures = new Dictionary<string, int>();
            var failureContacts = new Dictionary<string, string>();
            bool built = TryLayouts(survey, profile, candidates, phase, fitTerrain, lift, compactCave, surfaceOnly,
                failures, failureContacts);
            if (!built)
            {
                string summary = string.Join(", ", failures.OrderByDescending(p => p.Value).Take(4).Select(p => $"{p.Key}={p.Value}"));
                ModContent.GetInstance<Luxcinder>().Logger.Debug($"[OlympusRange] Search exhausted phase={phase} " +
                    $"width={profile.RegionWidth}/{fullWidth} peakTarget={profile.PeakTargetY} lift={lift} sites={candidates.Count} " +
                    $"layouts={layoutsChecked} caves={cavesChecked} budget={BudgetExhausted()} {summary} " +
                    string.Join(" / ", failureContacts.Values));
            }
            return built;
        }

        bool TryLayouts(PlacementSurvey survey, OlympusRangeSettings profile, List<Candidate> candidates, string phase,
            bool fitTerrain, int lift, bool compactCave, bool surfaceOnly, Dictionary<string, int> failures,
            Dictionary<string, string> failureContacts)
        {
            int width = profile.RegionWidth;
            var caveOptions = surfaceOnly ? [default] : profile.IslandRange
                ? CaveOffsets.Select(depth => new CaveChoice(0, depth, false, false)).ToArray()
                : CaveLayouts(fitTerrain, compactCave).ToArray();
            if (profile.JungleRange)
                caveOptions = [..caveOptions, ..CaveLayouts(fitTerrain, compact: true).Select(choice => choice with { Compact = true })];
            if (fitTerrain) survey.MeasureSlopeClearance(profile.JungleRange);
            foreach (var (choice, saddleOffset, offset) in Layouts(candidates, profile, deepAlignments, fitTerrain,
                islandRange is { } fixedRange ? fixedRange.CenterX - fixedRange.StartX - fixedRange.Width / 2 : null))
            {
                if (BudgetExhausted()) return false;
                layoutsChecked++;
                var region = new OlympusRangeRegion(choice.Left, choice.Left + width - 1, saddleOffset);
                int[] floors = survey.Ground[region.StartX..(region.EndX + 1)];
                int grade = AverageSurfaceY(floors, region.CenterX - region.StartX, 6);
                if (lift > 0) grade = Math.Max(profile.PeakTargetY + 100, grade - lift);
                var ctx = new OlympusRangeContext(region, profile, floors, grade)
                {
                    LeftToe = choice.LeftToe,
                    RightToe = choice.RightToe,
                    FoundationCeilings = survey.FoundationCeilings?[region.StartX..(region.EndX + 1)]
                };
                ctx.ValleyProfile = ComputeSacredValleyProfile(region.CenterX, ctx.BaseSurfaceY, profile);
                ComputePeakSpan(region, profile, offset, out ctx.LeftPeak, out ctx.RightPeak);
                if (fitTerrain && !FindClearSummits(ctx, survey))
                {
                    Reject("summit clearance", profile.JungleRange ? survey.DescribeJungleSummits(ctx) : "");
                    continue;
                }
                PlanMountainSlopes(region, floors, ctx.BaseSurfaceY, profile, ctx.MountainSurfaceTargets,
                    (int)(choice.Tie & 0x7ffff), ctx.LeftPeak, ctx.RightPeak, ctx.LeftSummitY, ctx.RightSummitY);
                PlanSaddleAndToes(ctx, survey);
                var flanks = profile.JungleRange ? [] : PlanOuterSlopes(ctx, survey, seed);
                if (fitTerrain && !FitMountainSlopes(ctx, survey)) { Reject("ridge clearance"); continue; }
                if (profile.JungleRange) FitJunglePasses(ctx, survey);
                ctx.TempleProfile = ComputeTempleProfile(ctx);
                var minorRuins = profile.IslandRange ? PlanIslandRidgeRuins(ctx, survey, seed) : [];
                ctx.MinorRuins = minorRuins;
                var surface = SurfaceFootprint(ctx, survey, fitTerrain).Concat(minorRuins.SelectMany(RuinColumns)).ToArray();
                if (!Fits(surface, survey, out Point hit))
                {
                    Reject("surface/sky obstruction", survey.Describe(hit), hit);
                    continue;
                }
                var trail = profile.JungleRange ? PlanJungleTrail(ctx, survey)
                    : profile.IslandRange ? PlanIslandRidgeRopes(ctx, survey) : [];
                string westRejection = null;
                foreach (var (horizontal, depth, followPeaks, easternReturn, westExtension, compactLayout) in caveOptions)
                {
                    CavePlan cave = null;
                    if (!surfaceOnly)
                    {
                        if (cavesChecked >= MaxCaveChecks) return false;
                        cavesChecked++;
                        cave = PlanRootCave(ctx, depth, horizontal, followPeaks, easternReturn, compactCave || compactLayout, westExtension);
                        if (cave == null)
                        {
                            Reject("cave layout", $"westExtension={westExtension} region={region.StartX}..{region.EndX}");
                            if (westExtension > 0) westRejection ??= $"{westExtension}:layout";
                            continue;
                        }
                        if (!HasMountainShell(ctx, cave, out Point exposed))
                        {
                            Reject("cave roof", $"westExtension={westExtension}", exposed);
                            if (westExtension > 0) westRejection ??= $"{westExtension}:roof at {exposed}";
                            continue;
                        }
                    }
                    var passages = PlanAncientPassages(ctx, cave, survey);
                    var spans = surface.Concat(trail);
                    if (coastalStatue != null) spans = spans.Concat(coastalStatue.Footprint);
                    if (cave != null) spans = spans.Concat(CaveFootprint(cave));
                    spans = spans.Concat(passages.SelectMany(passage => passage.Footprint));
                    var footprint = Merge(spans).ToArray();
                    if (cave != null && !Fits(footprint, survey, out hit))
                    {
                        string obstacle = survey.Describe(hit);
                        Reject("root cave obstruction", obstacle, hit);
                        if (westExtension > 0) westRejection ??= $"{westExtension}:{obstacle} at {hit}";
                        continue;
                    }
                    var chests = survey.LooseChests.FindAll(c => c.Touches(footprint));
                    if (chests.Count > 0)
                    {
                        // A cut through one corner still moves the whole 2x2 object. Include
                        // every original cell in protection, rollback and the final reservation.
                        footprint = Merge(footprint.Concat(chests.SelectMany(c => c.Columns()))).ToArray();
                        if (!Fits(footprint, survey, out hit)) { Reject("protected chest", survey.Describe(hit), hit); continue; }
                    }
                    // Check the live public map as well. This catches providers that registered without going through the hook.
                    if (compactCave)
                    {
                        if (!FinalStructurePlacement.AreUnreserved(footprint.Select(c => c.Area).ToArray(), 0, allowVanillaMinorStructures: true))
                        { Reject("live reservation"); continue; }
                    }
                    else
                    {
                        var denied = footprint.FirstOrDefault(c => !GenVars.structures.CanPlace(c.Area, survey.ValidTiles));
                        if (denied != default) { Reject("live reservation", denied.ToString()); continue; }
                    }

                    var plants = PlanForestPlants(survey, ctx, footprint);
                    if (plants == null) { Reject("protected Remnants plant"); continue; }
                    Site site;
                    lock (reservationLock)
                    {
                        if (survey.HasNewConflict(footprint)) { Reject("late reservation"); continue; }
                        if (!TryPlanIslandMoves(survey, region, footprint, out var moves))
                        {
                            Reject("no safe sky island relocation");
                            break;
                        }
                        site = new Site(ctx, cave, coastalStatue, footprint, profile.JungleRange ? [] : PlanFoothillSoil(ctx, flanks), plants, chests, moves, trail, passages, minorRuins);
                        try
                        {
                            if (!TryBuild(site, progress, out string failure))
                            {
                                Reject("construction", failure);
                                if (westExtension > 0) westRejection ??= $"{westExtension}:{failure}";
                                continue;
                            }
                        }
                        catch (Exception exception)
                        {
                            Reject("construction exception", exception.Message);
                            ModContent.GetInstance<Luxcinder>().Logger.Warn($"[OlympusRange] Candidate at {region.StartX} failed and was rolled back. Trying another safe site.", exception);
                            continue;
                        }
                        Publish(site);
                        pendingAudit = (site, Fingerprint(site));
                    }
                    foreach (var move in site.IslandMoves)
                        ModContent.GetInstance<Luxcinder>().Logger.Info($"[OlympusRange] Relocated sky island {move.Island.Bounds} to {move.Destination}; chests={move.Chests.Length}.");
                    foreach (var passage in passages)
                    {
                        string side = passage.Direction > 0 ? "west" : "east";
                        string collapse = passage.Direction > 0 ? "" : $" buriedColumns={passage.Slices.Count(slice => slice.Buried)}";
                        ModContent.GetInstance<Luxcinder>().Logger.Info($"[OlympusRange] Ancient Passage seed={seed} {side}={passage.Start},{passage.Slices[0].Floor} valley={passage.End},{passage.Slices[^1].Floor} inscription={passage.Inscription}{collapse}.");
                    }
                    if (!passages.Any(passage => passage.Direction > 0))
                        ModContent.GetInstance<Luxcinder>().Logger.Warn($"[OlympusRange] No clear Ancient Passage between the western slope and the valley for seed {seed}.");
                    if (!passages.Any(passage => passage.Direction < 0))
                        ModContent.GetInstance<Luxcinder>().Logger.Warn($"[OlympusRange] No Ancient Passage site between the eastern slope and the valley for seed {seed}.");
                    ModContent.GetInstance<Luxcinder>().Logger.Info($"[OlympusRange] Complete seed={seed} range={region.StartX}..{region.EndX} " +
                        $"width={width}/{settings.RegionWidth} phase={phase} forced={survey.Forced} score={choice.Cost} lift={lift} tier={choice.Tier} borrowedColumns={choice.LeftToe}+{choice.RightToe} extension={choice.Extension} " +
                        $"looseChests={chests.Count} rehoused={site.RehousedChests} trailRopes={trail.Length} " +
                        $"transplantedNightglow={site.Plants.Count} base={ctx.BaseSurfaceY} peaks={ctx.LeftPeak},{ctx.RightPeak} saddle={region.CenterX} terrainFit={fitTerrain} rootCave={!surfaceOnly} followPeaks={followPeaks} easternReturn={easternReturn} caveOffset=({horizontal},{depth}) " +
                        $"westExtension={westExtension} westHall={cave?.WestHall.Floor} coastalStatue={coastalStatue?.TopLeft} basin={cave?.Basin.Floor} " +
                        $"gate={cave?.Gate.Floor} firstWestRejection={westRejection ?? "none"} layouts={layoutsChecked} caves={cavesChecked} nativeBands={string.Join(" ", survey.Bands.Where(b => b.First <= region.EndX && b.Last >= region.StartX))}.");
                    return true;
                }
            }
            return false;

            void Reject(string reason, string detail = "", Point? location = null)
            {
                Miss(reason, detail, location);
                failures[reason] = failures.GetValueOrDefault(reason) + 1;
                if (detail.Length > 0 && failureContacts.Count < 3)
                    failureContacts.TryAdd(reason, location is { } p ? $"{reason}: {p} {detail}" : $"{reason}: {detail}");
            }
        }
    }

    /// <summary>
    /// 放置偏好：尽量靠近海洋/森林，尽量避开出生点。
    /// 作为位置 Cost 使用（越低越优，离出生点越近罚分越高，离左右海岸越远罚分越高）。
    /// </summary>
    private static int PlacementPreferencePenalty(int left, int right)
    {
        int center = (left + right) / 2;
        int spawnDistance = Math.Abs(center - Main.spawnTileX);
        int spawnPenalty = spawnDistance < 800 ? (800 - spawnDistance) * 4 : 0;

        int westOcean = GenVars.leftBeachEnd > 0 ? GenVars.leftBeachEnd : 0;
        int eastOcean = GenVars.rightBeachStart > 0 ? GenVars.rightBeachStart : Main.maxTilesX;
        int oceanDistance = Math.Min(Math.Abs(left - westOcean), Math.Abs(eastOcean - right));
        int oceanPenalty = Math.Min(900, Math.Max(0, oceanDistance) / 2);

        return spawnPenalty + oceanPenalty;
    }

    private static bool Rank(PlacementSurvey survey, int left, int right, int seed, out Candidate candidate, out string reason)
    {
        int a = 0, b = 0, tier = 0, cost = 0, extension = 0;
        candidate = default;
        reason = "";
        foreach (Band band in survey.Bands)
        {
            int start = Math.Max(left, band.First), end = Math.Min(right, band.Last);
            if (start > end) continue;
            reason = band.Kind.ToString();
            int n = end - start + 1;
            if (band.Kind == Habitat.Corruption || n == band.Width || start != left && end != right) return false;
            bool westToe = start == left;
            int extra = Math.Max(0, n - band.Allowance);
            if (extra > 0 && (band.Allowance == 0 || n * 3 >= band.Width || n > (right - left + 1) / 12)) return false;
            for (int x = start; x <= end; x++)
            {
                int rise = survey.ToeRiseAt(x, westToe ? x - left : right - x, band.Tier);
                if (extra > 0 && !survey.Mixed[x]) return false;
                cost += rise;
            }
            if (westToe) a = n; else b = n;
            tier = Math.Max(tier, band.Tier);
            extension = Math.Max(extension, extra);
        }
        cost += PlacementPreferencePenalty(left, right);
        candidate = new(left, a, b, tier, extension, cost, HashLattice((uint)seed ^ (uint)left * 2654435761u));
        return true;
    }

    private static int ToeRise(int distance, int tier) => Math.Min(tier == 1 ? 8 : 6, distance / 3);

    private static IEnumerable<LayoutChoice> Layouts(List<Candidate> candidates, OlympusRangeSettings profile,
        IReadOnlyList<int> alignments, bool fitTerrain, int? fixedSaddleOffset)
    {
        if (fixedSaddleOffset is int fixedOffset)
        {
            foreach (var site in candidates)
                foreach (var peakOffset in PeakOffsets)
                    yield return new(site, fixedOffset, peakOffset);
            yield break;
        }

        int width = profile.RegionWidth;
        int[] saddleOffsets = [0, -width / 12, width / 12, -width / 6, width / 6, -width / 5, width / 5];
        if (profile.JungleRange)
        {
            int margin = profile.CentralGapHalfWidth + profile.MountainEdgeBuffer + Math.Max(64, width / 18);
            int offsetLimit = Math.Min(width * 3 / 8, width / 2 - margin);
            saddleOffsets = Enumerable.Range(0, 2 * (offsetLimit / 32) + 1)
                .Select(i => (i + 1) / 2 * 32 * (i % 2 == 0 ? 1 : -1)).ToArray();
        }
        int variantCount = fitTerrain ? saddleOffsets.Length : PeakOffsets.Length;
        var ranked = candidates.OrderBy(c => c.Tier).ThenBy(c => c.Extension)
            .ThenBy(c => c.Cost).ThenBy(AlignmentDistance).ThenBy(c => c.Tie).ThenBy(c => c.Left);
        foreach (var tier in ranked.GroupBy(c => (c.Tier, c.Extension)))
        {
            // Spend early checks across the map, then try nearby origins and alternate shapes.
            var byArea = tier.GroupBy(c => c.Left / 64)
                .SelectMany(area => area.Select((site, rank) => (site, rank)));
            var byRound = byArea.SelectMany(entry => Enumerable.Range(0, variantCount)
                    .Select(variant => (entry.site, variant, round: entry.rank + variant)))
                .OrderBy(entry => entry.round).ThenBy(entry => entry.variant);
            foreach (var (site, variant, _) in byRound)
                yield return fitTerrain ? new(site, saddleOffsets[variant], Point.Zero)
                    : new(site, 0, PeakOffsets[variant]);
        }

        int AlignmentDistance(Candidate candidate)
        {
            int distance = int.MaxValue;
            int center = candidate.Left + width / 2;
            foreach (int alignment in alignments)
                if (alignment >= candidate.Left && alignment < candidate.Left + width)
                    distance = Math.Min(distance, Math.Abs(center - alignment));
            return distance;
        }
    }
}
