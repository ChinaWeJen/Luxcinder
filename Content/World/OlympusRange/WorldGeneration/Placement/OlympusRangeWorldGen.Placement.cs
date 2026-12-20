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
    private readonly record struct Candidate(int Left, int LeftToe, int RightToe, int Tier, int Extension, int Cost, uint Tie);
    private readonly record struct LayoutChoice(Candidate Site, int SaddleOffset, Point PeakOffset);
    private readonly record struct CaveChoice(int Horizontal, int Depth, bool FollowPeaks, bool EasternReturn,
        int WestExtension = 0, bool Compact = false);
    private readonly record struct Column(int X, int Top, int Bottom)
    {
        internal Rectangle Area => new(X, Top, 1, Bottom - Top + 1);
    }

    private sealed record Site(OlympusRangeContext Terrain, CavePlan Cave, CoastalStatueSite CoastalStatue, Column[] Footprint, OlympusFoothills.Edge[] Edges,
        List<ForestPlant> Plants, List<LooseChest> Chests, List<IslandMove> IslandMoves, Column[] TrailRopes, AncientPassage[] Passages,
        OlympusMinorRuins.Site[] MinorRuins)
    {
        internal int RehousedChests { get; set; }
        internal Point Portal => new(Terrain.Region.CenterX - AncientDeepLightPortalShared.OriginX,
            ComputePortalFoundationProfile(Terrain.ValleyProfile).TopY - AncientDeepLightPortalShared.Height);
        internal IEnumerable<(RuinsSiteId Id, Point TopLeft)> Ruins()
        {
            if (CoastalStatue != null)
                yield return (RuinsSiteId.FateEntrustedStatue, CoastalStatue.TopLeft);
            if (Cave != null)
            {
                if (!Terrain.Settings.IslandRange)
                    yield return (RuinsSiteId.FateEntrustedStatue, Cave.WestHall.Floor - new Point(FateEntrustedStatue.TileWidth / 2, FateEntrustedStatue.TileHeight));
                yield return (RuinsSiteId.AncientRomanGate, Cave.Gate.Floor - new Point(AncientRomanGate.TileWidth / 2, AncientRomanGate.TileHeight));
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

        bool extend = OlympusMainWorld.BeginGeneration();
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
                if (extend) OlympusMainWorld.JoinOcean();
                Build("OlympusEastHarbor", OlympusShoreRuins.BuildMainland);
                Build("JungleObservatory", BuildObservatory);
                Build("ShimmerSluice", () => ModContent.GetInstance<ShimmerSluice.ShimmerSluiceWorldGen>().BuildFinal());
                Build("SnowfieldRefuge", () => ModContent.GetInstance<SnowfieldRefuge.SnowfieldRefugeWorldGen>().BuildFinal());
                Build("SunkenSanctum", SunkenSanctumWorldGen.Build);
                Build("CustomRuins", () => CustomRuinWorldGen.Build(ModContent.GetInstance<Luxcinder>(), seed));
                Build("ShimmerSluiceIntegrity", ShimmerSluice.ShimmerSluiceWorldGen.RestoreBuiltBlocks);
                if (extend) OlympusMainWorld.AppendIsland(progress);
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
            OlympusMainWorld.EndGeneration();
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

    internal static void GenerateIslandRange(int seed, GenerationProgress progress, int first, int last, int valleyCenter)
    {
        Reset();
        BeginCollecting();
        bool gen = WorldGen.gen, quiet = WorldGen.noTileActions;
        try
        {
            WorldGen.gen = WorldGen.noTileActions = true;
            OlympusRangeActive = true;
            SetProgress(progress, OlympusIsland.GenerationMessage(OlympusIslandRegion.TwinSnowPeaks));
            SelectAndBuild(seed, progress, [], new OlympusRangeRegion(first, last, valleyCenter - first - (last - first + 1) / 2));
            if (!OlympusRangeWorldSystem.TryGetRegion(out _, out _))
                throw new InvalidOperationException("The Olympus island generation did not publish a mountain range.");
            SetProgress(progress, OlympusIsland.GenerationMessage(OlympusIslandRegion.UndergroundCaverns));
            ModContent.GetInstance<MuseLibrary.MuseLibraryWorld>().BuildAtOlympus(valleyCenter);
            if (!MuseLibrary.MuseLibraryWorld.Origin.HasValue)
                throw new InvalidOperationException("The Olympus island generation did not place the Muse Library below the valley.");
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
        foreach (var ruin in site.MinorRuins) OlympusIslandExplorationWorld.Record(ruin.Type, ruin.Floor);
        foreach (var span in site.Footprint) GenVars.structures.AddProtectedStructure(span.Area);
        foreach (var move in site.IslandMoves) GenVars.structures.AddProtectedStructure(move.Destination, IslandClearance);
    }

    private static void RecordPortal(Point topLeft)
    {
        LuxcinderWorld.ancientDeepLightPortalHasTopLeft = true;
        LuxcinderWorld.ancientDeepLightPortalTopLeftX = topLeft.X;
        LuxcinderWorld.ancientDeepLightPortalTopLeftY = topLeft.Y;
    }
}
