using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using Luxcinder.Configs;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Luxcinder.Content.World.FangCrimson;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private readonly record struct Candidate(int Left, int LeftToe, int RightToe, int Tier, int Extension, int Cost, uint Tie);
    private readonly record struct LayoutChoice(Candidate Site, int SaddleOffset, Point PeakOffset, bool FitTerrain);
    private readonly record struct Column(int X, int Top, int Bottom)
    {
        internal Rectangle Area => new(X, Top, 1, Bottom - Top + 1);
    }

    private sealed record Site(OlympusRangeContext Terrain, CavePlan Cave, Column[] Footprint, OlympusFoothills.Edge[] Edges,
        List<ForestPlant> Plants, List<LooseChest> Chests, List<IslandMove> IslandMoves)
    {
        internal int RehousedChests { get; set; }
        internal Point Portal => new(Terrain.Region.CenterX - AncientDeepLightPortalShared.OriginX,
            ComputePortalFoundationProfile(Terrain.ValleyProfile).TopY - AncientDeepLightPortalShared.Height);
        internal IEnumerable<(RuinsSiteId Id, Point TopLeft)> Ruins()
        {
            if (Cave != null)
                foreach (var (id, room) in new[] { (RuinsSiteId.FateEntrustedStatue, Cave.Statue), (RuinsSiteId.AncientRomanGate, Cave.Gate) })
                {
                    var info = RuinsBuildingShared.GetInfo(id);
                    yield return (id, new Point(room.Floor.X - info.Width / 2, room.Floor.Y - info.Height));
                }
            yield return (RuinsSiteId.SpeechlessSeaRuins, new Point(Terrain.Region.CenterX - SpeechlessSeaRuins.TileWidth / 2,
                Terrain.TempleProfile.PlateauTopY - SpeechlessSeaRuins.TileHeight));
        }
    }

    private const int SummitRadius = 8;
    private const int MaxApproachRise = 4;
    private static readonly Point[] PeakOffsets = { new(0, 0), new(-1, -1), new(1, 1), new(-1, 1), new(1, -1) };
    private static readonly int[] CaveOffsets = { 0, 12, 24, -8, -16, 6, 18, 30 };
    private static readonly int[] FittedCaveOffsets = { 0, -16, 16, -32, 32, -48, 48, -64, 64 };
    private static readonly Point[] Neighbors = { new(-1, 0), new(1, 0), new(0, -1), new(0, 1) };
    private static (Site Site, ulong Fingerprint)? pendingAudit;

    internal static void GenerateWorld(On_WorldGen.orig_GenerateWorld orig, int seed, GenerationProgress progress)
    {
        if (SubworldLibrary.SubworldSystem.Current != null)
        {
            orig(seed, progress);
            return;
        }

        Reset();
        BeginCollecting();
        try
        {
            orig(seed, progress);
            // Vanilla Final Cleanup turns off gen and tile-action suppression before PostWorldGen.
            bool gen = WorldGen.gen, quiet = WorldGen.noTileActions;
            try
            {
                WorldGen.gen = WorldGen.noTileActions = true;
                if (GenVars.structures == null)
                {
                    ModContent.GetInstance<Luxcinder>().Logger.Warn($"[WorldGen] StructureMap unavailable for seed {seed}.");
                    return;
                }
                bool buildOlympus = LuxcinderWorldGenConfig.Instance.EnableOlympusRange;
                if (buildOlympus)
                {
                    OlympusRangeActive = true;
                    SetProgress(progress, MountainsProgressText);
                    var library = ModContent.GetInstance<MuseLibrary.MuseLibraryWorld>();
                    IReadOnlyList<int> deepAlignments = [];
                    Build("MuseLibrarySurvey", () => deepAlignments = library.FindDeepAlignments());
                    Build("OlympusRange", () => SelectAndBuild(seed, progress, deepAlignments));
                    Build("MuseLibrary", library.BuildAtOlympus);
                    OlympusRangeActive = false;
                }
                // Let the widest underground footprint settle first. The other buildings can
                // route around it, and they all still see other mods' completed reservations.
                Build("JungleObservatory", () => ModContent.GetInstance<JungleObservatory.JungleObservatoryWorldGen>().BuildFinal());
                Build("ShimmerSluice", () => ModContent.GetInstance<ShimmerSluice.ShimmerSluiceWorldGen>().BuildFinal());
                Build("SnowfieldRefuge", () => ModContent.GetInstance<SnowfieldRefuge.SnowfieldRefugeWorldGen>().BuildFinal());
                if (buildOlympus) Build("OlympusRuins", () => BuildMissingRuins(seed));
                Build("SunkenSanctum", SunkenSanctumWorldGen.Build);
                Build("CustomRuins", () => CustomRuinWorldGen.Build(ModContent.GetInstance<Luxcinder>(), seed));
            }
            finally
            {
                WorldGen.gen = gen;
                WorldGen.noTileActions = quiet;
                OlympusRangeActive = false;
                _context = null;
                RootCaveCells.Clear();
            }
        }
        finally
        {
            EndCollecting();
        }

        void Build(string name, Action action)
        {
            try { action(); }
            catch (Exception exception)
            {
                ModContent.GetInstance<Luxcinder>().Logger.Warn($"[{name}] Final world generation failed for seed {seed}.", exception);
            }
        }
    }

    internal static void RemnantsWorldGenTileSquare(On_NetMessage.orig_SendTileSquare_int_int_int_int_int_TileChangeType orig,
        int who, int x, int y, int width, int height, Terraria.ID.TileChangeType change)
    {
        // StructureHelper can exceed the packet limit while Remnants builds its jungle pyramid on an empty server.
        if (collecting && Main.dedServ && WorldGen.gen && who == -1 && !Netplay.HasClients) return;
        orig(who, x, y, width, height, change);
    }

    internal static void BeforeSave(On_WorldFile.orig_SaveWorld_bool_bool orig, bool useCloudSaving, bool resetTime)
    {
        if (pendingAudit is { } audit)
        {
            Rectangle? late;
            lock (reservationLock) late = changedAfterBuild;
            if (late is { } occupied)
                ModContent.GetInstance<Luxcinder>().Logger.Warn("[OlympusRange] A late structure reservation overlaps the generated site. " + Text("LateReservation", occupied));
            else
            {
                bool complete = Complete(audit.Site, out string failure);
                if (Fingerprint(audit.Site) != audit.Fingerprint || !complete)
                    ModContent.GetInstance<Luxcinder>().Logger.Warn("[OlympusRange] Final structure audit changed after generation. The world will be saved and the issue recorded. " + Text("LateWrite", audit.Site.Terrain.Region.CenterX) + " " + failure);
            }
            orig(useCloudSaving, resetTime);
            pendingAudit = null;
            return;
        }
        orig(useCloudSaving, resetTime);
    }

    private static void SetProgress(GenerationProgress progress, string message)
    {
        _currentProgressText = message;
        if (progress != null) progress.Message = message;
    }

    private static string Text(string key, params object[] args)
        => Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.OlympusPlacement." + key, args);

    private static void SelectAndBuild(int seed, GenerationProgress progress, IReadOnlyList<int> deepAlignments)
    {
        if (GenVars.structures == null)
        {
            ModContent.GetInstance<Luxcinder>().Logger.Error("[OlympusRange] StructureMap was unavailable. Skipping Olympus placement to keep world generation running.");
            return;
        }
        var islands = SurveySkyIslands();
        var original = new PlacementSurvey(islands);
        float scale = LuxcinderWorldGenConfig.Instance.OlympusRangeScale;
        var settings = new OlympusRangeSettings(scale);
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
        bool mediumWorld = Main.maxTilesX == 6400 && Main.maxTilesY == 1800;
        int fullWidth = settings.RegionWidth;
        int[] widths = mediumWorld ? [fullWidth, fullWidth * 9 / 10, fullWidth * 8 / 10, fullWidth * 7 / 10] : [fullWidth];
        PlacementSurvey flexible = null, forced = null, excavation = null;
        int[] compactWidths = [Math.Max(420, fullWidth * 4 / 5), Math.Max(420, fullWidth * 7 / 10)];
        int[] fittedWidths = [Math.Max(420, fullWidth * 3 / 5), Math.Max(420, fullWidth / 2), 420];
        int[] excavationWidths = [420, 384, 360];
        foreach (int alignment in deepAlignments)
            if (TryPlacement(alignment) || TryFittedPlacement(alignment)) return;
        if (TryPlacement(null) || TryFittedPlacement(null)) return;
        foreach (int alignment in deepAlignments)
            if (TryFittedPlacement(alignment, excavate: true)) return;
        if (TryFittedPlacement(null, excavate: true)) return;
        foreach (int alignment in deepAlignments)
            if (TryFittedPlacement(alignment, excavate: true, surfaceOnly: true)) return;
        if (TryFittedPlacement(null, excavate: true, surfaceOnly: true)) return;
        ModContent.GetInstance<Luxcinder>().Logger.Warn("[OlympusRange] Checking standalone ruin sites. " + Text("NoSite", string.Join(", ", widths.Concat(compactWidths).Concat(fittedWidths).Concat(excavationWidths).Distinct()), widest, candidateCount, Main.spawnTileX,
            string.Join(", ", conflicts.Select(kv => $"{kv.Key} {kv.Value}")),
            string.Join(" ", original.Bands.Select(b => $"{b.Kind}[{b.First}..{b.Last}]")),
            contacts.Count == 0 ? "" : Text("Contacts", string.Join(" / ", contacts.Values))));

        bool TryPlacement(int? align)
        {
            layoutsChecked = cavesChecked = 0;
            foreach (int width in widths)
            {
                if (BudgetExhausted()) break;
                var candidates = new List<Candidate>();
                for (int left = original.West + 3; left + width + 2 <= original.East; left++)
                {
                    int right = left + width - 1;
                    if (align is int x && (x < left || x > right)) continue;
                    if (left <= Main.spawnTileX + 64 && right >= Main.spawnTileX - 64) { Miss("spawn"); continue; }
                    if (gaps[right + 1] != gaps[left]) { Miss("surface void"); continue; }
                    if (Rank(original, left, right, seed, out var candidate, out string reason)) candidates.Add(candidate);
                    else Miss(reason);
                }
                candidateCount += candidates.Count;
                if (candidates.Count == 0) continue;
                if (width == fullWidth && TryLayouts(original, width, candidates, false, align: align)) return true;
                if (!mediumWorld) continue;
                if (TryLayouts(original, width, candidates, true, align: align)) return true;
                flexible ??= new PlacementSurvey(islands, allowLooseChests: true);
                if (flexible.LooseChests.Count > 0 && TryLayouts(flexible, width, candidates, true, align: align)) return true;
            }

            // Try the adapted mountain footprint around the same deep site before opening
            // the rest of the mainland. Existing surface structures remain excluded.
            forced ??= new PlacementSurvey(islands, allowLooseChests: true, forced: true);
            var openSites = compactWidths.Distinct()
                .SelectMany(w => forced.OpenSites(w, seed, original).Select(site => (Width: w, Site: site)))
                .Where(site => !align.HasValue || align.Value >= site.Site.Left && align.Value < site.Site.Left + site.Width)
                .OrderBy(site => align is int x ? Math.Abs(site.Site.Left + site.Width / 2 - x) : 0)
                .ThenBy(site => site.Site.Tier).ThenBy(site => site.Site.Cost).ThenByDescending(site => site.Width)
                .ThenBy(site => site.Site.Tie).ToList();
            candidateCount += openSites.Count;
            layoutsChecked = cavesChecked = 0;
            foreach (var (width, location) in SpreadSites(openSites))
            {
                if (BudgetExhausted()) { Miss("layout search budget"); break; }
                foreach (int lift in new[] { 0, 96 })
                    if (TryLayouts(forced, width, [location], true, true, lift, align)) return true;
            }
            return false;
        }

        bool TryFittedPlacement(int? align, bool excavate = false, bool surfaceOnly = false)
        {
            var survey = excavate
                ? excavation ??= new PlacementSurvey(islands, allowLooseChests: true, forced: true, excavate: true)
                : forced ??= new PlacementSurvey(islands, allowLooseChests: true, forced: true);
            int[] candidates = excavate ? excavationWidths : fittedWidths;
            var sites = candidates.Distinct()
                .SelectMany(w => survey.OpenSites(w, seed, original).Select(site => (Width: w, Site: site)))
                .Where(site => !align.HasValue || align.Value >= site.Site.Left && align.Value < site.Site.Left + site.Width)
                .OrderBy(site => align is int x ? Math.Abs(site.Site.Left + site.Width / 2 - x) : 0)
                .ThenByDescending(site => site.Width).ThenBy(site => site.Site.Tier)
                .ThenBy(site => site.Site.Cost).ThenBy(site => site.Site.Tie).ToList();
            candidateCount += sites.Count;
            foreach (int lowerSummits in new[] { 0, 48, 84 })
            {
                layoutsChecked = cavesChecked = 0;
                foreach (var (width, location) in SpreadSites(sites))
                {
                    if (BudgetExhausted()) break;
                    var profile = new OlympusRangeSettings(scale, width, lowerSummits);
                    if (TryLayouts(survey, width, [location], true, true, align: align, fitted: profile,
                        spreadCaves: true, compactCave: excavate, surfaceOnly: surfaceOnly)) return true;
                }
            }
            return false;
        }

        static IEnumerable<(int Width, Candidate Site)> SpreadSites(List<(int Width, Candidate Site)> sites)
        {
            // Closely spaced origins tend to fail against the same protected feature.
            return sites.GroupBy(item => (item.Width, item.Site.Left / 64))
                .SelectMany(group => group.Select((item, rank) => (item, rank)))
                .OrderBy(candidate => candidate.rank).Select(candidate => candidate.item);
        }

        bool TryLayouts(PlacementSurvey survey, int width, List<Candidate> candidates, bool adaptShoulders, bool lastResort = false, int lift = 0, int? align = null,
            OlympusRangeSettings? fitted = null, bool spreadCaves = false, bool compactCave = false, bool surfaceOnly = false)
        {
            var profile = fitted ?? settings;
            foreach (var (choice, saddleOffset, offset, fitTerrain) in Layouts(candidates, width, align))
            {
                if (!fitTerrain && adaptShoulders && width == fullWidth && survey == original) continue;
                if (BudgetExhausted()) return false;
                layoutsChecked++;
                if (fitTerrain) survey.MeasureSlopeClearance();
                var region = new OlympusRangeRegion(choice.Left, choice.Left + width - 1, saddleOffset);
                int[] floors = survey.Ground[region.StartX..(region.EndX + 1)];
                int grade = AverageSurfaceY(floors, region.CenterX - region.StartX, 6);
                if (lift > 0) grade = Math.Max(profile.PeakTargetY + 100, grade - lift);
                var ctx = new OlympusRangeContext(region, profile, floors, grade)
                    { LeftToe = choice.LeftToe, RightToe = choice.RightToe };
                ctx.ValleyProfile = ComputeSacredValleyProfile(region.CenterX, ctx.BaseSurfaceY, profile);
                ctx.TempleProfile = ComputeTempleProfile(region.CenterX, profile);
                ComputePeakSpan(region, profile, offset, out ctx.LeftPeak, out ctx.RightPeak);
                if (fitTerrain && !FindClearSummits(ctx, survey, adaptShoulders)) { Miss("summit clearance"); continue; }
                PlanMountainSlopes(region, floors, ctx.BaseSurfaceY, profile, ctx.MountainSurfaceTargets,
                    (int)(choice.Tie & 0x7ffff), ctx.LeftPeak, ctx.RightPeak);
                PlanSaddleAndToes(ctx, survey);
                var flanks = PlanOuterSlopes(ctx, survey, seed);
                if (fitTerrain && !FitMountainSlopes(ctx, survey, adaptShoulders)) { Miss("ridge clearance"); continue; }
                var surface = SurfaceFootprint(ctx, survey, fitTerrain).ToArray();
                if (!Fits(surface, survey, out Point hit))
                {
                    Miss("surface/sky obstruction", survey.Describe(hit), hit);
                    continue;
                }
                var caves = surfaceOnly ? [(0, 0, false, false)] : CaveLayouts(fitTerrain, adaptShoulders);
                if (spreadCaves && !surfaceOnly)
                    caves = caves.Where(c => Math.Abs(c.Horizontal) <= 16 && (c.Depth is 0 or 24 || compactCave && c.Depth == 12))
                        .OrderBy(c => Math.Abs(c.Horizontal)).Take(24);
                foreach (var (horizontal, depth, followPeaks, easternReturn) in caves)
                {
                    CavePlan cave = null;
                    if (!surfaceOnly)
                    {
                        if (cavesChecked >= MaxCaveChecks) return false;
                        cavesChecked++;
                        cave = PlanRootCave(ctx, depth, horizontal, followPeaks, easternReturn, compactCave);
                        if (cave == null || !HasMountainShell(ctx, cave)) { Miss("cave roof"); continue; }
                    }
                    var footprint = Merge(cave == null ? surface : surface.Concat(CaveFootprint(cave))).ToArray();
                    if (cave != null && !Fits(footprint, survey, out hit))
                    { Miss("root cave obstruction", survey.Describe(hit), hit); continue; }
                    var chests = survey.LooseChests.FindAll(c => c.Touches(footprint));
                    if (chests.Count > 0)
                    {
                        // A cut through one corner still moves the whole 2x2 object. Include
                        // every original cell in protection, rollback and the final reservation.
                        footprint = Merge(footprint.Concat(chests.SelectMany(c => c.Columns()))).ToArray();
                        if (!Fits(footprint, survey, out hit)) { Miss("protected chest", survey.Describe(hit), hit); continue; }
                    }
                    // Check the live public map as well. This catches providers that registered without going through the hook.
                    if (compactCave)
                    {
                        if (!FinalStructurePlacement.AreUnreserved(footprint.Select(c => c.Area).ToArray(), 0, allowVanillaMinorStructures: true))
                        { Miss("live reservation"); continue; }
                    }
                    else
                    {
                        var denied = footprint.FirstOrDefault(c => !GenVars.structures.CanPlace(c.Area, survey.ValidTiles));
                        if (denied != default) { Miss("live reservation", denied.ToString()); continue; }
                    }

                    var plants = PlanForestPlants(survey, ctx, footprint);
                    if (plants == null) { Miss("protected Remnants plant"); continue; }
                    Site site;
                    lock (reservationLock)
                    {
                        if (survey.HasNewConflict(footprint)) { Miss("late reservation"); continue; }
                        if (!TryPlanIslandMoves(survey, region, footprint, out var moves))
                        {
                            Miss("no safe sky island relocation");
                            break;
                        }
                        site = new Site(ctx, cave, footprint, PlanFoothillSoil(ctx, flanks), plants, chests, moves);
                        try
                        {
                            if (!TryBuild(site, progress, out string failure)) { Miss("construction", failure); continue; }
                        }
                        catch (Exception exception)
                        {
                            Miss("construction exception", exception.Message);
                            ModContent.GetInstance<Luxcinder>().Logger.Warn($"[OlympusRange] Candidate at {region.StartX} failed and was rolled back. Trying another safe site.", exception);
                            continue;
                        }
                        Publish(site);
                        pendingAudit = (site, Fingerprint(site));
                    }
                    foreach (var move in site.IslandMoves)
                        ModContent.GetInstance<Luxcinder>().Logger.Info($"[OlympusRange] Relocated sky island {move.Island.Bounds} to {move.Destination}; chests={move.Chests.Length}.");
                    ModContent.GetInstance<Luxcinder>().Logger.Info($"[OlympusRange] Complete seed={seed} range={region.StartX}..{region.EndX} " +
                        $"width={width}/{settings.RegionWidth} forced={lastResort} score={choice.Cost} lift={lift} tier={choice.Tier} borrowedColumns={choice.LeftToe}+{choice.RightToe} extension={choice.Extension} " +
                        $"looseChests={chests.Count} rehoused={site.RehousedChests} " +
                        $"transplantedNightglow={site.Plants.Count} base={ctx.BaseSurfaceY} peaks={ctx.LeftPeak},{ctx.RightPeak} saddle={region.CenterX} terrainFit={fitTerrain} rootCave={!surfaceOnly} followPeaks={followPeaks} easternReturn={easternReturn} caveOffset=({horizontal},{depth}) nativeBands={string.Join(" ", survey.Bands.Where(b => b.First <= region.EndX && b.Last >= region.StartX))}.");
                    return true;
                }
            }
            return false;
        }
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
        candidate = new(left, a, b, tier, extension, cost, HashLattice((uint)seed ^ (uint)left * 2654435761u));
        return true;
    }

    private static int ToeRise(int distance, int tier) => Math.Min(tier == 1 ? 8 : 6, distance / 3);

    private static IEnumerable<LayoutChoice> Layouts(List<Candidate> candidates, int width, int? align)
    {
        var ranked = candidates.OrderBy(c => align is int x ? Math.Abs(c.Left + width / 2 - x) : 0).ThenBy(c => c.Tier).ThenBy(c => c.Extension).ThenBy(c => c.Cost).ThenBy(c => c.Tie);
        int[] offsets = { 0, -width / 12, width / 12, -width / 6, width / 6, -width / 5, width / 5 };
        // Exhaust each habitat tier before borrowing from a more sensitive biome.
        foreach (var group in ranked.GroupBy(c => (c.Tier, c.Extension)))
        {
            foreach (var candidate in group)
                foreach (var peaks in PeakOffsets)
                    yield return new(candidate, 0, peaks, false);
            foreach (var candidate in group)
                foreach (int saddle in offsets)
                    yield return new(candidate, saddle, Point.Zero, true);
        }
    }

    private static bool FindClearSummits(OlympusRangeContext ctx, PlacementSurvey survey, bool adaptShoulders)
    {
        var valley = ctx.ValleyProfile;
        int margin = adaptShoulders ? Math.Max(22, ctx.Region.Width / 24) : Math.Max(28, ctx.Region.Width / 20);
        int headroom = adaptShoulders ? 3 : SummitRadius * MaxApproachRise;
        int peakY = Math.Min(ctx.Settings.PeakTargetY, ctx.BaseSurfaceY - 30);
        int rightY = peakY + (int)Math.Round((ctx.BaseSurfaceY - peakY) * (1f - ctx.Settings.RightPeakHeightFactor));
        ctx.LeftPeak = Nearest(ctx.LeftPeak, ctx.Region.StartX + margin, valley.Bounds.Left - margin, peakY);
        ctx.RightPeak = Nearest(ctx.RightPeak, valley.Bounds.Right + margin, ctx.Region.EndX - margin, rightY);
        return ctx.LeftPeak >= 0 && ctx.RightPeak >= 0;

        int Nearest(int preferred, int start, int end, int height)
        {
            int closest = -1, distance = int.MaxValue;
            for (int x = start; x <= end; x++)
                if (Math.Abs(x - preferred) < distance && survey.MinimumSlopeY[x] <= height - headroom)
                {
                    closest = x;
                    distance = Math.Abs(x - preferred);
                }
            return closest;
        }
    }

    private static bool FitMountainSlopes(OlympusRangeContext ctx, PlacementSurvey survey, bool adaptShoulders)
    {
        int crown = adaptShoulders ? 2 : SummitRadius;
        int west = ctx.LeftPeak - crown, east = ctx.RightPeak + crown;
        for (int x = west; x <= east; x++)
        {
            int i = x - ctx.Region.StartX;
            int target = ctx.MountainSurfaceTargets[i];
            int minimum = Math.Min(ctx.SurfaceCache[i], survey.MinimumSlopeY[x]);
            if (!survey.NativeLandings[x] && target >= minimum) continue;
            if (!adaptShoulders || x <= ctx.LeftPeak + crown || x >= ctx.RightPeak - crown) return false;
            // Keep the courtyard and both cave mouths at their designed height. Their actual
            // air and foundations are checked in SurfaceFootprint, including the gap to the island.
            if (x >= ctx.ValleyProfile.Bounds.Left - 3 && x <= ctx.ValleyProfile.Bounds.Right + 3) continue;
            // Follow the graded clearance under the overhang, leaving occupied landings intact.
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
                int fitted = Math.Min(ground, Math.Max(target, survey.MinimumSlopeY[x]));
                if (survey.NativeLandings[x]) landing = x;
                // Once the hillside meets an occupied landing, continue outward as a
                // low foothill so a surface chest or tree is still approachable from the plains.
                if (landing is int anchor)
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

    private static IEnumerable<(int Horizontal, int Depth, bool FollowPeaks, bool EasternReturn)> CaveLayouts(bool fitTerrain, bool adaptShoulders)
    {
        for (int route = 0; route <= (adaptShoulders ? 1 : 0); route++)
            foreach (int horizontal in FittedCaveOffsets)
            {
                foreach (int depth in CaveOffsets) yield return (horizontal, depth, false, route == 1);
                if (!fitTerrain) break;
                foreach (int depth in CaveOffsets) yield return (horizontal, depth, true, route == 1);
            }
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
    private static int SurfaceBottom(OlympusRangeContext ctx, int i) => ctx.SurfaceCache[i] + (Borrowed(ctx, i) ? -1 : 2);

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
                if (!toe && !survey.RetainToe(x) && (!fitTerrain || !survey.NativeLandings[x]) &&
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
            yield return new(x, bottom + 3, ctx.MountainSurfaceTargets[x - ctx.Region.StartX] - 1);
        }
    }

    private static bool HasMountainShell(OlympusRangeContext ctx, CavePlan plan)
    {
        foreach (Point p in plan.Layout.Air)
        {
            if (p.X - 2 < ctx.Region.StartX || p.X + 2 > ctx.Region.EndX) return false;
            if (Math.Abs(p.X - plan.Mouths.LeftMouth.X) > 20 && Math.Abs(p.X - plan.Mouths.RightMouth.X) > 20 &&
                p.Y < ctx.MountainSurfaceTargets[p.X - ctx.Region.StartX] + 6) return false;
        }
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

    private static bool TryBuild(Site site, GenerationProgress progress, out string failure)
    {
        var ctx = site.Terrain;
        // Tile is a handle. Store independent copies and restore only these columns and newly allocated chest slots.
        var old = new FangArenaTileSnapshot[site.Footprint.Sum(c => c.Bottom - c.Top + 1)];
        var chests = (Chest[])Main.chest.Clone();
        int index = 0;
        foreach (var c in site.Footprint)
            for (int y = c.Top; y <= c.Bottom; y++) old[index++] = new(Main.tile[c.X, y]);
        var transfers = site.IslandMoves.Select(move => new IslandTransfer(move)).ToArray();
        bool valid = false;
        _context = ctx;
        RootCaveCells.Clear();
        try
        {
            foreach (var transfer in transfers) transfer.Apply();
            foreach (var chest in site.Chests) chest.Remove();
            for (int i = 0; i < ctx.Region.Width; i++) BuildColumn(ctx, i);
            foreach (var edge in site.Edges) edge.Refresh(initial: true);
            PopulateMountainMinerals(ctx);
            DecorateFoothills(ctx, site.Edges);
            BuildMountainEcology(ctx.Region, ctx.BaseSurfaceY, ctx.Settings);
            SetProgress(progress, ValleyProgressText);
            DecorateSacredValley(ctx.ValleyProfile);
            PlaceAncientDeepLightPortalInValley(ctx.ValleyProfile);
            if (site.Cave is { } cave)
            {
                // Build a continuous shell even where a planned tunnel crosses a natural cavern.
                foreach (var c in Merge(CaveFootprint(cave)))
                    for (int y = Math.Max(c.Top, ctx.MountainSurfaceTargets[c.X - ctx.Region.StartX]); y <= c.Bottom; y++)
                        if (!Main.tile[c.X, y].HasTile) SetTile(c.X, y, TileID.Stone);
                ctx.CaveTop = cave.Layout.Air.Min(p => p.Y);
                ctx.CaveBottom = cave.Layout.Air.Max(p => p.Y);
                BuildRootCave(ctx, cave);
            }
            SetProgress(progress, TempleProgressText);
            BuildTempleSanctuaryIsland(ctx.TempleProfile);
            TryPlaceSpeechlessSeaRuins(ctx.TempleProfile);
            if (!TransplantForestPlants(site)) { failure = "no viable ground for Remnants Nightglow"; return false; }
            foreach (var chest in site.Chests)
                if (chest.TryRehouse(ctx)) site.RehousedChests++;
            index = 0;
            foreach (var c in site.Footprint)
                for (int y = c.Top; y <= c.Bottom; y++)
                {
                    var previous = old[index++];
                    Tile tile = Main.tile[c.X, y];
                    if (previous.HasTile != tile.HasTile || tile.HasTile && previous.TileType != tile.TileType)
                    {
                        if (tile.HasTile && !Main.tileFrameImportant[tile.TileType]) WorldGen.TileFrame(c.X, y, noBreak: true);
                        Framing.WallFrame(c.X, y);
                    }
                }
            valid = Complete(site, out failure);
            return valid;
        }
        finally
        {
            if (!valid)
            {
                index = 0;
                foreach (var c in site.Footprint)
                    for (int y = c.Top; y <= c.Bottom; y++) old[index++].Restore(Main.tile[c.X, y]);
                foreach (var transfer in transfers) transfer.Rollback();
                Array.Copy(chests, Main.chest, chests.Length);
                RootCaveCells.Clear();
            }
        }
    }

    private static void BuildColumn(OlympusRangeContext ctx, int i)
    {
        int x = ctx.Region.StartX + i, target = ctx.MountainSurfaceTargets[i];
        if (ctx.NativeToe[i]) return;
        bool borrowed = Borrowed(ctx, i);
        if (!borrowed)
            for (int y = ctx.SurfaceAirTop[i]; y < target; y++)
            {
                Tile t = Main.tile[x, y];
                if (t.HasTile) t.ClearTile();
                t.WallType = WallID.None;
                t.LiquidAmount = 0;
            }
        for (int y = target; y <= SurfaceBottom(ctx, i); y++)
        {
            Tile tile = Main.tile[x, y];
            tile.ClearTile();
            bool snow = IsInSpaceLayer(target);
            ushort type = y == target && !snow ? TileID.Grass : SelectMountainBodyTile(x, y, target, snow, ctx.Settings);
            SetTile(x, y, type);
            tile.WallType = SelectMountainBodyWall(x, y, target);
        }
    }

    private static bool TreeFits(int x, int floor, int clearance)
    {
        var c = _context;
        bool island = floor < c.ValleyProfile.TopY && Math.Abs(x - c.Region.CenterX) <= c.TempleProfile.IslandHalfWidth;
        for (int dx = -4; dx <= 4; dx++)
        {
            int i = x + dx - c.Region.StartX;
            if ((uint)i >= c.Region.Width || Borrowed(c, i) || c.NativeToe[i]) return false;
            int top = island ? c.IslandAirTop[i] : c.SurfaceAirTop[i];
            if (top == 0 || top > floor - Math.Max(32, clearance + 3)) return false;
            if (!island && c.SurfaceCache[i] + 2 < floor + 2) return false;
        }
        return true;
    }

    private static void PlaceMountainOre(int x, int y, double strength, int steps, ushort type)
    {
        var ctx = _context;
        for (int step = 0; step < steps; step++)
        {
            int radius = Math.Max(1, (int)strength / 2);
            for (int dx = -radius; dx <= radius; dx++)
                for (int dy = -radius; dy <= radius; dy++)
                {
                    int ix = x + dx - ctx.Region.StartX, cy = y + dy;
                    if ((uint)ix >= ctx.Region.Width || Borrowed(ctx, ix) || dx * dx + dy * dy > radius * radius ||
                        cy <= ctx.MountainSurfaceTargets[ix] + 6 || cy >= ctx.SurfaceCache[ix]) continue;
                    if (Main.tile[x + dx, cy].TileType == TileID.Stone) SetTile(x + dx, cy, type);
                }
            x += WorldGen.genRand.Next(-1, 2);
            y += WorldGen.genRand.Next(-1, 2);
        }
    }

    private static bool Complete(Site site, out string failure)
    {
        var ctx = site.Terrain;
        foreach (var (id, top) in site.Ruins())
            if (!RuinsBuildingPlacement.IsCompleteSite(RuinsBuildingShared.GetInfo(id), top)) { failure = $"{id} {top}"; return false; }
        var portal = site.Portal;
        for (int x = 0; x < AncientDeepLightPortalShared.Width; x++)
            for (int y = 0; y < AncientDeepLightPortalShared.Height; y++)
                if (!AncientDeepLightPortalShared.TryGetTopLeft(portal.X + x, portal.Y + y, AncientDeepLightPortalShared.BrokenTileType, out Point found) ||
                    found != portal) { failure = $"valley portal {portal}"; return false; }
        for (int i = 0; i < ctx.Region.Width; i++)
        {
            int x = ctx.Region.StartX + i;
            if (ctx.NativeToe[i]) continue;
            if (site.Cave is { } cave && (Math.Abs(x - cave.Mouths.LeftMouth.X) <= 12 || Math.Abs(x - cave.Mouths.RightMouth.X) <= 12)) continue;
            for (int y = ctx.MountainSurfaceTargets[i]; y <= SurfaceBottom(ctx, i); y++)
            {
                Tile tile = Main.tile[x, y];
                if ((!tile.HasTile || !Main.tileSolid[tile.TileType]) && site.Cave?.Layout.Air.Contains(new(x, y)) != true)
                { failure = $"mountain shell ({x},{y})"; return false; }
            }
        }
        foreach (int x in Enumerable.Range(ctx.TempleProfile.Bounds.Left, ctx.TempleProfile.Bounds.Right - ctx.TempleProfile.Bounds.Left + 1))
        {
            GetSanctuaryIslandColumn(ctx.TempleProfile, x, out int roof, out int bottom);
            for (int y = roof; y <= bottom; y++)
                if (!WorldGen.SolidTile(x, y)) { failure = $"sanctuary island ({x},{y})"; return false; }
        }
        if (site.Cave != null && !Connected(site.Cave)) { failure = $"root cave entrances or halls disconnected at {ctx.Region.CenterX}"; return false; }
        failure = "";
        return true;
    }

    private static bool Connected(CavePlan cave)
    {
        // Each node is a two-wide, three-high player clearance. Water, ropes, furniture and platforms are traversable.
        bool Open(Point pos)
        {
            if (!cave.Layout.Air.Contains(pos)) return false;
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 3; dy++)
                {
                    Tile tile = Main.tile[pos.X + dx, pos.Y - dy];
                    if (tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType]) return false;
                }
            return true;
        }
        var seen = new HashSet<Point>();
        var queue = new Queue<Point>();
        Point start = cave.Statue.Floor - new Point(0, 2);
        if (!Open(start)) return false;
        queue.Enqueue(start);
        seen.Add(start);
        while (queue.TryDequeue(out Point p))
            foreach (Point delta in Neighbors)
            {
                Point next = p + delta;
                if (!seen.Contains(next) && Open(next)) { seen.Add(next); queue.Enqueue(next); }
            }
        return seen.Contains(cave.Gate.Floor - new Point(0, 2)) && Reaches(cave.Mouths.LeftMouth) && Reaches(cave.Mouths.RightMouth);

        bool Reaches(Point mouth) => seen.Any(p => Math.Abs(p.X - mouth.X) <= 3 && p.Y >= mouth.Y - 5 && p.Y <= mouth.Y + 1);
    }

    private static ulong Fingerprint(Site site)
    {
        ulong hash = 14695981039346656037ul;
        foreach (var c in site.Footprint)
            for (int y = c.Top; y <= c.Bottom; y++)
            {
                Tile tile = Main.tile[c.X, y];
                ulong material = tile.HasTile ? (uint)tile.TileType + 1u : 0u;
                hash = unchecked((hash ^ (material | ((ulong)tile.WallType << 17) | ((ulong)tile.LiquidAmount << 33))) * 1099511628211ul);
            }
        return hash;
    }

    private static void Publish(Site site)
    {
        var c = site.Terrain;
        OlympusRangeWorldSystem.SetRegion(c.Region.StartX, c.Region.EndX);
        OlympusRangeWorldSystem.SetPeakY(c.MountainSurfaceTargets.Min());
        OlympusRangeWorldSystem.SetRangeBaseY(c.BaseSurfaceY);
        OlympusRangeWorldSystem.SetPeakSpan(c.LeftPeak, c.RightPeak);
        var t = c.TempleProfile;
        OlympusRangeWorldSystem.SetTempleBounds(t.Bounds.Left, t.Bounds.Right, Math.Min(t.Bounds.Top, t.PlateauTopY - SpeechlessSeaRuins.TileHeight), t.Bounds.Bottom);
        if (site.Cave != null) UpdateRootCaveBounds();
        OlympusFoothills.Attach(site.Edges);
        foreach (var (id, top) in site.Ruins()) RuinsRestorationWorldSystem.RegisterGeneratedSite(id, top);
        LuxcinderWorld.ancientDeepLightPortalHasTopLeft = true;
        LuxcinderWorld.ancientDeepLightPortalTopLeftX = site.Portal.X;
        LuxcinderWorld.ancientDeepLightPortalTopLeftY = site.Portal.Y;
        foreach (var span in site.Footprint) GenVars.structures.AddProtectedStructure(span.Area);
        foreach (var move in site.IslandMoves) GenVars.structures.AddProtectedStructure(move.Destination, IslandClearance);
    }

    private static void BuildMissingRuins(int seed)
    {
        var mod = ModContent.GetInstance<Luxcinder>();
        var area = new Rectangle(80, Math.Max(20, (int)Main.worldSurface - 95),
            Main.maxTilesX - 160, Main.UnderworldLayer - 16 - Math.Max(20, (int)Main.worldSurface - 95));
        if (area.Height <= 0) return;
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            var info = RuinsBuildingShared.GetInfo(id);
            if (RuinsRestorationWorldSystem.TryGetSite(id, out var site) && RuinsBuildingPlacement.IsCompleteSite(info, site.TopLeft))
                continue;
            var survey = new FinalStructurePlacement(area);
            Rectangle footprint = new(-12, -6, info.Width + 24, info.Height + 12);
            int preferredX = (int)(HashLattice(unchecked((uint)seed + (uint)id)) % (uint)(Main.maxTilesX / 2)) + Main.maxTilesX / 4;
            if (OlympusRangeWorldSystem.TryGetRegion(out int left, out int right))
                preferredX = left + (right - left) * (id == RuinsSiteId.AncientRomanGate ? 3 : 1) / 4;
            Point target = new(preferredX, id == RuinsSiteId.SpeechlessSeaRuins
                ? (int)Main.worldSurface - info.Height : (int)Main.rockLayer);
            bool placed = false;
            foreach (Point top in survey.Find(footprint, target).Take(16))
            {
                var room = footprint;
                room.Offset(top);
                if (!FinalStructurePlacement.TryBuild(mod, "OlympusRuins", [room], () =>
                {
                    for (int x = room.Left + 3; x < room.Right - 3; x++)
                        for (int y = room.Top + 3; y <= top.Y + info.Height + 1; y++)
                        {
                            Tile tile = Main.tile[x, y];
                            FangArenaTileSnapshot.ClearNativeData(tile);
                            tile.WallType = WallID.CaveUnsafe;
                            if (y >= top.Y + info.Height) SetTile(x, y, TileID.StoneSlab);
                        }
                    if (!RuinsBuildingPlacement.TryPlacePreparedSite(id, top, register: false) || !RuinsBuildingPlacement.IsCompleteSite(info, top))
                        throw new InvalidOperationException($"Incomplete ruin {id} at {top}.");
                })) continue;
                GenVars.structures.AddProtectedStructure(room);
                RuinsRestorationWorldSystem.RegisterGeneratedSite(id, top);
                mod.Logger.Info($"[OlympusRuins] {id} placed in a standalone chamber at {top}.");
                placed = true;
                break;
            }
            if (!placed) mod.Logger.Warn($"[OlympusRuins] No safe chamber could be built for {id}.");
        }
    }
}
