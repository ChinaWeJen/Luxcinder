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
    private readonly record struct LayoutChoice(Candidate Site, int SaddleOffset, Point PeakOffset);
    private readonly record struct CaveChoice(int Horizontal, int Depth, bool FollowPeaks, bool EasternReturn,
        int WestExtension = 0, bool Compact = false);
    private readonly record struct Column(int X, int Top, int Bottom)
    {
        internal Rectangle Area => new(X, Top, 1, Bottom - Top + 1);
    }

    private sealed record Site(OlympusRangeContext Terrain, CavePlan Cave, Column[] Footprint, OlympusFoothills.Edge[] Edges,
        List<ForestPlant> Plants, List<LooseChest> Chests, List<IslandMove> IslandMoves, Column[] TrailRopes, AncientPassage Passage)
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
    private static readonly int[] WestCaveExtensions = { 64, 48, 32, 16 };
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
                Build("JungleObservatory", BuildObservatory);
                Build("ShimmerSluice", () => ModContent.GetInstance<ShimmerSluice.ShimmerSluiceWorldGen>().BuildFinal());
                Build("SnowfieldRefuge", () => ModContent.GetInstance<SnowfieldRefuge.SnowfieldRefugeWorldGen>().BuildFinal());
                Build("SunkenSanctum", SunkenSanctumWorldGen.Build);
                Build("CustomRuins", () => CustomRuinWorldGen.Build(ModContent.GetInstance<Luxcinder>(), seed));
                Build("ShimmerSluiceIntegrity", ShimmerSluice.ShimmerSluiceWorldGen.RestoreBuiltBlocks);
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

        static void BuildObservatory() => ModContent.GetInstance<JungleObservatory.JungleObservatoryWorldGen>().BuildFinal();

        void Build(string name, Action action)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try { action(); }
            catch (Exception exception)
            {
                ModContent.GetInstance<Luxcinder>().Logger.Warn($"[{name}] Final world generation failed for seed {seed}.", exception);
            }
            finally
            {
                if (watch.ElapsedMilliseconds >= 200)
                    ModContent.GetInstance<Luxcinder>().Logger.Info($"[WorldGen] PostGen {name}: {watch.ElapsedMilliseconds}ms");
            }
        }
    }

    internal static void GenerateIslandRange(int seed, GenerationProgress progress, int first, int last)
    {
        Reset();
        BeginCollecting();
        bool gen = WorldGen.gen, quiet = WorldGen.noTileActions;
        try
        {
            WorldGen.gen = WorldGen.noTileActions = true;
            OlympusRangeActive = true;
            SetProgress(progress, OlympusIsland.GenerationMessage(OlympusIslandRegion.TwinSnowPeaks));
            SelectAndBuild(seed, progress, [], new OlympusRangeRegion(first, last));
            if (!OlympusRangeWorldSystem.TryGetRegion(out _, out _))
                throw new InvalidOperationException("The Olympus island generation did not publish a mountain range.");
            SetProgress(progress, OlympusIsland.GenerationMessage(OlympusIslandRegion.PortalValley));
            BuildMissingPortal();
            SetProgress(progress, OlympusIsland.GenerationMessage(OlympusIslandRegion.UndergroundCaverns));
            ModContent.GetInstance<MuseLibrary.MuseLibraryWorld>().BuildAtOlympus();
            BuildMissingRuins(seed);
        }
        finally
        {
            WorldGen.gen = gen;
            WorldGen.noTileActions = quiet;
            OlympusRangeActive = false;
            _context = null;
            RootCaveCells.Clear();
            EndCollecting();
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
            var caveOptions = surfaceOnly ? [default] : CaveLayouts(fitTerrain, compactCave).ToArray();
            if (profile.JungleRange)
                caveOptions = [..caveOptions, ..CaveLayouts(fitTerrain, compact: true).Select(choice => choice with { Compact = true })];
            if (fitTerrain) survey.MeasureSlopeClearance(profile.JungleRange);
            foreach (var (choice, saddleOffset, offset) in Layouts(candidates, profile, deepAlignments, fitTerrain))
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
                var surface = SurfaceFootprint(ctx, survey, fitTerrain).ToArray();
                if (!Fits(surface, survey, out Point hit))
                {
                    Reject("surface/sky obstruction", survey.Describe(hit), hit);
                    continue;
                }
                var trail = profile.JungleRange ? PlanJungleTrail(ctx, survey) : [];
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
                    var passage = PlanAncientPassage(ctx, cave, survey);
                    var spans = surface.Concat(trail);
                    if (cave != null) spans = spans.Concat(CaveFootprint(cave));
                    if (passage != null) spans = spans.Concat(passage.Footprint);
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
                        site = new Site(ctx, cave, footprint, profile.JungleRange ? [] : PlanFoothillSoil(ctx, flanks), plants, chests, moves, trail, passage);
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
                    if (passage != null)
                        ModContent.GetInstance<Luxcinder>().Logger.Info($"[OlympusRange] Ancient Passage seed={seed} west={passage.Start},{passage.Slices[0].Floor} valley={passage.End},{passage.Slices[^1].Floor} inscription={passage.Inscription}.");
                    else
                        ModContent.GetInstance<Luxcinder>().Logger.Warn($"[OlympusRange] No clear Ancient Passage between the western slope and the valley for seed {seed}.");
                    ModContent.GetInstance<Luxcinder>().Logger.Info($"[OlympusRange] Complete seed={seed} range={region.StartX}..{region.EndX} " +
                        $"width={width}/{settings.RegionWidth} phase={phase} forced={survey.Forced} score={choice.Cost} lift={lift} tier={choice.Tier} borrowedColumns={choice.LeftToe}+{choice.RightToe} extension={choice.Extension} " +
                        $"looseChests={chests.Count} rehoused={site.RehousedChests} trailRopes={trail.Length} " +
                        $"transplantedNightglow={site.Plants.Count} base={ctx.BaseSurfaceY} peaks={ctx.LeftPeak},{ctx.RightPeak} saddle={region.CenterX} terrainFit={fitTerrain} rootCave={!surfaceOnly} followPeaks={followPeaks} easternReturn={easternReturn} caveOffset=({horizontal},{depth}) " +
                        $"westExtension={westExtension} statue={cave?.Statue.Floor} basin={cave?.Basin.Floor} " +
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
        IReadOnlyList<int> alignments, bool fitTerrain)
    {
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
            if (ctx.Settings.IslandRange)
                SetProgress(progress, OlympusIsland.GenerationMessage(OlympusIslandRegion.TwinSnowPeaks));
            for (int i = 0; i < ctx.Region.Width; i++) BuildColumn(ctx, i);
            foreach (var rope in site.TrailRopes)
                for (int y = rope.Top; y <= rope.Bottom; y++)
                    if (!WorldGen.SolidTile(rope.X, y))
                        SetTile(rope.X, y, TileID.Rope);
            foreach (var edge in site.Edges) edge.Refresh(initial: true);
            PopulateMountainMinerals(ctx);
            DecorateFoothills(ctx, site.Edges);
            BuildMountainEcology(ctx.Region, ctx.BaseSurfaceY, ctx.Settings);
            SetProgress(progress, ctx.Settings.IslandRange
                ? OlympusIsland.GenerationMessage(OlympusIslandRegion.PortalValley)
                : ValleyProgressText);
            if (!ctx.Settings.IslandRange) DecorateSacredValley(ctx.ValleyProfile);
            PlaceAncientDeepLightPortalInValley(ctx.ValleyProfile);
            if (site.Cave is { } cave)
            {
                if (ctx.Settings.IslandRange)
                    SetProgress(progress, OlympusIsland.GenerationMessage(OlympusIslandRegion.UndergroundCaverns));
                // Build a continuous shell even where a planned tunnel crosses a natural cavern.
                foreach (var c in Merge(CaveFootprint(cave)))
                    for (int y = Math.Max(c.Top, ctx.MountainSurfaceTargets[c.X - ctx.Region.StartX]); y <= c.Bottom; y++)
                        if (!Main.tile[c.X, y].HasTile) SetTile(c.X, y, TileID.Stone);
                ctx.CaveTop = cave.Layout.Air.Min(p => p.Y);
                ctx.CaveBottom = cave.Layout.Air.Max(p => p.Y);
                BuildRootCave(ctx, cave);
            }
            if (site.Passage is { } passage) BuildAncientPassage(passage);
            SetProgress(progress, ctx.Settings.IslandRange
                ? OlympusIsland.GenerationMessage(OlympusIslandRegion.SkyRuins)
                : TempleProgressText);
            BuildTempleSanctuaryIsland(ctx.TempleProfile);
            TryPlaceSpeechlessSeaRuins(ctx.TempleProfile);
            if (!TransplantForestPlants(site)) { failure = "no viable ground for Remnants Nightglow"; return false; }
            foreach (var chest in site.Chests)
                if (chest.TryRehouse(ctx)) site.RehousedChests++;
            if (ctx.Settings.IslandRange) GrowIslandValley(site);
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
            ushort type = ctx.Settings.IslandRange && !InSacredValley(ctx, x)
                ? IslandRidgeTile(ctx, i, y)
                : ctx.Settings.JungleRange && !InSacredValley(ctx, x)
                ? JungleRangeTile(ctx, i, y)
                : y == target && !snow ? TileID.Grass : SelectMountainBodyTile(x, y, target, snow, ctx.Settings);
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
        if (!HasCompleteBrokenPortal(portal)) { failure = $"valley portal {portal}"; return false; }
        for (int i = 0; i < ctx.Region.Width; i++)
        {
            int x = ctx.Region.StartX + i;
            if (ctx.NativeToe[i]) continue;
            if (site.Cave is { } cave && (Math.Abs(x - cave.Mouths.LeftMouth.X) <= 12 || Math.Abs(x - cave.Mouths.RightMouth.X) <= 12)) continue;
            for (int y = ctx.MountainSurfaceTargets[i]; y <= SurfaceBottom(ctx, i); y++)
            {
                Tile tile = Main.tile[x, y];
                if ((!tile.HasTile || !Main.tileSolid[tile.TileType]) && site.Cave?.Layout.Air.Contains(new(x, y)) != true &&
                    site.Passage?.Carves(x, y) != true)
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
        if (site.Passage != null && !CompleteAncientPassage(site.Passage, out failure)) return false;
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
        return ReachesRoom(cave.Gate) && ReachesRoom(cave.Crossing) && ReachesRoom(cave.Basin) && ReachesRoom(cave.Cache) &&
            Reaches(cave.Mouths.LeftMouth) && Reaches(cave.Mouths.RightMouth);

        bool ReachesRoom(CaveRoom room) => seen.Any(p => Math.Abs(p.X - room.Floor.X) <= room.HalfWidth / 2 &&
            p.Y >= room.Floor.Y - room.Height / 2 && p.Y < room.Floor.Y);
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
        RecordPortal(site.Portal);
        foreach (var span in site.Footprint) GenVars.structures.AddProtectedStructure(span.Area);
        foreach (var move in site.IslandMoves) GenVars.structures.AddProtectedStructure(move.Destination, IslandClearance);
    }

    private static bool HasCompleteBrokenPortal(Point topLeft)
    {
        for (int x = 0; x < AncientDeepLightPortalShared.Width; x++)
            for (int y = 0; y < AncientDeepLightPortalShared.Height; y++)
                if (!AncientDeepLightPortalShared.TryGetTopLeft(topLeft.X + x, topLeft.Y + y,
                        AncientDeepLightPortalShared.BrokenTileType, out Point found) || found != topLeft)
                    return false;
        return true;
    }

    private static void RecordPortal(Point topLeft)
    {
        LuxcinderWorld.ancientDeepLightPortalHasTopLeft = true;
        LuxcinderWorld.ancientDeepLightPortalTopLeftX = topLeft.X;
        LuxcinderWorld.ancientDeepLightPortalTopLeftY = topLeft.Y;
    }

    private static void BuildMissingPortal()
    {
        if (LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int x, out int y) &&
            HasCompleteBrokenPortal(new Point(x, y)))
            return;

        var mod = ModContent.GetInstance<Luxcinder>();
        const int apron = 9;
        const int foundation = 3;
        int height = AncientDeepLightPortalShared.Height;
        int west = AncientDeepLightPortalShared.OriginX + apron;
        int width = AncientDeepLightPortalShared.Width + 2 * apron;
        var bounds = new Rectangle(80, 12, Main.maxTilesX - 160,
            Math.Min(Main.UnderworldLayer - 12, (int)Main.worldSurface + 86) - 12);
        var survey = new FinalStructurePlacement(bounds, (_, tile) =>
            FinalStructurePlacement.IsImportant(tile) || tile.LiquidAmount >= 64);
        var footprint = new Rectangle(-west, -height - 2, width, height + 2 + foundation);
        foreach (Point floor in survey.Find(footprint, new Point(Main.spawnTileX, Main.spawnTileY), FindAccessibleSurface).Take(24))
        {
            Rectangle terrace = footprint;
            terrace.Offset(floor);
            Point portal = new(floor.X - AncientDeepLightPortalShared.OriginX, floor.Y - height);
            if (!FinalStructurePlacement.TryBuild(mod, "OlympusPortal", [terrace], () =>
            {
                for (int tileX = terrace.Left; tileX < terrace.Right; tileX++)
                    for (int tileY = terrace.Top; tileY < terrace.Bottom; tileY++)
                    {
                        FangArenaTileSnapshot.ClearNativeData(Main.tile[tileX, tileY]);
                        if (tileY >= floor.Y)
                            SetTile(tileX, tileY, TileID.StoneSlab);
                    }
                if (!WorldGen.PlaceObject(floor.X, floor.Y - 1, AncientDeepLightPortalShared.BrokenTileType))
                    throw new InvalidOperationException($"Incomplete standalone portal at {portal}.");
                WorldGen.RangeFrame(terrace.Left - 1, terrace.Top - 1, terrace.Right + 1, terrace.Bottom + 1);
                if (!HasCompleteBrokenPortal(portal))
                    throw new InvalidOperationException($"Standalone portal did not survive framing at {portal}.");
            }))
                continue;

            GenVars.structures.AddProtectedStructure(terrace, 2);
            RecordPortal(portal);
            mod.Logger.Info($"[OlympusPortal] Standalone portal at {portal}.");
            return;
        }

        mod.Logger.Warn("[OlympusPortal] No safe accessible surface could be found for the standalone story portal.");

        int? FindAccessibleSurface(int center)
        {
            if (center - west - 2 < bounds.Left || center - west + width + 2 >= bounds.Right)
                return null;
            if (FinalStructurePlacement.SurfaceAt(center) is not int middle ||
                FinalStructurePlacement.SurfaceAt(center - west - 2) is not int left ||
                FinalStructurePlacement.SurfaceAt(center - west + width + 2) is not int right ||
                Math.Abs(left - middle) > 4 || Math.Abs(right - middle) > 4)
                return null;
            return Math.Min(middle, Math.Min(left, right));
        }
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
