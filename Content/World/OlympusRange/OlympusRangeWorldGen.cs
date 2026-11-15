using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.Utilities;
using Terraria.WorldBuilding;
using Terraria.Localization;
using Terraria.ModLoader;
using Luxcinder.Configs;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Tiles.Building.AncientPrayerHand;
using Luxcinder.Content.Tiles.Building.RuinsBuilding;
using Luxcinder;
namespace Luxcinder.Content.World.OlympusRange
{
    public static class OlympusRangeWorldGen
    {
        private const string OlympusRangeNameKey = "Mods.Luxcinder.WorldGen.OlympusRange.Name";
        private const string ProgressMountainsKey = "Mods.Luxcinder.WorldGen.OlympusRange.ProgressMountains";
        private const string ProgressValleyKey = "Mods.Luxcinder.WorldGen.OlympusRange.ProgressValley";
        private const string ProgressTempleKey = "Mods.Luxcinder.WorldGen.OlympusRange.ProgressTemple";

        private static string OlympusRangeName => GetLocalizedTextOrFallback(OlympusRangeNameKey, "Olympus Range");
        private static string MountainsProgressText => GetLocalizedTextOrFallback(ProgressMountainsKey, $"{OlympusRangeName} is rising.");
        private static string ValleyProgressText => GetLocalizedTextOrFallback(ProgressValleyKey, "A sacred cherry valley takes root between the rising peaks.");
        private static string TempleProgressText => GetLocalizedTextOrFallback(ProgressTempleKey, "A structure unseen descends from the cosmos onto Terraria.");
        private static volatile string _currentProgressText = MountainsProgressText;
        public static string OlympusRangeProgressText => _currentProgressText ?? MountainsProgressText;
        public static volatile bool OlympusRangeActive;

        private const string PassPrepareName = "Luxcinder_OlympusRange_Prepare";
        private const string PassMountainsName = "Luxcinder_OlympusRange_Mountains";
        private const string PassValleyName = "Luxcinder_OlympusRange_SacredValley";
        private const string PassTempleName = "Luxcinder_OlympusRange_Temple";
        private const string PassFinalCleanupName = "Luxcinder_OlympusRange_FinalCleanup";
        private const string PassValleyVegetationName = "Luxcinder_OlympusRange_ValleyVegetation";
        private const int PortalFoundationRiseTiles = 15;
        private const int DungeonAvoidMargin = 160;
        private const int DungeonFallbackHalfWidth = 90;

        private static OlympusRangeContext _context;
        private static bool _contextReady;
        private static readonly HashSet<Point> RootCaveCells = new();

        public static void Reset()
        {
            OlympusRangeActive = false;
            _contextReady = false;
            _context = null;
            RootCaveCells.Clear();
            _currentProgressText = MountainsProgressText;
        }

        public static void InsertTasks(List<GenPass> tasks, int insertIndex)
        {
            if (tasks == null)
                return;
            if (insertIndex < 0)
                return;
            if (insertIndex > tasks.Count)
                insertIndex = tasks.Count;

            Reset();
            tasks.Insert(insertIndex, new PassLegacy(PassPrepareName, GeneratePreparePass));
        }

        public static void InsertMountainPasses(List<GenPass> tasks, int insertIndex)
        {
            if (tasks == null)
                return;
            if (insertIndex < 0)
                return;
            if (insertIndex > tasks.Count)
                insertIndex = tasks.Count;

            tasks.Insert(insertIndex, new PassLegacy(PassMountainsName, GenerateMountainsPass));
        }

        public static void InsertCleanupPasses(List<GenPass> tasks)
        {
            if (tasks == null)
                return;
            if (tasks.Exists(pass => pass.Name == PassFinalCleanupName))
                return;

            int insertIndex = FindLastIndex(tasks, "Final Cleanup", "Final Cleanup 2", "Final Cleanup 3");
            bool hasVanillaFinalCleanup = insertIndex >= 0;
            if (!hasVanillaFinalCleanup)
                insertIndex = tasks.Count;

            tasks.Insert(insertIndex, new PassLegacy(PassValleyName, GenerateSacredValleyPass));
            tasks.Insert(insertIndex + 1, new PassLegacy(PassTempleName, GenerateTemplePass));
            tasks.Insert(insertIndex + 2, new PassLegacy(PassFinalCleanupName, GenerateFinalCleanupPass));

            int vegetationIndex = insertIndex + (hasVanillaFinalCleanup ? 4 : 3);
            tasks.Insert(vegetationIndex, new PassLegacy(PassValleyVegetationName, GenerateValleyVegetationPass));
        }

        private static void GeneratePreparePass(GenerationProgress progress, GameConfiguration configuration)
        {
            prayerHandSiteKnown = false;
            prayerHandTopLeft = Point.Zero;
            prayerHandFloorY = 0;
            RunOlympusPass(progress, MountainsProgressText, ReserveOlympusCore);
        }

        private static void GenerateMountainsPass(GenerationProgress progress, GameConfiguration configuration)
        {
            RunOlympusPass(progress, MountainsProgressText, context =>
            {
                BuildMountains(context.Region, context.SurfaceCache, context.BaseSurfaceY, context.Settings, context.MountainSurfaceTargets);
                context.RefreshSurfaceCache();
                BuildMountainEcology(context.Region, context.BaseSurfaceY, context.Settings);
                context.RefreshSurfaceCache();
                int peakY = FindHighestPeakY(context.Region);
                OlympusRangeWorldSystem.SetPeakY(peakY);
                OlympusRangeWorldSystem.SetRangeBaseY(context.BaseSurfaceY);
                ComputePeakSpan(context.Region, context.Settings, out int leftPeakX, out int rightPeakX);
                OlympusRangeWorldSystem.SetPeakSpan(leftPeakX, rightPeakX);
            });
        }

        private static void GenerateSacredValleyPass(GenerationProgress progress, GameConfiguration configuration)
        {
            RunOlympusPass(progress, ValleyProgressText, context =>
            {
                SacredValleyProfile preview = ComputeSacredValleyProfile(context.Region.CenterX, context.BaseSurfaceY, context.Settings);
                PreclearSacredValleyArea(preview);
                BuildSacredValleyPlain(preview);
                BuildSacredSaddleApproaches(context.Region, preview, context.BaseSurfaceY, context.Settings);
                SacredValleyProfile profile = preview;
                context.ValleyProfile = profile;
                context.HasValleyProfile = true;
                context.ValleyBounds = profile.Bounds;
                context.HasValleyBounds = true;
                EnforceForestAroundValley(profile, 200);
            });
        }

        private static void GenerateTemplePass(GenerationProgress progress, GameConfiguration configuration)
        {
            RunOlympusPass(progress, TempleProgressText, context =>
            {
                TempleProfile preview = ComputeTempleProfile(context.Region.CenterX, context.Settings);
                PreclearTempleArea(preview, context.HasValleyProfile ? context.ValleyProfile : (SacredValleyProfile?)null);
                BuildTempleSanctuaryIsland(preview);
                TempleProfile profile = preview;
                context.TempleProfile = profile;
                context.HasTempleProfile = true;
                context.TempleBounds = profile.Bounds;
                context.HasTempleBounds = true;
                OlympusRangeWorldSystem.SetTempleBounds(profile.Bounds.Left, profile.Bounds.Right, profile.Bounds.Top, profile.Bounds.Bottom);

                ClearBackgroundInRect(profile.Bounds.Left - 6, profile.Bounds.Right + 6, profile.Bounds.Top - 6, profile.Bounds.Bottom + 6);

                if (context.HasValleyBounds && context.HasTempleBounds)
                    ClearBackgroundBetweenIslands(context.ValleyBounds, context.TempleBounds);

                LogPrayerHandState("temple-end");
            });
        }

        private static void GenerateFinalCleanupPass(GenerationProgress progress, GameConfiguration configuration)
        {
            if (!TryGetContext(out OlympusRangeContext context))
                return;

            ClearBuriedGrassInMountains(context);

            if (context.HasTempleProfile)
                SealTempleIsland(context.TempleProfile);
            ClearSaplingsInRange(context.Region, 10, ClampInt((int)Main.worldSurface + 120, 10, Main.maxTilesY - 10));

            if (context.HasValleyBounds)
                ClearBackgroundInRect(context.ValleyBounds.Left - 4, context.ValleyBounds.Right + 4, context.ValleyBounds.Top - 6, context.ValleyBounds.Top - 1);
            if (context.HasTempleBounds)
                ClearBackgroundInRect(context.TempleBounds.Left - 6, context.TempleBounds.Right + 6, context.TempleBounds.Top - 8, context.TempleBounds.Bottom + 8);
            if (context.HasValleyBounds && context.HasTempleBounds)
                ClearBackgroundBetweenIslands(context.ValleyBounds, context.TempleBounds);

            PopulateMountainMinerals(context);

            if (context.HasValleyProfile)
            {
                PlaceAncientDeepLightPortalInValley(context.ValleyProfile);
                ClearPortalVegetation(context.ValleyProfile);
                PlaceRootCaveChests(context.ValleyProfile, GetRootCaveDeepY(context.ValleyProfile));
            }

            ScanGreenLines(context, "phaseA");
            LogPrayerHandState("cleanup-end");
            EnsurePrayerHand("cleanup-end");
        }

        private static void GenerateValleyVegetationPass(GenerationProgress progress, GameConfiguration configuration)
        {
            if (!TryGetContext(out OlympusRangeContext context) || !context.HasValleyProfile)
                return;

            progress.Message = ValleyProgressText;
            RepairMountainSurfaceShell(context);
            ClearSacredValleyTrees(context.ValleyProfile);
            DecorateSacredValley(context.ValleyProfile);

            ScanGreenLines(context, "phaseB");
            ClearSkyExposedWalls(context);
            CoverMountainSurfaceWithGrass(context);
            LogPrayerHandState("before-sites");
            PlaceChapterOneBookCaches(context);
            LogPrayerHandState("veg-end");
            EnsurePrayerHand("veg-end");
        }

        private static void ScanGreenLines(OlympusRangeContext context, string phase)
        {
            try
            {
                int left = context.Region.StartX;
                int right = context.Region.EndX;
                int yTop = Math.Max(10, context.Settings.PeakTargetY - 10);
                int yBot = ClampInt(context.BaseSurfaceY + context.Settings.MountainFillDepth + 40, yTop + 1, Main.maxTilesY - 10);
                var sb = new System.Text.StringBuilder();
                int saddleY = ComputeSacredSaddleY(context.BaseSurfaceY, context.Settings);
                sb.AppendLine($"phase={phase} regionX=[{left},{right}] yTop={yTop} yBot={yBot} saddleY={saddleY} baseSurfaceY={context.BaseSurfaceY} peakTargetY={context.Settings.PeakTargetY}");
                const int MinRun = 10;
                int found = 0;
                int fixedCount = 0;
                for (int y = yTop; y <= yBot; y++)
                {
                    for (int x = left; x <= right; x++)
                    {
                        Tile t = Main.tile[x, y];
                        bool isGrass = t != null && t.HasTile && t.TileType == TileID.Grass;
                        if (!isGrass)
                            continue;
                        int start = x;
                        int run = 0;
                        while (x <= right)
                        {
                            Tile t2 = Main.tile[x, y];
                            if (t2 == null || !t2.HasTile || t2.TileType != TileID.Grass)
                                break;
                            run++;
                            x++;
                        }
                        if (run < MinRun)
                            continue;
                        bool buried = false;
                        for (int cx = start; cx < start + run; cx++)
                        {
                            Tile above = Main.tile[cx, y - 1];
                            if (above != null && above.HasTile && Main.tileSolid[above.TileType])
                            {
                                buried = true;
                                break;
                            }
                        }
                        sb.AppendLine($"GREENRUN y={y} x={start}..{start + run - 1} len={run} buried={buried}");
                        found++;
                        if (buried)
                        {
                            for (int cx = start; cx < start + run; cx++)
                            {
                                Tile sq = Main.tile[cx, y];
                                if (sq != null && sq.HasTile && sq.TileType == TileID.Grass)
                                {
                                    sq.TileType = TileID.Stone;
                                    sq.HasTile = true;
                                    sq.IsHalfBlock = false;
                                    sq.Slope = SlopeType.Solid;
                                }
                                Tile above = Main.tile[cx, y - 1];
                                if (above != null && above.HasTile &&
                                    (above.TileType == TileID.Plants || above.TileType == TileID.Plants2))
                                    WorldGen.KillTile(cx, y - 1, fail: false, effectOnly: false, noItem: true);
                                for (int dy = 1; dy <= 10; dy++)
                                {
                                    Tile below = Main.tile[cx, y + dy];
                                    if (below != null && below.HasTile && below.TileType == TileID.Dirt)
                                    {
                                        below.TileType = TileID.Stone;
                                        below.HasTile = true;
                                        below.IsHalfBlock = false;
                                        below.Slope = SlopeType.Solid;
                                    }
                                }
                            }
                            fixedCount++;
                            sb.AppendLine($"FIXED y={y} x={start}..{start + run - 1} len={run}");
                        }
                    }
                }
                sb.AppendLine($"totalRuns={found} totalFixed={fixedCount}");
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string path = System.IO.Path.Combine(dir, $"olympus_{phase}_{Main.worldName}.txt");
                System.IO.File.WriteAllText(path, sb.ToString());
                ModContent.GetInstance<Luxcinder>().Logger.Info($"[OlympusRange] scan {phase} -> {path}");
            }
            catch (Exception ex)
            {
                ModContent.GetInstance<Luxcinder>().Logger.Warn($"[OlympusRange] scan {phase} failed: {ex.Message}");
            }
        }

        private static int[] BuildSurfaceCache(OlympusRangeRegion region)
        {
            var surfaceCache = new int[region.Width];
            for (int x = region.StartX; x <= region.EndX; x++)
            {
                if (!TryFindSurfaceY(x, out int surfaceY))
                    surfaceY = (int)Main.worldSurface;

                surfaceCache[x - region.StartX] = surfaceY;
            }

            return surfaceCache;
        }

        private static int FindLastIndex(List<GenPass> tasks, params string[] names)
        {
            if (tasks == null || names == null || names.Length == 0)
                return -1;

            for (int i = tasks.Count - 1; i >= 0; i--)
            {
                string passName = tasks[i].Name;
                for (int j = 0; j < names.Length; j++)
                {
                    if (passName.Equals(names[j]))
                        return i;
                }
            }

            return -1;
        }

        private static void RunOlympusPass(GenerationProgress progress, string message, Action<OlympusRangeContext> action)
        {
            if (!TryGetContext(out OlympusRangeContext context))
                return;

            OlympusRangeActive = true;
            try
            {
                _currentProgressText = string.IsNullOrWhiteSpace(message) ? MountainsProgressText : message;
                if (progress != null)
                    progress.Message = _currentProgressText;

                action(context);
            }
            finally
            {
                OlympusRangeActive = false;
                _currentProgressText = MountainsProgressText;
            }
        }

        private static string GetLocalizedTextOrFallback(string key, string fallback)
        {
            if (string.IsNullOrWhiteSpace(key))
                return fallback ?? string.Empty;

            string value = Language.GetTextValue(key);
            if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
                return fallback ?? string.Empty;

            return value;
        }

        private static bool TryGetContext(out OlympusRangeContext context)
        {
            if (_contextReady)
            {
                context = _context;
                return context != null;
            }

            _contextReady = true;

            if (!LuxcinderWorldGenConfig.Instance.EnableOlympusRange)
            {
                ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Warn(
                    "[OlympusRange] Generation is disabled. The main-story book collection mission cannot be completed in this world.");
                context = null;
                _context = null;
                return false;
            }

            float scale = LuxcinderWorldGenConfig.Instance.OlympusRangeScale;
            OlympusRangeSettings settings = new OlympusRangeSettings(scale);

            if (!TryPickOlympusRangeRegion(settings, out OlympusRangeRegion region))
            {
                context = null;
                _context = null;
                return false;
            }

            OlympusRangeWorldSystem.SetRegion(region.StartX, region.EndX);

            int[] surfaceCache = new int[region.Width];
            for (int x = region.StartX; x <= region.EndX; x++)
            {
                if (!TryFindSurfaceY(x, out int surfaceY))
                    surfaceY = (int)Main.worldSurface;

                surfaceCache[x - region.StartX] = surfaceY;
            }

            int baseSurfaceY = AverageSurfaceY(surfaceCache, region.Width / 2, 6);
            if (baseSurfaceY <= 0)
                baseSurfaceY = surfaceCache[region.Width / 2];

            context = new OlympusRangeContext(region, settings, surfaceCache, baseSurfaceY);
            _context = context;
            return true;
        }

        private static void ReserveOlympusCore(OlympusRangeContext context)
        {
            int top = ClampInt(context.Settings.PeakTargetY - 24, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(
                context.BaseSurfaceY + context.Settings.MountainFillDepth + 120,
                top + 1,
                Main.maxTilesY - 10);
            Rectangle protectedArea = new Rectangle(
                context.Region.StartX,
                top,
                context.Region.Width,
                bottom - top + 1);

            GenVars.structures.AddProtectedStructure(protectedArea, 12);
        }

        private sealed class OlympusRangeContext
        {
            public readonly OlympusRangeRegion Region;
            public readonly OlympusRangeSettings Settings;
            public int[] SurfaceCache { get; private set; }
            public readonly int BaseSurfaceY;
            public readonly int[] MountainSurfaceTargets;
            public bool HasValleyBounds;
            public bool HasTempleBounds;
            public bool HasTempleProfile;
            public bool HasValleyProfile;
            public IslandBounds ValleyBounds;
            public IslandBounds TempleBounds;
            public TempleProfile TempleProfile;
            public SacredValleyProfile ValleyProfile;

            public OlympusRangeContext(OlympusRangeRegion region, OlympusRangeSettings settings, int[] surfaceCache, int baseSurfaceY)
            {
                Region = region;
                Settings = settings;
                SurfaceCache = surfaceCache;
                BaseSurfaceY = baseSurfaceY;
                MountainSurfaceTargets = new int[region.Width];
                for (int i = 0; i < MountainSurfaceTargets.Length; i++)
                    MountainSurfaceTargets[i] = -1;
                HasValleyBounds = false;
                HasTempleBounds = false;
                HasTempleProfile = false;
                HasValleyProfile = false;
                ValleyBounds = default;
                TempleBounds = default;
                TempleProfile = default;
                ValleyProfile = default;
            }

            public void RefreshSurfaceCache()
            {
                SurfaceCache = BuildSurfaceCache(Region);
            }
        }

        private readonly struct OlympusRangeSettings
        {
            public readonly int RegionWidth;
            public readonly int CentralGapHalfWidth;
            public readonly int CentralGapExtraWidth;
            public readonly int MountainEdgeBuffer;
            public readonly int PeakTargetY;
            public readonly int DirtDepth;
            public readonly int SnowDepth;
            public readonly int MountainFillDepth;
            public readonly float SaddleHeightFactor;
            public readonly float RightPeakHeightFactor;
            public readonly float PeakSharpnessExponent;
            public readonly float SnowFraction;
            public readonly float AlpineSharpnessExponent;

            public OlympusRangeSettings(float scale)
            {
                const float HorizontalScale = 0.70f;
                const float VerticalVolumeScale = 0.86f;
                const float PeakHeightBoost = 0.10f;
                const float SacredSaddleHeight = 0.34f;
                const float RightPeakHeight = 0.84f;
                const float PeakSharpness = 1.35f;
                const float AlpineSharpness = 1.95f;
                const float SnowLineFraction = 0.60f;

                int worldWidth = Main.maxTilesX;
                int maxRegionWidth = Math.Min(
                    (int)Math.Round(1700 * HorizontalScale),
                    (int)Math.Round(worldWidth * 0.18f * HorizontalScale));
                int minRegionWidth = Math.Min(
                    (int)Math.Round(720 * HorizontalScale),
                    maxRegionWidth);
                RegionWidth = ClampInt(
                    (int)Math.Round(worldWidth * 0.16f * scale * HorizontalScale),
                    minRegionWidth,
                    maxRegionWidth);

                CentralGapHalfWidth = ClampInt((int)Math.Round(RegionWidth * 0.11f), 50, RegionWidth / 4);
                CentralGapExtraWidth = ClampInt((int)Math.Round(RegionWidth * 0.025f), 4, 28);
                MountainEdgeBuffer = ClampInt((int)Math.Round(RegionWidth * 0.01f), 4, 13);

                PeakTargetY = Math.Max(40, (int)(Main.worldSurface * 0.35f * (1f - PeakHeightBoost) * 0.8f));

                DirtDepth = ClampInt((int)Math.Round(3 * scale), 2, 6);
                SnowDepth = 8;
                MountainFillDepth = ClampInt(
                    (int)Math.Round(140 * scale * VerticalVolumeScale),
                    86,
                    189);

                SaddleHeightFactor = SacredSaddleHeight;
                RightPeakHeightFactor = RightPeakHeight;
                PeakSharpnessExponent = PeakSharpness;
                AlpineSharpnessExponent = AlpineSharpness;
                SnowFraction = SnowLineFraction;
            }
        }

        private readonly struct OlympusRangeRegion
        {
            public readonly int StartX;
            public readonly int EndX;
            public readonly int CenterX;
            public readonly int Width;

            public OlympusRangeRegion(int startX, int endX)
            {
                StartX = startX;
                EndX = endX;
                Width = endX - startX + 1;
                CenterX = startX + Width / 2;
            }
        }

        private readonly struct SkyIslandSpan
        {
            public readonly int Left;
            public readonly int Right;
            public readonly int TopY;
            public readonly int BottomY;
            public readonly float RiskyHeight;

            public SkyIslandSpan(int left, int right, int topY, int bottomY, float riskyHeight)
            {
                Left = left;
                Right = right;
                TopY = topY;
                BottomY = bottomY;
                RiskyHeight = riskyHeight;
            }

            public bool Intersects(int left, int right, int padding)
            {
                return right + padding >= Left && left - padding <= Right;
            }
        }

        private static bool TryPickOlympusRangeRegion(OlympusRangeSettings settings, out OlympusRangeRegion region)
        {
            int worldWidth = Main.maxTilesX;
            int regionWidth = settings.RegionWidth;
            int halfWidth = regionWidth / 2;
            List<SkyIslandSpan> skyIslandSpans = CollectVanillaSkyIslandSpans();
            double bestScore = double.MaxValue;
            int bestStartX = 0;
            int bestEndX = 0;
            bool hasCandidate = false;
            double bestFallbackScore = double.MaxValue;
            int fallbackStartX = 0;
            int fallbackEndX = 0;
            bool hasFallback = false;
            double bestEmergencyScore = double.MaxValue;
            int emergencyStartX = 0;
            int emergencyEndX = 0;
            bool hasEmergency = false;

            int skyIslandSpanCount = skyIslandSpans.Count;
            string[] bandStats = new string[2];

            int dungeonMinX = 0;
            int dungeonMaxX = 0;
            bool hasDungeon = GetDungeonXSpan(out dungeonMinX, out dungeonMaxX);
            if (!hasDungeon && GenVars.dungeonX > 0)
            {
                dungeonMinX = Math.Max(10, GenVars.dungeonX - DungeonFallbackHalfWidth);
                dungeonMaxX = Math.Min(Main.maxTilesX - 10, GenVars.dungeonX + DungeonFallbackHalfWidth);
                hasDungeon = true;
            }

            int firstBand = WorldGen.genRand.NextBool() ? 0 : 1;
            for (int bandOffset = 0; bandOffset < 2; bandOffset++)
            {
                int band = (firstBand + bandOffset) % 2;
                int finiteCandidates = 0;
                int dungeonOverlapsSkipped = 0;
                int templeConflicts = 0;
                int skyConflicts = 0;
                int fallbackCandidates = 0;
                int safeCandidates = 0;
                int bandMin = band == 0
                    ? (int)(worldWidth * 0.10f)
                    : (int)(worldWidth * 0.64f);
                int bandMax = band == 0
                    ? (int)(worldWidth * 0.36f)
                    : (int)(worldWidth * 0.90f);
                int centerMin = bandMin + halfWidth;
                int centerMax = bandMax - halfWidth;
                if (centerMax < centerMin)
                    continue;

                const int CandidateStep = 8;
                int scanOffset = WorldGen.genRand.Next(CandidateStep);
                for (int centerX = centerMin + scanOffset; centerX <= centerMax; centerX += CandidateStep)
                {
                    int startX = ClampInt(centerX - halfWidth, 20, worldWidth - regionWidth - 20);
                    int endX = startX + regionWidth - 1;
                    double score = ScoreOlympusRangeRegion(startX, endX, settings, out bool biomeSafe);
                    if (!double.IsFinite(score))
                        continue;
                    finiteCandidates++;

                    bool overlapsDungeon = hasDungeon &&
                        startX - DungeonAvoidMargin <= dungeonMaxX &&
                        endX + DungeonAvoidMargin >= dungeonMinX;

                    if (overlapsDungeon)
                    {
                        dungeonOverlapsSkipped++;
                        continue;
                    }

                    bool templeSkyConflict = HasTempleSkyConflict(centerX, settings);
                    bool skyIslandConflict = IntersectsSkyIsland(startX, endX, skyIslandSpans, padding: 40);
                    if (templeSkyConflict)
                        templeConflicts++;
                    if (skyIslandConflict)
                        skyConflicts++;
                    double emergencyScore = score + CalculateSkyConflictPenalty(
                        startX,
                        endX,
                        skyIslandSpans,
                        templeSkyConflict);
                    if (emergencyScore < bestEmergencyScore)
                    {
                        bestEmergencyScore = emergencyScore;
                        emergencyStartX = startX;
                        emergencyEndX = endX;
                        hasEmergency = true;
                    }

                    if (overlapsDungeon || templeSkyConflict || skyIslandConflict)
                        continue;

                    if (score < bestFallbackScore)
                    {
                        bestFallbackScore = score;
                        fallbackStartX = startX;
                        fallbackEndX = endX;
                        hasFallback = true;
                        fallbackCandidates++;
                    }
                    if (!biomeSafe)
                        continue;
                    if (score >= bestScore)
                        continue;

                    bestScore = score;
                    bestStartX = startX;
                    bestEndX = endX;
                    hasCandidate = true;
                    safeCandidates++;
                }

                bandStats[band] =
                    $"finite={finiteCandidates} dg={dungeonOverlapsSkipped} tmpl={templeConflicts} sky={skyConflicts} fb={fallbackCandidates} safe={safeCandidates}";
            }

            ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Info(
                $"[OlympusRange] RegionPick diag: spans={skyIslandSpanCount} dungeonX={GenVars.dungeonX} hasDungeon={hasDungeon} " +
                $"band0={bandStats[0]} band1={bandStats[1]} | candidate={hasCandidate} fallback={hasFallback} emergency={hasEmergency}");

            if (hasCandidate)
            {
                region = new OlympusRangeRegion(bestStartX, bestEndX);
                return true;
            }

            if (hasFallback)
            {
                region = new OlympusRangeRegion(fallbackStartX, fallbackEndX);
                ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Warn(
                    $"[OlympusRange] No fully biome-safe forest region was available; using the least invasive fallback candidate [{fallbackStartX},{fallbackEndX}].");
                return true;
            }

            if (hasEmergency)
            {
                region = new OlympusRangeRegion(emergencyStartX, emergencyEndX);
                ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Warn(
                    $"[OlympusRange] No sky-conflict-free region was available; using the least conflicting candidate [{emergencyStartX},{emergencyEndX}] instead of skipping generation.");
                return true;
            }

            int emergencyBand = firstBand;
            int emergencyBandMin = emergencyBand == 0
                ? (int)(worldWidth * 0.10f)
                : (int)(worldWidth * 0.64f);
            int emergencyBandMax = emergencyBand == 0
                ? (int)(worldWidth * 0.36f)
                : (int)(worldWidth * 0.90f);
            int emergencyCenterX = (emergencyBandMin + emergencyBandMax) / 2;
            int guaranteedStartX = ClampInt(
                emergencyCenterX - halfWidth,
                20,
                worldWidth - regionWidth - 20);
            int guaranteedEndX = guaranteedStartX + regionWidth - 1;

            if (hasDungeon &&
                guaranteedStartX - DungeonAvoidMargin <= dungeonMaxX &&
                guaranteedEndX + DungeonAvoidMargin >= dungeonMinX)
            {
                int worldMid = worldWidth / 2;
                bool dungeonOnLeft = dungeonMaxX < worldMid;
                int desiredCenter = (dungeonOnLeft
                    ? dungeonMaxX + DungeonAvoidMargin + halfWidth
                    : dungeonMinX - DungeonAvoidMargin - halfWidth);
                int shiftedCenter = ClampInt(desiredCenter, emergencyBandMin + halfWidth, emergencyBandMax - halfWidth);
                guaranteedStartX = ClampInt(
                    shiftedCenter - halfWidth,
                    20,
                    worldWidth - regionWidth - 20);
                guaranteedEndX = guaranteedStartX + regionWidth - 1;
            }

            region = new OlympusRangeRegion(guaranteedStartX, guaranteedEndX);
            ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Warn(
                "[OlympusRange] Candidate scoring produced no usable result; using the deterministic emergency region.");
            return true;
        }

        private static double CalculateSkyConflictPenalty(
            int left,
            int right,
            List<SkyIslandSpan> spans,
            bool templeSkyConflict)
        {
            double penalty = templeSkyConflict ? 250000.0 : 0.0;
            const int padding = 40;

            for (int i = 0; i < spans.Count; i++)
            {
                int overlapLeft = Math.Max(left - padding, spans[i].Left);
                int overlapRight = Math.Min(right + padding, spans[i].Right);
                if (overlapRight < overlapLeft)
                    continue;

                int spanLeft = Math.Max(left - padding, spans[i].Left);
                int spanRight = Math.Min(right + padding, spans[i].Right);
                int overlapWidth = spanRight - spanLeft + 1;
                double heightFactor = 1.0 + 2.0 * spans[i].RiskyHeight;
                penalty += 800000.0 * heightFactor + overlapWidth * 1500.0;
            }

            return penalty;
        }

        private static List<SkyIslandSpan> CollectVanillaSkyIslandSpans()
        {
            const int MaximumMarkerGap = 12;
            int top = 40;
            int bottom = ClampInt((int)Main.worldSurface - 20, top + 1, Main.maxTilesY - 20);
            var spans = new List<SkyIslandSpan>();
            int spanStart = -1;
            int lastMarkerX = -1;
            int spanTopY = int.MaxValue;
            int spanBottomY = -1;

            for (int x = 10; x < Main.maxTilesX - 10; x++)
            {
                bool hasMarker = ColumnContainsSkyIslandMarker(x, top, bottom, out int markerTop, out int markerBottom);
                if (hasMarker)
                {
                    if (spanStart < 0)
                        spanStart = x;

                    lastMarkerX = x;
                    spanTopY = Math.Min(spanTopY, markerTop);
                    spanBottomY = Math.Max(spanBottomY, markerBottom);
                    continue;
                }

                if (spanStart >= 0 && x - lastMarkerX > MaximumMarkerGap)
                {
                    int riskBottom = Math.Max(spanBottomY, spanTopY);
                    float risky = ComputeSkyIslandRiskyHeight(spanTopY, riskBottom);
                    spans.Add(new SkyIslandSpan(spanStart, lastMarkerX, spanTopY, spanBottomY, risky));
                    spanStart = -1;
                    lastMarkerX = -1;
                    spanTopY = int.MaxValue;
                    spanBottomY = -1;
                }
            }

            if (spanStart >= 0)
            {
                int riskBottom = Math.Max(spanBottomY, spanTopY);
                float risky = ComputeSkyIslandRiskyHeight(spanTopY, riskBottom);
                spans.Add(new SkyIslandSpan(spanStart, lastMarkerX, spanTopY, spanBottomY, risky));
            }

            for (int x = 10; x < Main.maxTilesX - 10; x++)
            {
                if (ColumnContainsFloatingIslandBody(x, top, bottom, out int bodyTop, out int bodyBottom))
                {
                    float risky = ComputeSkyIslandRiskyHeight(bodyTop, bodyBottom);
                    spans.Add(new SkyIslandSpan(x, x, bodyTop, bodyBottom, risky));
                }
            }

            return spans;
        }

        private static bool ColumnContainsSkyIslandMarker(int x, int top, int bottom, out int markerTop, out int markerBottom)
        {
            markerTop = int.MaxValue;
            markerBottom = -1;
            for (int y = top; y <= bottom; y++)
            {
                Tile tile = Framing.GetTileSafely(x, y);
                if (tile.HasTile && IsVanillaSkyIslandMarker(tile.TileType))
                {
                    markerTop = Math.Min(markerTop, y);
                    markerBottom = Math.Max(markerBottom, y);
                }
            }

            return markerTop <= markerBottom;
        }

        private static bool IsVanillaSkyIslandMarker(ushort tileType)
        {
            return tileType == TileID.Cloud ||
                tileType == TileID.RainCloud ||
                tileType == TileID.SnowCloud ||
                tileType == TileID.Sunplate;
        }

        private static float ComputeSkyIslandRiskyHeight(int topY, int bottomY)
        {
            int peakY = Math.Max(40, (int)(Main.worldSurface * 0.35f * 0.9f * 0.8f));
            int bandTop = peakY - 60;
            int bandBottom = peakY + 140;
            int overlapTop = Math.Max(topY, bandTop);
            int overlapBottom = Math.Min(bottomY, bandBottom);
            if (overlapBottom < overlapTop)
                return 0f;
            float overlap = overlapBottom - overlapTop + 1f;
            float bandSpan = (bandBottom - bandTop + 1f);
            if (bandSpan <= 0)
                return 1f;
            return Math.Min(1f, overlap / bandSpan);
        }

        private static bool ColumnContainsFloatingIslandBody(int x, int top, int bottom, out int bodyTop, out int bodyBottom)
        {
            bodyTop = int.MaxValue;
            bodyBottom = -1;
            int run = 0;
            for (int y = top; y <= bottom; y++)
            {
                Tile tile = Framing.GetTileSafely(x, y);
                bool isBody = tile.HasTile &&
                    (tile.TileType == TileID.Dirt ||
                     tile.TileType == TileID.Stone ||
                     tile.TileType == TileID.Grass ||
                     tile.TileType == TileID.Cloud ||
                     tile.TileType == TileID.RainCloud ||
                     tile.TileType == TileID.SnowCloud ||
                     tile.TileType == TileID.Sunplate);
                if (isBody)
                {
                    run++;
                    bodyTop = Math.Min(bodyTop, y);
                    bodyBottom = Math.Max(bodyBottom, y);
                }
                else
                {
                    if (run >= 8)
                        break;
                    run = 0;
                }
            }

            if (bodyBottom < bodyTop)
                return false;

            int runSpan = bodyBottom - bodyTop + 1;
            if (runSpan < 8 || runSpan > 90)
                return false;

            Tile above = Framing.GetTileSafely(x, bodyTop - 1);
            Tile below = Framing.GetTileSafely(x, bodyBottom + 1);
            bool hasAirAbove = !above.HasTile && above.WallType == WallID.None;
            bool hasAirBelow = !below.HasTile;
            return hasAirAbove && hasAirBelow;
        }

        private static bool IntersectsSkyIsland(
            int left,
            int right,
            List<SkyIslandSpan> spans,
            int padding)
        {
            for (int i = 0; i < spans.Count; i++)
            {
                if (spans[i].Intersects(left, right, padding))
                    return true;
            }

            return false;
        }

        private static bool HasTempleSkyConflict(int centerX, OlympusRangeSettings settings)
        {
            TempleProfile temple = ComputeTempleProfile(centerX, settings);
            int left = ClampInt(temple.Bounds.Left - 10, 10, Main.maxTilesX - 10);
            int right = ClampInt(temple.Bounds.Right + 10, 10, Main.maxTilesX - 10);
            int top = ClampInt(temple.Bounds.Top - 8, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(
                temple.Bounds.Bottom + temple.IslandHeight + 24,
                10,
                Math.Max(10, (int)Main.worldSurface - 8));

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (tile.HasTile || tile.WallType != WallID.None)
                        return true;
                }
            }

            return false;
        }

        public static void PunishSkyIslandsNearOlympus()
        {
            if (!TryGetContext(out OlympusRangeContext context))
                return;

            List<SkyIslandSpan> spans = CollectVanillaSkyIslandSpans();
            if (spans.Count == 0)
                return;

            int worldTop = 20;
            int worldBottom = ClampInt((int)Main.worldSurface - 20, worldTop + 1, Main.maxTilesY - 20);

            int punishedTiles = 0;
            int rebuiltColumns = 0;
            for (int i = 0; i < spans.Count; i++)
            {
                SkyIslandSpan s = spans[i];
                bool nearRange = s.Intersects(context.Region.StartX, context.Region.EndX, 60);
                bool nearTemple = context.HasTempleBounds && s.Intersects(context.TempleBounds.Left, context.TempleBounds.Right, 60);
                bool nearValley = context.HasValleyBounds && s.Intersects(context.ValleyBounds.Left, context.ValleyBounds.Right, 60);
                if (!nearRange && !nearTemple && !nearValley)
                    continue;

                int left = ClampInt(s.Left - 6, 10, Main.maxTilesX - 10);
                int right = ClampInt(s.Right + 6, left, Main.maxTilesX - 10);
                int clearTop = ClampInt(s.TopY - 20, worldTop, worldBottom);
                int clearBottom = ClampInt(s.BottomY + 6, clearTop, worldBottom);

                for (int x = left; x <= right; x++)
                {
                    if (context.HasTempleBounds &&
                        x >= context.TempleBounds.Left && x <= context.TempleBounds.Right)
                    {
                        continue;
                    }

                    if (context.HasValleyBounds &&
                        x >= context.ValleyBounds.Left && x <= context.ValleyBounds.Right)
                    {
                        continue;
                    }

                    if (context.HasValleyProfile)
                    {
                        GetPortalReservedBounds(context.ValleyProfile, out int portalLeft, out int portalRight, out int portalTop, out int portalBottom);
                        if (x >= portalLeft && x <= portalRight)
                        {
                            continue;
                        }
                    }

                    for (int y = clearTop; y <= clearBottom; y++)
                    {
                        Tile tile = Framing.GetTileSafely(x, y);

                        if (tile.HasTile && (tile.TileType == TileID.Containers || tile.TileType == TileID.Containers2))
                        {
                            int chestIndex = Chest.FindChest(x, y);
                            if (chestIndex >= 0)
                                Chest.DestroyChestDirect(x, y, chestIndex);
                            else
                                WorldGen.KillTile(x, y, fail: false, effectOnly: false, noItem: true);
                            tile = Framing.GetTileSafely(x, y);
                        }

                        if (tile.HasTile)
                        {
                            WorldGen.KillTile(x, y, fail: false, effectOnly: false, noItem: true);
                            if (!Framing.GetTileSafely(x, y).HasTile)
                                punishedTiles++;
                        }

                        Tile wallTile = Framing.GetTileSafely(x, y);
                        if (wallTile.WallType != WallID.None)
                        {
                            wallTile.WallType = WallID.None;
                            wallTile.WallColor = 0;
                            punishedTiles++;
                        }
                    }

                    if (x >= context.Region.StartX && x <= context.Region.EndX &&
                        context.MountainSurfaceTargets != null)
                    {
                        int repairIndex = x - context.Region.StartX;
                        if (repairIndex >= 0 &&
                            repairIndex < context.MountainSurfaceTargets.Length &&
                            context.MountainSurfaceTargets[repairIndex] > 0)
                        {
                            RaiseTerrainColumn(
                                x,
                                context.MountainSurfaceTargets[repairIndex],
                                context.BaseSurfaceY,
                                context.Settings.MountainFillDepth,
                                context.Settings);
                            rebuiltColumns++;
                        }
                    }
                }
                WorldGen.RangeFrame(left - 1, clearTop - 1, right + 1, clearBottom + 1);
            }

            if (punishedTiles > 0)
                ModContent.GetInstance<Luxcinder>().Logger.Info($"[OlympusRange] Punished sky islands near range/temple/valley (60): removed {punishedTiles} tiles/walls, rebuilt {rebuiltColumns} mountain columns.");
        }

        public static void LogIfDungeonOverlapsRange()
        {
            if (!TryGetContext(out OlympusRangeContext context))
                return;

            if (Main.dungeonX <= 10 || Main.dungeonX >= Main.maxTilesX - 10)
                return;

            int left = context.Region.StartX;
            int right = context.Region.EndX;
            int dungeonHalf = DungeonFallbackHalfWidth;
            if (Main.dungeonX + dungeonHalf >= left && Main.dungeonX - dungeonHalf <= right)
            {
                ModContent.GetInstance<Luxcinder>().Logger.Info(
                    $"[OlympusRange] Dungeon overlaps range: dungeonX={Main.dungeonX} (±{dungeonHalf}) region=[{left},{right}] center={context.Region.CenterX}.");
            }
        }

        private static void ClearBuriedGrassInMountains(OlympusRangeContext context)
        {
            int saddleY = ComputeSacredSaddleY(context.BaseSurfaceY, context.Settings);
            int top = ClampInt(saddleY - 6, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(saddleY + 16, top, Main.maxTilesY - 10);
            int left = ClampInt(context.Region.StartX + 4, 10, Main.maxTilesX - 10);
            int right = ClampInt(context.Region.EndX - 4, left, Main.maxTilesX - 10);
            for (int x = left; x <= right; x++)
            {
                int target = -1;
                int idx = x - context.Region.StartX;
                if (idx >= 0 && idx < context.MountainSurfaceTargets.Length)
                    target = context.MountainSurfaceTargets[idx];
                for (int y = top; y <= bottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (!tile.HasTile || tile.TileType != TileID.Grass)
                        continue;
                    if (target >= 0 && Math.Abs(y - target) <= 2)
                        continue;
                    if (context.HasValleyProfile)
                    {
                        int vl = context.ValleyProfile.Bounds.Left;
                        int vr = context.ValleyProfile.Bounds.Right;
                        if (x >= vl + 12 && x <= vr - 12 && Math.Abs(y - context.ValleyProfile.TopY) <= 2)
                            continue;
                    }
                    tile.TileType = TileID.Dirt;
                    tile.HasTile = true;
                    tile.IsHalfBlock = false;
                    tile.Slope = SlopeType.Solid;
                    Tile above = Framing.GetTileSafely(x, y - 1);
                    if (above.HasTile && (above.TileType == TileID.Plants || above.TileType == TileID.Plants2))
                        WorldGen.KillTile(x, y - 1, fail: false, effectOnly: false, noItem: true);
                    for (int dy = 1; dy <= 6; dy++)
                    {
                        Tile v = Framing.GetTileSafely(x, y + dy);
                        if (v.HasTile && (v.TileType == TileID.Vines || v.TileType == TileID.JungleVines || v.TileType == TileID.HallowedVines))
                            WorldGen.KillTile(x, y + dy, fail: false, effectOnly: false, noItem: true);
                        else if (!v.HasTile || (v.TileType != TileID.Vines && v.TileType != TileID.JungleVines && v.TileType != TileID.HallowedVines))
                        {
                            if (dy > 2 && !v.HasTile) break;
                        }
                    }
                }
            }

            int seamSaddleY = ComputeSacredSaddleY(context.BaseSurfaceY, context.Settings);
            for (int x = left; x <= right; x++)
            {
                int idx = x - context.Region.StartX;
                if (idx < 0 || idx >= context.MountainSurfaceTargets.Length)
                    continue;
                int target = context.MountainSurfaceTargets[idx];
                if (target <= 0 || target < seamSaddleY - 4)
                    continue;
                for (int y = seamSaddleY - 2; y <= seamSaddleY + 2; y++)
                {
                    Tile t = Framing.GetTileSafely(x, y);
                    if (t.HasTile && t.TileType == TileID.Grass)
                    {
                        t.TileType = TileID.Stone;
                        t.HasTile = true;
                        t.IsHalfBlock = false;
                        t.Slope = SlopeType.Solid;
                    }
                    Tile above = Framing.GetTileSafely(x, y - 1);
                    if (above.HasTile && (above.TileType == TileID.Plants || above.TileType == TileID.Plants2))
                        WorldGen.KillTile(x, y - 1, fail: false, effectOnly: false, noItem: true);
                }
            }

            WorldGen.RangeFrame(left - 1, top - 1, right + 1, bottom + 1);
        }

        private static bool IsInSaddleBelt(int x, int surfaceY, int saddleY, SacredValleyProfile profile)
        {
            if (Math.Abs(surfaceY - saddleY) > 3)
                return false;
            int leftBeltA = profile.Bounds.Left - 20;
            int leftBeltB = profile.Bounds.Left + 12;
            int rightBeltA = profile.Bounds.Right - 12;
            int rightBeltB = profile.Bounds.Right + 20;
            return (x >= leftBeltA && x <= leftBeltB) || (x >= rightBeltA && x <= rightBeltB);
        }

        private static double ScoreOlympusRangeRegion(
            int startX,
            int endX,
            OlympusRangeSettings settings,
            out bool biomeSafe)
        {
            int margin = ClampInt((int)(settings.RegionWidth * 0.06f), 30, 120);
            int scanStart = ClampInt(startX - margin, 10, Main.maxTilesX - 10);
            int scanEnd = ClampInt(endX + margin, 10, Main.maxTilesX - 10);
            const int sampleStep = 6;
            const int sampleDepth = 56;

            int samples = 0;
            int desertHits = 0;
            int snowHits = 0;
            int evilHits = 0;
            int jungleHits = 0;
            int roughnessSamples = 0;
            int accumulatedRoughness = 0;
            int maximumSurfaceStep = 0;
            int previousSurfaceY = 0;
            bool hasPreviousSurface = false;

            for (int x = scanStart; x <= scanEnd; x += sampleStep)
            {
                if (!TryFindSurfaceY(x, out int surfaceY))
                    continue;

                if (hasPreviousSurface)
                {
                    int surfaceStep = Math.Abs(surfaceY - previousSurfaceY);
                    accumulatedRoughness += surfaceStep;
                    maximumSurfaceStep = Math.Max(maximumSurfaceStep, surfaceStep);
                    roughnessSamples++;
                }
                previousSurfaceY = surfaceY;
                hasPreviousSurface = true;

                bool desert = false;
                bool snow = false;
                bool evil = false;
                bool jungle = false;

                int maxY = Math.Min(Main.maxTilesY - 10, surfaceY + sampleDepth);
                for (int y = surfaceY; y <= maxY; y++)
                {
                    Tile t = Main.tile[x, y];
                    if (t == null || !t.HasTile)
                        continue;

                    ushort type = t.TileType;
                    desert |= IsDesertTile(type);
                    snow |= IsSnowTile(type);
                    evil |= IsEvilTile(type);
                    jungle |= IsJungleTile(type);
                }

                if (desert)
                    desertHits++;
                if (snow)
                    snowHits++;
                if (evil)
                    evilHits++;
                if (jungle)
                    jungleHits++;
                samples++;
            }

            if (samples <= 0)
            {
                biomeSafe = false;
                return double.MaxValue;
            }

            double snowRatio = snowHits / (double)samples;
            double evilRatio = evilHits / (double)samples;
            double desertRatio = desertHits / (double)samples;
            double jungleRatio = jungleHits / (double)samples;

            int spawnClearance = Math.Max(240, settings.RegionWidth / 2 + 100);
            int distanceFromSpawn = Main.spawnTileX < startX
                ? startX - Main.spawnTileX
                : Main.spawnTileX > endX
                    ? Main.spawnTileX - endX
                    : 0;
            bool farFromSpawn = distanceFromSpawn >= spawnClearance;
            biomeSafe = farFromSpawn &&
                evilHits == 0 &&
                jungleRatio <= 0.005 &&
                snowRatio <= 0.01 &&
                desertRatio <= 0.015 &&
                !IsCentralBandDesert(startX, endX, settings);

            double score = 0;
            if (evilHits > 0)
                score += 10000 + evilRatio * 14000;
            if (snowHits > 0)
                score += 6500 + snowRatio * 9000;
            if (desertHits > 0)
                score += 8500 + desertRatio * 11000;
            if (jungleHits > 0)
                score += 12000 + jungleRatio * 16000;
            if (!farFromSpawn)
                score += 6000 + (spawnClearance - distanceFromSpawn) * 12.0;

            if (roughnessSamples > 0)
            {
                double averageRoughness = accumulatedRoughness / (double)roughnessSamples;
                score += averageRoughness * 5.0;
                if (maximumSurfaceStep > 12)
                    score += (maximumSurfaceStep - 12) * 8.0;
            }

            if (IsCentralBandDesert(startX, endX, settings))
                score += 12000;

            return score;
        }

        private static bool IsJungleTile(ushort tileType)
        {
            return tileType == TileID.JungleGrass
                   || tileType == TileID.Mud
                   || tileType == TileID.JunglePlants
                   || tileType == TileID.JunglePlants2
                   || tileType == TileID.JungleVines
                   || tileType == TileID.Hive
                   || tileType == TileID.HoneyBlock
                   || tileType == TileID.LivingMahogany;
        }

        private static bool IsCentralBandDesert(int startX, int endX, OlympusRangeSettings settings)
        {
            int centerX = (startX + endX) / 2;
            int gapHalfWidth = settings.CentralGapHalfWidth + settings.CentralGapExtraWidth;
            int bandLeft = ClampInt(centerX - gapHalfWidth, 10, Main.maxTilesX - 10);
            int bandRight = ClampInt(centerX + gapHalfWidth, 10, Main.maxTilesX - 10);
            const int step = 3;
            const int depth = 6;

            for (int x = bandLeft; x <= bandRight; x += step)
            {
                if (!TryFindSurfaceY(x, out int surfaceY))
                    continue;

                int maxY = Math.Min(Main.maxTilesY - 10, surfaceY + depth);
                for (int y = surfaceY; y <= maxY; y++)
                {
                    Tile t = Main.tile[x, y];
                    if (t == null || !t.HasTile)
                        continue;
                    if (IsDesertTile(t.TileType))
                        return true;
                }
            }

            return false;
        }

        private static bool IsDesertTile(ushort tileType)
        {
            return tileType == TileID.Sand
                   || tileType == TileID.Sandstone
                   || tileType == TileID.HardenedSand
                   || tileType == TileID.FossilOre
                   || tileType == TileID.CorruptSandstone
                   || tileType == TileID.CrimsonSandstone
                   || tileType == TileID.CorruptHardenedSand
                   || tileType == TileID.CrimsonHardenedSand
                   || tileType == TileID.Ebonsand
                   || tileType == TileID.Crimsand;
        }

        private static bool IsSnowTile(ushort tileType)
        {
            return tileType == TileID.SnowBlock
                   || tileType == TileID.IceBlock
                   || tileType == TileID.CorruptIce
                   || tileType == TileID.FleshIce
                   || tileType == TileID.HallowedIce;
        }

        private static bool IsEvilTile(ushort tileType)
        {
            return tileType == TileID.Ebonstone
                   || tileType == TileID.Crimstone
                   || tileType == TileID.Ebonsand
                   || tileType == TileID.Crimsand
                   || tileType == TileID.CorruptGrass
                   || tileType == TileID.CrimsonGrass
                   || tileType == TileID.CorruptIce
                   || tileType == TileID.FleshIce
                   || tileType == TileID.CorruptSandstone
                   || tileType == TileID.CrimsonSandstone
                   || tileType == TileID.CorruptHardenedSand
                   || tileType == TileID.CrimsonHardenedSand;
        }
        private static void BuildMountains(
            OlympusRangeRegion region,
            int[] surfaceCache,
            int baseSurfaceY,
            OlympusRangeSettings settings,
            int[] mountainSurfaceTargets)
        {
            int mountainNoiseSeed = WorldGen.genRand.Next();
            int edgeBuffer = settings.MountainEdgeBuffer;
            int leftStart = region.StartX;
            int leftEnd = region.CenterX - settings.CentralGapHalfWidth - edgeBuffer;
            int rightStart = region.CenterX + settings.CentralGapHalfWidth + edgeBuffer;
            int rightEnd = region.EndX;
            int saddleY = ComputeSacredSaddleY(baseSurfaceY, settings);
            int fullPeakY = Math.Min(settings.PeakTargetY, baseSurfaceY - 30);
            int mountainHeight = Math.Max(30, baseSurfaceY - fullPeakY);
            int cleanupTop = ClampInt(settings.PeakTargetY - 16, 10, Main.maxTilesY - 10);
            int cleanupBottom = ClampInt(
                baseSurfaceY + settings.MountainFillDepth + 36,
                cleanupTop + 1,
                Main.maxTilesY - 10);

            if (leftEnd > leftStart)
            {
                ClearBuriedMountainEcology(leftStart, leftEnd, cleanupTop, cleanupBottom);
                int leftPeakX = LerpInt(leftStart, leftEnd, 0.58f);
                RaiseAsymmetricMountain(
                    region,
                    surfaceCache,
                    leftStart,
                    leftEnd,
                    leftPeakX,
                    fullPeakY,
                    saddleY,
                    innerEdgeOnRight: true,
                    noiseAmplitude: 2.2f,
                    settings: settings,
                    mountainSurfaceTargets: mountainSurfaceTargets,
                    noiseSeed: mountainNoiseSeed);
            }

            if (rightEnd > rightStart)
            {
                ClearBuriedMountainEcology(rightStart, rightEnd, cleanupTop, cleanupBottom);
                int rightPeakX = LerpInt(rightStart, rightEnd, 0.42f);
                int rightPeakY = fullPeakY + (int)Math.Round(mountainHeight * (1f - settings.RightPeakHeightFactor));
                RaiseAsymmetricMountain(
                    region,
                    surfaceCache,
                    rightStart,
                    rightEnd,
                    rightPeakX,
                    rightPeakY,
                    saddleY,
                    innerEdgeOnRight: false,
                    noiseAmplitude: 3.4f,
                    settings: settings,
                    mountainSurfaceTargets: mountainSurfaceTargets,
                    noiseSeed: mountainNoiseSeed);
            }
        }

        private static void ClearBuriedMountainEcology(int left, int right, int top, int bottom)
        {
            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (!tile.HasTile || !IsVanillaEcologyDecoration(tile.TileType))
                        continue;

                    ClearTile(x, y);
                }
            }

            WorldGen.RangeFrame(left - 1, top - 1, right + 1, bottom + 1);
        }

        private static bool IsVanillaEcologyDecoration(ushort tileType)
        {
            return tileType == TileID.Trees ||
                tileType == TileID.PalmTree ||
                tileType == TileID.VanityTreeSakura ||
                tileType == TileID.VanityTreeYellowWillow ||
                tileType == TileID.Saplings ||
                tileType == TileID.VanityTreeSakuraSaplings ||
                tileType == TileID.Plants ||
                tileType == TileID.Plants2 ||
                tileType == TileID.JunglePlants ||
                tileType == TileID.JunglePlants2 ||
                tileType == TileID.Vines ||
                tileType == TileID.JungleVines ||
                tileType == TileID.HallowedVines ||
                tileType == TileID.CrimsonVines ||
                tileType == TileID.CorruptPlants ||
                tileType == TileID.CrimsonPlants ||
                tileType == TileID.HallowedPlants ||
                tileType == TileID.HallowedPlants2 ||
                tileType == TileID.SmallPiles ||
                tileType == TileID.LargePiles ||
                tileType == TileID.LargePiles2 ||
                tileType == TileID.Stalactite ||
                tileType == TileID.Pots ||
                tileType == TileID.Cobweb ||
                tileType == TileID.MushroomPlants ||
                tileType == TileID.MushroomVines ||
                tileType == TileID.Cactus ||
                tileType == TileID.DyePlants;
        }

        private static void ComputePeakSpan(OlympusRangeRegion region, OlympusRangeSettings settings, out int leftPeakX, out int rightPeakX)
        {
            int edgeBuffer = settings.MountainEdgeBuffer;
            int leftStart = region.StartX;
            int leftEnd = region.CenterX - settings.CentralGapHalfWidth - edgeBuffer;
            int rightStart = region.CenterX + settings.CentralGapHalfWidth + edgeBuffer;
            int rightEnd = region.EndX;

            leftPeakX = leftEnd > leftStart ? LerpInt(leftStart, leftEnd, 0.58f) : region.StartX;
            rightPeakX = rightEnd > rightStart ? LerpInt(rightStart, rightEnd, 0.42f) : region.EndX;

            if (rightPeakX <= leftPeakX)
            {
                leftPeakX = region.StartX;
                rightPeakX = region.EndX;
            }
        }

        private static int ComputeSacredSaddleY(int baseSurfaceY, OlympusRangeSettings settings)
        {
            int peakY = Math.Min(settings.PeakTargetY, baseSurfaceY - 30);
            int mountainHeight = Math.Max(30, baseSurfaceY - peakY);
            int saddleY = baseSurfaceY - (int)Math.Round(mountainHeight * settings.SaddleHeightFactor);
            return ClampInt(saddleY, peakY + 24, baseSurfaceY - 18);
        }

        private static void RaiseAsymmetricMountain(
            OlympusRangeRegion region,
            int[] surfaceCache,
            int startX,
            int endX,
            int peakX,
            int peakY,
            int saddleY,
            bool innerEdgeOnRight,
            float noiseAmplitude,
            OlympusRangeSettings settings,
            int[] mountainSurfaceTargets,
            int noiseSeed)
        {
            const int SteepSurfaceStep = 6;
            const float AlpineAmplitudeBoost = 1.8f;
            const int RidgeOctaves = 3;
            const int DetailOctaves = 2;
            const float RidgeBaseFrequency = 1f / 80f;
            const float DetailBaseFrequency = 1f / 13f;
            const float RidgeHeightFraction = 0.20f;
            const float DetailHeightFraction = 0.055f;

            int width = Math.Max(1, endX - startX);
            int mountainHeight = Math.Max(1, saddleY - peakY);
            bool hasLast = false;
            int lastTargetY = 0;

            for (int x = startX; x <= endX; x++)
            {
                int columnBaseY = surfaceCache[x - region.StartX];
                float targetYFloat;
                if (innerEdgeOnRight)
                {
                    if (x <= peakX)
                    {
                        float t = EaseTowardPeak(
                            (x - startX) / (float)Math.Max(1, peakX - startX),
                            settings.PeakSharpnessExponent);
                        targetYFloat = MathHelper.Lerp(columnBaseY, peakY, t);
                    }
                    else
                    {
                        float t = EaseAwayFromPeak(
                            (x - peakX) / (float)Math.Max(1, endX - peakX),
                            settings.PeakSharpnessExponent);
                        targetYFloat = MathHelper.Lerp(peakY, saddleY, t);
                    }
                }
                else
                {
                    if (x <= peakX)
                    {
                        float t = EaseTowardPeak(
                            (x - startX) / (float)Math.Max(1, peakX - startX),
                            settings.PeakSharpnessExponent);
                        targetYFloat = MathHelper.Lerp(saddleY, peakY, t);
                    }
                    else
                    {
                        float t = EaseAwayFromPeak(
                            (x - peakX) / (float)Math.Max(1, endX - peakX),
                            settings.PeakSharpnessExponent);
                        targetYFloat = MathHelper.Lerp(peakY, columnBaseY, t);
                    }
                }

                float mountainT = MathHelper.Clamp(
                    (columnBaseY - targetYFloat) / mountainHeight,
                    0f,
                    1f);

                float mainExponent = mountainT >= settings.SnowFraction
                    ? settings.AlpineSharpnessExponent
                    : settings.PeakSharpnessExponent;
                if (innerEdgeOnRight)
                {
                    if (x <= peakX)
                    {
                        float t = EaseTowardPeak(
                            (x - startX) / (float)Math.Max(1, peakX - startX),
                            mainExponent);
                        targetYFloat = MathHelper.Lerp(columnBaseY, peakY, t);
                    }
                    else
                    {
                        float t = EaseAwayFromPeak(
                            (x - peakX) / (float)Math.Max(1, endX - peakX),
                            mainExponent);
                        targetYFloat = MathHelper.Lerp(peakY, saddleY, t);
                    }
                }
                else
                {
                    if (x <= peakX)
                    {
                        float t = EaseTowardPeak(
                            (x - startX) / (float)Math.Max(1, peakX - startX),
                            mainExponent);
                        targetYFloat = MathHelper.Lerp(saddleY, peakY, t);
                    }
                    else
                    {
                        float t = EaseAwayFromPeak(
                            (x - peakX) / (float)Math.Max(1, endX - peakX),
                            mainExponent);
                        targetYFloat = MathHelper.Lerp(peakY, columnBaseY, t);
                    }
                }

                float rangeT = MathHelper.Clamp((x - startX) / (float)Math.Max(1, width), 0f, 1f);
                float edgeFade = MathF.Sin(MathHelper.Pi * rangeT);
                float heightT0 = MathHelper.Clamp(
                    (columnBaseY - targetYFloat) / (float)mountainHeight,
                    0f,
                    1f);
                float alpineBoost = 1f + (heightT0 >= settings.SnowFraction ? (AlpineAmplitudeBoost - 1f) : 0f);

                float ridgeN = RidgedFbm1D(noiseSeed, x, RidgeOctaves, 2f, 0.5f, RidgeBaseFrequency);
                float wobbleAmp = mountainHeight * RidgeHeightFraction * (0.6f + 0.4f * (noiseAmplitude / 3.4f));
                float wobble = (ridgeN - 0.35f) * wobbleAmp * alpineBoost * edgeFade;

                float detailN = Fbm1D(noiseSeed + 101, x, DetailOctaves, 2f, 0.5f, DetailBaseFrequency) - 0.5f;
                float detail = detailN * mountainHeight * DetailHeightFraction * (0.5f + 0.5f * edgeFade);

                int targetSurfaceY = (int)Math.Round(targetYFloat - wobble - detail);

                if (targetSurfaceY >= columnBaseY)
                    targetSurfaceY = columnBaseY - 1;

                int stepLimit = SteepSurfaceStep;

                if (hasLast)
                {
                    int minY = lastTargetY - stepLimit;
                    int maxY = lastTargetY + stepLimit;
                    if (targetSurfaceY < minY)
                        targetSurfaceY = minY;
                    if (targetSurfaceY > maxY)
                        targetSurfaceY = maxY;
                }
                else
                {
                    hasLast = true;
                }

                targetSurfaceY = ApplySinglePeakCap(targetSurfaceY, x, peakX, peakY);
                lastTargetY = targetSurfaceY;
                int targetIndex = x - region.StartX;
                if (targetIndex >= 0 && targetIndex < mountainSurfaceTargets.Length)
                    mountainSurfaceTargets[targetIndex] = targetSurfaceY;
                float heightT = MathHelper.Clamp(
                    (columnBaseY - targetSurfaceY) / (float)Math.Max(1, columnBaseY - peakY),
                    0f,
                    1f);
                int fillDepth = (int)(settings.MountainFillDepth * (0.4f + 0.6f * heightT));
                RaiseTerrainColumn(x, targetSurfaceY, columnBaseY, fillDepth, settings);
            }
        }

        private static uint HashLattice(uint h)
        {
            h ^= h >> 13;
            h *= 1274126177u;
            h ^= h >> 16;
            return h;
        }

        private static float LatticeValue(int seed, int xi, int yi)
        {
            uint h = (uint)seed * 374761393u;
            h += (uint)xi * 668265263u;
            h += (uint)yi * 2246822519u;
            return (HashLattice(h) & 0xFFFFFF) / (float)0x1000000;
        }

        private static float ValueNoise2D(int seed, float x, float y)
        {
            int xi = (int)MathF.Floor(x);
            int yi = (int)MathF.Floor(y);
            float tx = SmoothStep(x - xi);
            float ty = SmoothStep(y - yi);
            float n00 = LatticeValue(seed, xi, yi);
            float n10 = LatticeValue(seed, xi + 1, yi);
            float n01 = LatticeValue(seed, xi, yi + 1);
            float n11 = LatticeValue(seed, xi + 1, yi + 1);
            return MathHelper.Lerp(
                MathHelper.Lerp(n00, n10, tx),
                MathHelper.Lerp(n01, n11, tx),
                ty);
        }

        private static float Fbm1D(int seed, float x, int octaves, float lacunarity, float gain, float baseFrequency)
        {
            float total = 0f;
            float amplitude = 1f;
            float maxAmplitude = 0f;
            float fx = x * baseFrequency;
            float row = seed * 0.618034f;
            for (int o = 0; o < octaves; o++)
            {
                total += ValueNoise2D(seed, fx, row) * amplitude;
                maxAmplitude += amplitude;
                amplitude *= gain;
                fx *= lacunarity;
                row += 53.125f;
            }
            return total / maxAmplitude;
        }

        private static float RidgedFbm1D(int seed, float x, int octaves, float lacunarity, float gain, float baseFrequency)
        {
            float total = 0f;
            float amplitude = 1f;
            float maxAmplitude = 0f;
            float fx = x * baseFrequency;
            float row = seed * 0.618034f;
            for (int o = 0; o < octaves; o++)
            {
                float n = ValueNoise2D(seed, fx, row);
                float ridge = 1f - Math.Abs(2f * n - 1f);
                ridge = ridge * ridge;
                total += ridge * amplitude;
                maxAmplitude += amplitude;
                amplitude *= gain;
                fx *= lacunarity;
                row += 53.125f;
            }
            return total / maxAmplitude;
        }

        private static bool IsInSpaceLayer(int y)
        {
            return y <= (int)(Main.worldSurface * 0.35f);
        }

        private static int ApplySinglePeakCap(int targetSurfaceY, int x, int peakX, int peakBaseY)
        {
            const int PeakCapHalfWidth = 3;
            const float MaximumRoundingDepth = 2f;
            int distanceFromPeak = Math.Abs(x - peakX);
            if (distanceFromPeak > PeakCapHalfWidth)
                return targetSurfaceY;

            float t = distanceFromPeak / (float)PeakCapHalfWidth;
            float roundedCapY = peakBaseY + t * t * MaximumRoundingDepth;
            float irregularity = distanceFromPeak == 0
                ? 0f
                : MathF.Sin(x * 1.73f + peakX * 0.19f) * 0.28f;
            int capSurfaceY = (int)MathF.Round(roundedCapY + irregularity);
            return Math.Max(targetSurfaceY, capSurfaceY);
        }

        private static float EaseTowardPeak(float value, float exponent)
        {
            value = MathHelper.Clamp(value, 0f, 1f);
            return MathF.Pow(value, exponent);
        }

        private static float EaseAwayFromPeak(float value, float exponent)
        {
            value = MathHelper.Clamp(value, 0f, 1f);
            return 1f - MathF.Pow(1f - value, exponent);
        }

        private static void RaiseTerrainColumn(int x, int targetSurfaceY, int baseSurfaceY, int fillDepth, OlympusRangeSettings settings)
        {
            float baseWave = MathF.Sin(x * 0.021f + 4.7f) * 0.55f +
                MathF.Sin(x * 0.009f - 1.3f) * 0.45f;
            int baseFold = (int)MathF.Round(baseWave * 7f);
            int bottomY = Math.Min(baseSurfaceY + fillDepth + baseFold, Main.maxTilesY - 10);
            int wallBottomY = Math.Min(bottomY + 24, Main.maxTilesY - 10);
            bool useSnow = IsInSpaceLayer(targetSurfaceY);

            for (int y = targetSurfaceY; y <= wallBottomY; y++)
            {
                Tile tile = Framing.GetTileSafely(x, y);
                if (tile.WallType == WallID.None)
                {
                    tile.WallType = SelectMountainBodyWall(x, y, targetSurfaceY);
                    tile.WallColor = 0;
                }
            }

            for (int y = targetSurfaceY; y <= bottomY; y++)
            {
                ushort tileType = SelectMountainBodyTile(x, y, targetSurfaceY, useSnow, settings);
                SetTile(x, y, tileType);
            }
        }

        private static ushort SelectMountainBodyWall(int x, int y, int surfaceY)
        {
            int depth = y - surfaceY;
            if (depth <= 3)
                return WallID.None;

            if (depth <= 10)
                return WallID.DirtUnsafe;

            float variation = MathF.Sin(x * 0.071f + y * 0.043f) +
                MathF.Sin(x * 0.019f - y * 0.067f) * 0.55f;
            return variation > 0.18f ? WallID.Cave2Unsafe : WallID.CaveUnsafe;
        }

        private static ushort SelectMountainBodyTile(
            int x,
            int y,
            int surfaceY,
            bool useSnow,
            OlympusRangeSettings settings)
        {
            int depth = y - surfaceY;
            if (useSnow && depth <= 8)
                return TileID.SnowBlock;

            float materialNoise = MathF.Sin(x * 0.047f + y * 0.019f) +
                MathF.Sin(x * 0.016f - y * 0.053f) * 0.68f +
                MathF.Sin((x + y) * 0.009f) * 0.42f;
            float clayNoise = MathF.Sin(x * 0.026f - y * 0.034f + 1.7f) +
                MathF.Sin(x * 0.011f + y * 0.061f) * 0.55f;

            if (depth <= settings.DirtDepth)
            {
                if (clayNoise > 1.02f && depth > 2)
                    return TileID.ClayBlock;
                if (materialNoise < -1.18f && depth > 4)
                    return TileID.Stone;
                return TileID.Dirt;
            }

            float deepTransition = MathHelper.Clamp(
                (depth - settings.DirtDepth) / 34f,
                0f,
                1f);
            if (clayNoise > MathHelper.Lerp(0.88f, 1.18f, deepTransition))
                return TileID.ClayBlock;
            if (materialNoise > MathHelper.Lerp(0.42f, 0.88f, deepTransition))
                return TileID.Dirt;
            return TileID.Stone;
        }

        private static void RepairMountainSurfaceShell(OlympusRangeContext context)
        {
            const int ShellDepth = 16;
            int centralSkipHalfWidth = context.Settings.CentralGapHalfWidth +
                context.Settings.CentralGapExtraWidth +
                context.Settings.MountainEdgeBuffer + 36;

            for (int index = 0; index < context.MountainSurfaceTargets.Length; index++)
            {
                int targetSurfaceY = context.MountainSurfaceTargets[index];
                if (targetSurfaceY <= 0)
                    continue;

                int x = context.Region.StartX + index;
                if (Math.Abs(x - context.Region.CenterX) <= centralSkipHalfWidth)
                    continue;

                int bottom = Math.Min(targetSurfaceY + ShellDepth, Main.maxTilesY - 10);
                bool useSnow = IsInSpaceLayer(targetSurfaceY);
                for (int y = targetSurfaceY; y <= bottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (tile.HasTile)
                        continue;

                    ushort tileType = SelectMountainBodyTile(
                        x,
                        y,
                        targetSurfaceY,
                        useSnow,
                        context.Settings);
                    SetTile(x, y, tileType);
                }
            }

            WorldGen.RangeFrame(
                context.Region.StartX - 1,
                context.Settings.PeakTargetY - 2,
                context.Region.EndX + 1,
                context.BaseSurfaceY + ShellDepth + 2);
        }

        private static void CoverMountainSurfaceWithGrass(OlympusRangeContext context)
        {
            int centralSkipHalfWidth = context.Settings.CentralGapHalfWidth +
                context.Settings.CentralGapExtraWidth +
                context.Settings.MountainEdgeBuffer + 8;
            int left = ClampInt(context.Region.StartX + 4, 10, Main.maxTilesX - 10);
            int right = ClampInt(context.Region.EndX - 4, 10, Main.maxTilesX - 10);
            int yTop = Math.Max(10, context.Settings.PeakTargetY - 12);
            int yBot = ClampInt(context.BaseSurfaceY + context.Settings.MountainFillDepth + 40, yTop + 1, Main.maxTilesY - 10);
            int lastTreeX = int.MinValue / 2;

            for (int x = left; x <= right; x++)
            {
                if (Math.Abs(x - context.Region.CenterX) <= centralSkipHalfWidth)
                    continue;
                if (!TryFindSurfaceY(x, yTop, yBot, out int surfaceY))
                    continue;

                if (IsInSpaceLayer(surfaceY))
                    continue;

                if (context.HasTempleBounds &&
                    x >= context.TempleBounds.Left && x <= context.TempleBounds.Right &&
                    surfaceY >= context.TempleBounds.Top - 1 && surfaceY <= context.TempleBounds.Bottom + 1)
                {
                    continue;
                }

                if (context.HasValleyProfile)
                {
                    if (IsInSaddleBelt(x, surfaceY, context.ValleyProfile.TopY, context.ValleyProfile))
                        continue;
                    GetPortalReservedBounds(context.ValleyProfile, out int portalLeft, out int portalRight, out int portalTop, out int portalBottom);
                    if (IsInPortalBounds(x, surfaceY, portalLeft, portalRight, portalTop, portalBottom))
                        continue;
                }

                if (RootCaveCells.Contains(new Point(x, surfaceY)))
                    continue;

                Tile tile = Framing.GetTileSafely(x, surfaceY);
                Tile above = Framing.GetTileSafely(x, surfaceY - 1);
                if (!tile.HasTile || tile.TileType != TileID.Dirt)
                    continue;
                if (above.HasTile && Main.tileSolid[above.TileType])
                    continue;
                if (above.LiquidAmount > 0)
                    continue;

                for (int depth = 0; depth < 3; depth++)
                {
                    Tile grass = Framing.GetTileSafely(x, surfaceY + depth);
                    if (!grass.HasTile || grass.TileType != TileID.Dirt)
                        break;
                    grass.TileType = TileID.Grass;
                    grass.HasTile = true;
                    grass.IsHalfBlock = false;
                    grass.Slope = SlopeType.Solid;
                    WorldGen.SquareTileFrame(x, surfaceY + depth, true);
                }

                for (int depth = 3; depth <= 10; depth++)
                {
                    int y = surfaceY + depth;
                    if (y >= Main.maxTilesY - 10)
                        break;
                    if (RootCaveCells.Contains(new Point(x, y)))
                        break;

                    Tile wall = Framing.GetTileSafely(x, y);
                    if (!wall.HasTile || wall.TileType != TileID.Dirt)
                        break;

                    Tile sideLeft = Framing.GetTileSafely(x - 1, y);
                    Tile sideRight = Framing.GetTileSafely(x + 1, y);
                    bool exposedLeft = sideLeft == null || !sideLeft.HasTile || !Main.tileSolid[sideLeft.TileType];
                    bool exposedRight = sideRight == null || !sideRight.HasTile || !Main.tileSolid[sideRight.TileType];
                    if (!exposedLeft && !exposedRight)
                        break;

                    wall.TileType = TileID.Grass;
                    wall.HasTile = true;
                    wall.IsHalfBlock = false;
                    wall.Slope = SlopeType.Solid;
                    WorldGen.SquareTileFrame(x, y, true);
                }

                float heightT = GetMountainHeightT(surfaceY, context.BaseSurfaceY, context.Settings);
                MountainEcologyBand band = GetMountainEcologyBand(heightT);
                float treeChance = band switch
                {
                    MountainEcologyBand.Foothill => 0.14f,
                    MountainEcologyBand.Montane => 0.11f,
                    _ => 0.03f
                };
                if (WorldGen.genRand.NextFloat() < treeChance && x - lastTreeX >= 5)
                {
                    if (ForceGrowTree(x, surfaceY, 12))
                        lastTreeX = x;
                }
            }
        }

        private static void ClearSkyExposedWalls(OlympusRangeContext context)
        {
            int left = ClampInt(context.Region.StartX + 4, 10, Main.maxTilesX - 10);
            int right = ClampInt(context.Region.EndX - 4, 10, Main.maxTilesX - 10);
            int yTop = Math.Max(10, context.Settings.PeakTargetY - 12);
            int yBot = ClampInt(context.BaseSurfaceY + context.Settings.MountainFillDepth + 40, yTop + 1, Main.maxTilesY - 10);
            int maxClearedY = yTop;

            for (int x = left; x <= right; x++)
            {
                if (!TryFindSurfaceY(x, yTop, yBot, out int surfaceY))
                    continue;

                if (context.HasTempleBounds &&
                    x >= context.TempleBounds.Left && x <= context.TempleBounds.Right &&
                    surfaceY >= context.TempleBounds.Top - 1 && surfaceY <= context.TempleBounds.Bottom + 1)
                {
                    continue;
                }

                if (context.HasValleyProfile)
                {
                    GetPortalReservedBounds(context.ValleyProfile, out int portalLeft, out int portalRight, out int portalTop, out int portalBottom);
                    if (IsInPortalBounds(x, surfaceY, portalLeft, portalRight, portalTop, portalBottom))
                        continue;
                }

                for (int y = yTop; y < surfaceY; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (tile.HasTile)
                        break;
                    if (tile.WallType != WallID.None)
                    {
                        tile.WallType = WallID.None;
                        tile.WallColor = 0;
                    }
                    maxClearedY = Math.Max(maxClearedY, y);
                }
            }

            if (maxClearedY > yTop)
            {
                WorldGen.RangeFrame(
                    left - 1,
                    yTop - 1,
                    right + 1,
                    Math.Min(maxClearedY + 1, Main.maxTilesY - 10));
            }
        }

        private readonly struct IslandBounds
        {
            public readonly int Left;
            public readonly int Right;
            public readonly int Top;
            public readonly int Bottom;

            public IslandBounds(int left, int right, int top, int bottom)
            {
                Left = left;
                Right = right;
                Top = top;
                Bottom = bottom;
            }
        }

        private readonly struct TempleProfile
        {
            public readonly int CenterX;
            public readonly int CenterY;
            public readonly int IslandHalfWidth;
            public readonly int IslandHeight;
            public readonly int PlateauTopY;
            public readonly IslandBounds Bounds;

            public TempleProfile(int centerX, int centerY, int islandHalfWidth, int islandHeight, int plateauTopY, IslandBounds bounds)
            {
                CenterX = centerX;
                CenterY = centerY;
                IslandHalfWidth = islandHalfWidth;
                IslandHeight = islandHeight;
                PlateauTopY = plateauTopY;
                Bounds = bounds;
            }
        }

        private readonly struct SacredValleyProfile
        {
            public readonly int CenterX;
            public readonly int TopY;
            public readonly int PlainHalfWidth;
            public readonly int FillBottomY;
            public readonly IslandBounds Bounds;

            public SacredValleyProfile(int centerX, int topY, int plainHalfWidth, int fillBottomY, IslandBounds bounds)
            {
                CenterX = centerX;
                TopY = topY;
                PlainHalfWidth = plainHalfWidth;
                FillBottomY = fillBottomY;
                Bounds = bounds;
            }
        }

        private readonly struct PortalFoundationProfile
        {
            public readonly int CenterX;
            public readonly int TopY;
            public readonly int TopHalfWidth;
            public readonly int BottomHalfWidth;
            public readonly int Height;

            public int TopLeft => CenterX - TopHalfWidth;
            public int TopRight => CenterX + TopHalfWidth;
            public int BottomLeft => CenterX - BottomHalfWidth;
            public int BottomRight => CenterX + BottomHalfWidth;
            public int BottomY => TopY + Height - 1;

            public PortalFoundationProfile(
                int centerX,
                int topY,
                int topHalfWidth,
                int bottomHalfWidth,
                int height)
            {
                CenterX = centerX;
                TopY = topY;
                TopHalfWidth = topHalfWidth;
                BottomHalfWidth = bottomHalfWidth;
                Height = height;
            }
        }

        private enum SacredValleyTreeKind
        {
            Sakura,
            YellowWillow
        }

        private static SacredValleyProfile ComputeSacredValleyProfile(int centerX, int baseSurfaceY, OlympusRangeSettings settings)
        {
            int plainHalfWidth = Math.Max(40, settings.CentralGapHalfWidth + settings.MountainEdgeBuffer);
            int topY = ComputeSacredSaddleY(baseSurfaceY, settings);
            int fillBottomY = ClampInt(
                baseSurfaceY + settings.MountainFillDepth,
                topY + 60,
                Main.maxTilesY - 180);

            int left = ClampInt(centerX - plainHalfWidth, 10, Main.maxTilesX - 10);
            int right = ClampInt(centerX + plainHalfWidth, 10, Main.maxTilesX - 10);
            int top = ClampInt(topY, 10, Main.maxTilesY - 10);
            IslandBounds bounds = new IslandBounds(left, right, top, top + 8);
            return new SacredValleyProfile(centerX, top, plainHalfWidth, fillBottomY, bounds);
        }

        private static void BuildSacredValleyPlain(SacredValleyProfile profile)
        {
            IslandBounds bounds = profile.Bounds;
            int centerX = profile.CenterX;
            int left = bounds.Left;
            int right = bounds.Right;
            int flatHalfWidth = AncientDeepLightPortalShared.Width / 2 + 28;

            for (int x = left; x <= right; x++)
            {
                int distanceFromCenter = Math.Abs(x - centerX);
                float edgeFade = MathF.Sin(
                    MathHelper.Pi * (x - left) / (float)Math.Max(1, right - left));
                float rolling = MathF.Sin((x - centerX) * 0.075f) * 1.7f +
                    MathF.Sin((x - centerX) * 0.031f + 1.2f) * 1.1f;
                int surfaceY = distanceFromCenter <= flatHalfWidth
                    ? profile.TopY
                    : profile.TopY + (int)Math.Round(rolling * edgeFade * 0.6f);

                for (int y = surfaceY; y <= profile.FillBottomY; y++)
                {
                    ushort tileType = y == surfaceY
                        ? TileID.Dirt
                        : (y <= surfaceY + 6 ? TileID.Dirt : TileID.Stone);
                    SetTile(x, y, tileType);
                }
            }

            ClearBackgroundInRect(left - 2, right + 2, profile.TopY - 100, profile.TopY - 1);
            WorldGen.RangeFrame(left - 1, profile.TopY - 4, right + 1, profile.FillBottomY + 1);
        }

        private static void BuildSacredSaddleApproaches(
            OlympusRangeRegion region,
            SacredValleyProfile profile,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            int edgeBuffer = settings.MountainEdgeBuffer;
            int leftMountainEdge = region.CenterX - settings.CentralGapHalfWidth - edgeBuffer;
            int rightMountainEdge = region.CenterX + settings.CentralGapHalfWidth + edgeBuffer;
            int saddleY = profile.TopY;

            BuildSaddleApproach(
                Math.Min(leftMountainEdge, profile.Bounds.Left - 8),
                profile.Bounds.Left,
                saddleY,
                baseSurfaceY,
                settings);
            BuildSaddleApproach(
                profile.Bounds.Right,
                Math.Max(rightMountainEdge, profile.Bounds.Right + 8),
                saddleY,
                baseSurfaceY,
                settings);
        }

        private static void BuildSaddleApproach(
            int startX,
            int endX,
            int saddleY,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            int left = Math.Min(startX, endX);
            int right = Math.Max(startX, endX);
            int width = Math.Max(1, right - left);

            for (int x = left; x <= right; x++)
            {
                float t = (x - left) / (float)width;
                int targetY = saddleY + (int)Math.Round(MathF.Sin(MathHelper.Pi * t) * 1f);
                RaiseTerrainColumn(x, targetY, baseSurfaceY, settings.MountainFillDepth, settings);
            }

            WorldGen.RangeFrame(left - 1, saddleY - 2, right + 1, baseSurfaceY + 4);
        }
        private static TempleProfile ComputeTempleProfile(int centerX, OlympusRangeSettings settings)
        {
            int centralHalfWidth = settings.CentralGapHalfWidth + settings.CentralGapExtraWidth;
            int gap = ClampInt((int)(centralHalfWidth * 0.18f), 10, 18);
            int islandHalfWidth = Math.Max(14, centralHalfWidth - gap);
            int baseHeight = ClampInt((int)Math.Round(islandHalfWidth * 0.55f), 20, 60);
            int islandHeight = ClampInt((int)Math.Round(baseHeight * 0.30f), 8, 28);
            int topY = Math.Max(20, settings.PeakTargetY - 8);
            int centerY = ClampInt(topY + islandHeight, 30, Main.maxTilesY - 200);
            centerY = ClampInt(centerY - (int)Math.Round(islandHeight * 0.30f), 30, Main.maxTilesY - 200);

            int left = ClampInt(centerX - islandHalfWidth, 10, Main.maxTilesX - 10);
            int right = ClampInt(centerX + islandHalfWidth, 10, Main.maxTilesX - 10);
            int top = ClampInt(centerY - islandHeight, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(centerY + islandHeight, 10, Main.maxTilesY - 10);

            IslandBounds bounds = new IslandBounds(left, right, top, bottom);
            int plateauTopY = ClampInt(centerY - (int)Math.Round(islandHeight * 0.85f), top, centerY);
            return new TempleProfile(centerX, centerY, islandHalfWidth, islandHeight, plateauTopY, bounds);
        }

        private static void BuildTempleSanctuaryIsland(int centerX, OlympusRangeSettings settings, out TempleProfile profile)
        {
            profile = ComputeTempleProfile(centerX, settings);
            BuildTempleSanctuaryIsland(profile);
        }

        private static void BuildTempleSanctuaryIsland(TempleProfile profile)
        {
            IslandBounds bounds = profile.Bounds;
            int centerX = profile.CenterX;
            int centerY = profile.CenterY;
            int islandHalfWidth = profile.IslandHalfWidth;
            int islandHeight = profile.IslandHeight;
            int plateauTopY = profile.PlateauTopY;
            int left = bounds.Left;
            int right = bounds.Right;
            int top = bounds.Top;
            int bottom = bounds.Bottom;

            for (int x = left; x <= right; x++)
            {
                float dx = (x - centerX) / (float)Math.Max(1, islandHalfWidth);
                float dxAbs = Math.Abs(dx);
                if (dxAbs > 1f)
                    continue;

                int colTop = plateauTopY;
                int colBottom = GetTempleColumnBottom(centerX, centerY, islandHalfWidth, islandHeight, x, top, bottom);

                for (int y = colTop; y <= colBottom; y++)
                {
                    ushort tileType;
                    if (y <= colTop + 1)
                        tileType = TileID.Grass;
                    else if (y <= colTop + 5)
                        tileType = TileID.Dirt;
                    else
                        tileType = TileID.Stone;

                    SetTile(x, y, tileType);
                }
            }

            TryPlaceAncientPrayerHand(profile);

            DecorateTempleSanctuaryIsland(left, right, top, bottom, plateauTopY);
        }

        private static bool prayerHandSiteKnown;
        private static Point prayerHandTopLeft;
        private static int prayerHandFloorY;

        private static bool IsPrayerHandCell(int x, int y)
        {
            if (!prayerHandSiteKnown)
                return false;

            return x >= prayerHandTopLeft.X && x < prayerHandTopLeft.X + AncientPrayerHandTile.Width
                && y >= prayerHandTopLeft.Y && y < prayerHandTopLeft.Y + AncientPrayerHandTile.Height;
        }

        private static bool OverlapsPrayerHandX(int leftX, int rightX)
        {
            if (!prayerHandSiteKnown)
                return false;

            return leftX < prayerHandTopLeft.X + AncientPrayerHandTile.Width
                && rightX >= prayerHandTopLeft.X;
        }

        private static int CountPrayerHandTiles(int handType)
        {
            if (!prayerHandSiteKnown)
                return -1;

            int present = 0;
            for (int x = 0; x < AncientPrayerHandTile.Width; x++)
            {
                for (int y = 0; y < AncientPrayerHandTile.Height; y++)
                {
                    int tx = prayerHandTopLeft.X + x;
                    int ty = prayerHandTopLeft.Y + y;
                    if (!WorldGen.InWorld(tx, ty, 1))
                        continue;

                    Tile tile = Main.tile[tx, ty];
                    if (tile.HasTile && tile.TileType == handType)
                        present++;
                }
            }

            return present;
        }

        private static void LogPrayerHandState(string stage)
        {
            var mod = ModContent.GetInstance<global::Luxcinder.Luxcinder>();
            if (!prayerHandSiteKnown)
            {
                mod.Logger.Info($"[OlympusRange] PrayerHand[{stage}]: no site recorded.");
                return;
            }

            int handType = ModContent.TileType<AncientPrayerHandTile>();
            int total = AncientPrayerHandTile.Width * AncientPrayerHandTile.Height;
            mod.Logger.Info(
                $"[OlympusRange] PrayerHand[{stage}]: {CountPrayerHandTiles(handType)}/{total} " +
                $"at ({prayerHandTopLeft.X},{prayerHandTopLeft.Y}) floorY={prayerHandFloorY}.");
        }

        private static void ForceWritePrayerHand(int leftX, int topLeftY, int handType)
        {
            for (int x = 0; x < AncientPrayerHandTile.Width; x++)
            {
                for (int y = 0; y < AncientPrayerHandTile.Height; y++)
                {
                    Tile tile = Framing.GetTileSafely(leftX + x, topLeftY + y);
                    tile.HasTile = true;
                    tile.TileType = (ushort)handType;
                    tile.TileFrameX = (short)(x * AncientPrayerHandTile.FrameStep);
                    tile.TileFrameY = (short)(y * AncientPrayerHandTile.FrameStep);
                    tile.IsHalfBlock = false;
                    tile.Slope = SlopeType.Solid;
                    tile.LiquidAmount = 0;
                }
            }
        }

        private static void EnsurePrayerHand(string stage)
        {
            var mod = ModContent.GetInstance<global::Luxcinder.Luxcinder>();
            if (!prayerHandSiteKnown)
                return;

            int handType = ModContent.TileType<AncientPrayerHandTile>();
            int total = AncientPrayerHandTile.Width * AncientPrayerHandTile.Height;
            int present = CountPrayerHandTiles(handType);
            if (present == total)
            {
                mod.Logger.Info($"[OlympusRange] PrayerHand[{stage}]: intact {present}/{total}.");
                return;
            }

            mod.Logger.Warn(
                $"[OlympusRange] PrayerHand[{stage}]: damaged {present}/{total} at " +
                $"({prayerHandTopLeft.X},{prayerHandTopLeft.Y}) — rewriting.");
            ForceWritePrayerHand(prayerHandTopLeft.X, prayerHandTopLeft.Y, handType);
            mod.Logger.Warn(
                $"[OlympusRange] PrayerHand[{stage}]: after rewrite {CountPrayerHandTiles(handType)}/{total}.");
        }

        private static bool TryPlaceAncientPrayerHand(TempleProfile profile)
        {
            const int HandWidth = AncientPrayerHandTile.Width;
            const int HandHeight = AncientPrayerHandTile.Height;
            const int ClearAbove = HandHeight + 2;

            var mod = ModContent.GetInstance<global::Luxcinder.Luxcinder>();

            int preferredX = profile.CenterX - Math.Max(4, profile.IslandHalfWidth / 3);
            int maxOffset = Math.Max(0, profile.IslandHalfWidth / 2);

            int leftX = 0;
            int floorY = 0;
            bool found = false;
            for (int offset = 0; offset <= maxOffset && !found; offset++)
            {
                int[] candidates = offset == 0
                    ? new[] { preferredX }
                    : new[] { preferredX - offset, preferredX + offset };
                foreach (int centerX in candidates)
                {
                    int candidateLeft = centerX - HandWidth / 2;
                    int candidateRight = candidateLeft + HandWidth - 1;
                    if (candidateLeft < profile.Bounds.Left + 2 || candidateRight > profile.Bounds.Right - 2)
                        continue;
                    if (candidateLeft < 12 || candidateRight >= Main.maxTilesX - 12)
                        continue;

                    int candidateFloor = -1;
                    bool bandOk = true;
                    for (int x = candidateLeft; x <= candidateRight; x++)
                    {
                        int surfaceY = FindGrassSurfaceY(x, profile.Bounds.Top, profile.Bounds.Bottom);
                        if (surfaceY <= 0)
                        {
                            bandOk = false;
                            break;
                        }
                        if (surfaceY > candidateFloor)
                            candidateFloor = surfaceY;
                    }
                    if (!bandOk || candidateFloor <= 0)
                        continue;
                    if (candidateFloor - ClearAbove < 12 || candidateFloor >= Main.maxTilesY - 12)
                        continue;

                    leftX = candidateLeft;
                    floorY = candidateFloor;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                mod.Logger.Warn(
                    $"[OlympusRange] PrayerHand: no usable grass surface on the temple island " +
                    $"(centerX={profile.CenterX}, islandX={profile.Bounds.Left}..{profile.Bounds.Right}, " +
                    $"islandY={profile.Bounds.Top}..{profile.Bounds.Bottom}).");
                return false;
            }

            int rightX = leftX + HandWidth - 1;
            int topLeftY = floorY - HandHeight;
            int centerXTile = leftX + HandWidth / 2;
            int handType = ModContent.TileType<AncientPrayerHandTile>();

            // 整排石板先铺完，再统一嵌框。原来逐列 SetTile + SquareTileFrame 会让孤立石板先把
            // 合并状态定死，PlaceObject 的 19 格宽 AnchorBottom 校验随后整排判失败（三个世界都没放上去）。
            for (int x = leftX; x <= rightX; x++)
            {
                SetTile(x, floorY, TileID.StoneSlab);
                for (int y = floorY - ClearAbove; y < floorY; y++)
                {
                    WorldGen.KillTile(x, y, false, false, true);
                    ClearTile(x, y);
                }
            }

            WorldGen.RangeFrame(leftX - 1, floorY - 1, rightX + 1, floorY + 1);

            bool placeObjectOk = WorldGen.PlaceObject(centerXTile, floorY - 1, handType)
                && HasPrayerHandFootprint(leftX, topLeftY, handType);

            if (!placeObjectOk)
            {
                // 兜底直写格子：世界生成不依赖 TileObjectData 的锚点校验，
                // frame 只要和 SetStaticDefaults 的 CoordinateWidth(16) + CoordinatePadding(2) 对齐即可。
                ForceWritePrayerHand(leftX, topLeftY, handType);
            }

            if (!HasPrayerHandFootprint(leftX, topLeftY, handType))
            {
                mod.Logger.Warn(
                    $"[OlympusRange] PrayerHand: placement still incomplete at ({leftX},{topLeftY}) " +
                    $"(placeObject={placeObjectOk}).");
                return false;
            }

            // worldgen 不会触发 ModTile.PlaceInWorld，所以这里显式登记，存档才会记住位置/揭示状态。
            PrayerHandRevealSystem.RegisterGeneratedSite(new Point(leftX, topLeftY));
            prayerHandSiteKnown = true;
            prayerHandTopLeft = new Point(leftX, topLeftY);
            prayerHandFloorY = floorY;
            mod.Logger.Info(
                $"[OlympusRange] PrayerHand placed at ({leftX},{topLeftY}) {HandWidth}x{HandHeight}, " +
                $"floorY={floorY}, placeObject={placeObjectOk}, revealSiteRegistered=True.");
            return true;
        }

        private static bool HasPrayerHandFootprint(int leftX, int topLeftY, int handType)
        {
            for (int x = 0; x < AncientPrayerHandTile.Width; x++)
            {
                for (int y = 0; y < AncientPrayerHandTile.Height; y++)
                {
                    if (!WorldGen.InWorld(leftX + x, topLeftY + y, 1))
                        return false;

                    Tile tile = Main.tile[leftX + x, topLeftY + y];
                    if (!tile.HasTile || tile.TileType != handType)
                        return false;
                }
            }

            return true;
        }

        private static void ClearSlabFoundation(int leftX, int rightX, int floorY)
        {
            for (int x = leftX; x <= rightX; x++)
            {
                ClearTile(x, floorY);
                WorldGen.SquareTileFrame(x, floorY, true);
            }
        }

        private static void PreclearSacredValleyArea(SacredValleyProfile profile)
        {
            IslandBounds bounds = profile.Bounds;
            const int Up = 100;
            int topClear = bounds.Top - 6 - Up;
            ClearTilesAndWallsInRect(bounds.Left - 6, bounds.Right + 6, topClear, bounds.Top - 1);
            ClearBackgroundInRect(bounds.Left - 10, bounds.Right + 10, topClear - 2, bounds.Top - 1);
        }

        private static void PlaceAncientDeepLightPortalInValley(SacredValleyProfile profile)
        {
            int width = AncientDeepLightPortalShared.Width;
            int height = AncientDeepLightPortalShared.Height;
            int centerX = profile.CenterX;
            PortalFoundationProfile foundation = ComputePortalFoundationProfile(profile);
            int baseY = foundation.TopY;

            int left = centerX - AncientDeepLightPortalShared.OriginX;
            int right = left + width - 1;
            int top = baseY - height;

            if (left < 10 || right > Main.maxTilesX - 10)
                return;
            if (top < 10 || baseY > Main.maxTilesY - 10)
                return;

            int clearLeft = foundation.BottomLeft - 2;
            int clearRight = foundation.BottomRight + 2;
            int clearTop = top - 10;
            ClearTilesAndWallsInRect(clearLeft, clearRight, clearTop, foundation.BottomY);

            BuildPortalFoundation(foundation);

            int placeY = baseY - 1;
            int tileType = AncientDeepLightPortalShared.BrokenTileType;
            bool placed = WorldGen.PlaceObject(centerX, placeY, tileType);
            if (!placed)
                return;

            int topLeftX = centerX - AncientDeepLightPortalShared.OriginX;
            int topLeftY = placeY - AncientDeepLightPortalShared.OriginY;
            LuxcinderWorld.ancientDeepLightPortalActivated = false;
            LuxcinderWorld.raniaArrived = false;
            LuxcinderWorld.ancientDeepLightPortalFirstContactSeen = false;
            LuxcinderWorld.ancientDeepLightPortalHasTopLeft = true;
            LuxcinderWorld.ancientDeepLightPortalTopLeftX = topLeftX;
            LuxcinderWorld.ancientDeepLightPortalTopLeftY = topLeftY;

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= baseY + 1; y++)
                {
                    WorldGen.SquareTileFrame(x, y, true);
                }
            }
        }

        private static void PopulateMountainMinerals(OlympusRangeContext context)
        {
            OlympusRangeRegion region = context.Region;
            OlympusRangeSettings settings = context.Settings;
            int baseSurfaceY = context.BaseSurfaceY;

            int edgeBuffer = settings.MountainEdgeBuffer;
            int leftStart = region.StartX;
            int leftEnd = region.CenterX - settings.CentralGapHalfWidth - edgeBuffer;
            int rightStart = region.CenterX + settings.CentralGapHalfWidth + edgeBuffer;
            int rightEnd = region.EndX;

            int maxY = ClampInt(baseSurfaceY + settings.MountainFillDepth + 80, 10, Main.maxTilesY - 10);

            ScatterCommonOresInRange(region, context.SurfaceCache, region.StartX, region.EndX, maxY);
            TryScatterRareGoldVein(region, context.SurfaceCache, leftStart, leftEnd, maxY);
            TryScatterRareGoldVein(region, context.SurfaceCache, rightStart, rightEnd, maxY);
            ScatterGemsInRange(region, context.SurfaceCache, leftStart, leftEnd, maxY);
            ScatterGemsInRange(region, context.SurfaceCache, rightStart, rightEnd, maxY);
        }

        private static void ScatterCommonOresInRange(
            OlympusRangeRegion region,
            int[] surfaceCache,
            int startX,
            int endX,
            int maxY)
        {
            if (endX <= startX)
                return;

            int left = ClampInt(startX, 10, Main.maxTilesX - 10);
            int right = ClampInt(endX, 10, Main.maxTilesX - 10);
            int clusterCount = ClampInt((right - left + 1) / 26, 18, 72);
            ushort[] commonOres =
            {
                ResolveWorldOre(WorldGen.SavedOreTiers.Copper, TileID.Copper),
                ResolveWorldOre(WorldGen.SavedOreTiers.Copper, TileID.Copper),
                ResolveWorldOre(WorldGen.SavedOreTiers.Iron, TileID.Iron),
                ResolveWorldOre(WorldGen.SavedOreTiers.Iron, TileID.Iron),
                ResolveWorldOre(WorldGen.SavedOreTiers.Silver, TileID.Silver)
            };

            for (int i = 0; i < clusterCount; i++)
            {
                int x = WorldGen.genRand.Next(left, right + 1);
                int surfaceIndex = x - region.StartX;
                if (surfaceIndex < 0 || surfaceIndex >= surfaceCache.Length)
                    continue;

                int surfaceY = surfaceCache[surfaceIndex];
                int minOreY = ClampInt(surfaceY + 12, 20, maxY - 12);
                int maxOreY = ClampInt(surfaceY + 190, minOreY + 1, maxY - 6);
                int y = WorldGen.genRand.Next(minOreY, maxOreY + 1);
                ushort oreType = commonOres[WorldGen.genRand.Next(commonOres.Length)];
                double strength = WorldGen.genRand.NextFloat(2.6f, 5.4f);
                int steps = WorldGen.genRand.Next(5, 15);
                WorldGen.TileRunner(x, y, strength, steps, oreType);
            }
        }

        private static void TryScatterRareGoldVein(
            OlympusRangeRegion region,
            int[] surfaceCache,
            int startX,
            int endX,
            int maxY)
        {
            if (endX <= startX || WorldGen.genRand.NextFloat() >= 0.22f)
                return;

            int left = ClampInt(startX, 20, Main.maxTilesX - 20);
            int right = ClampInt(endX, 20, Main.maxTilesX - 20);
            int x = WorldGen.genRand.Next(left, right + 1);
            int surfaceIndex = x - region.StartX;
            if (surfaceIndex < 0 || surfaceIndex >= surfaceCache.Length)
                return;

            int surfaceY = surfaceCache[surfaceIndex];
            int minOreY = ClampInt(surfaceY + 36, 30, maxY - 24);
            int maxOreY = ClampInt(surfaceY + 210, minOreY + 1, maxY - 12);
            Vector2 cursor = new(x, WorldGen.genRand.Next(minOreY, maxOreY + 1));
            Vector2 direction = WorldGen.genRand.NextVector2Unit();
            direction.Y *= 0.55f;
            int nodes = WorldGen.genRand.Next(4, 9);

            for (int node = 0; node < nodes; node++)
            {
                WorldGen.TileRunner(
                    (int)cursor.X,
                    (int)cursor.Y,
                    WorldGen.genRand.NextFloat(2.2f, 4.4f),
                    WorldGen.genRand.Next(4, 10),
                    TileID.Gold);

                direction = direction.RotatedBy(WorldGen.genRand.NextFloat(-0.72f, 0.72f));
                direction.Y = MathHelper.Clamp(direction.Y, -0.65f, 0.65f);
                cursor += Vector2.Normalize(direction) * WorldGen.genRand.NextFloat(5f, 12f);
                cursor.X = MathHelper.Clamp(cursor.X, left + 4f, right - 4f);
                cursor.Y = MathHelper.Clamp(cursor.Y, minOreY, maxOreY);
            }
        }

        private static ushort ResolveWorldOre(int savedOreType, ushort fallback)
        {
            return savedOreType > 0 && savedOreType <= ushort.MaxValue
                ? (ushort)savedOreType
                : fallback;
        }

        private static void ScatterGemsInRange(OlympusRangeRegion region, int[] surfaceCache, int startX, int endX, int maxY)
        {
            if (endX <= startX)
                return;

            int left = ClampInt(startX, 10, Main.maxTilesX - 10);
            int right = ClampInt(endX, 10, Main.maxTilesX - 10);
            int width = Math.Max(1, right - left + 1);
            int clusters = ClampInt(width / 180, 3, 10);

            ushort[] gemTypes =
            {
                TileID.Amethyst,
                TileID.Topaz,
                TileID.Sapphire,
                TileID.Emerald,
                TileID.Ruby,
                TileID.Diamond
            };

            for (int i = 0; i < clusters; i++)
            {
                int x = WorldGen.genRand.Next(left, right + 1);
                int surfaceIndex = x - region.StartX;
                if (surfaceIndex < 0 || surfaceIndex >= surfaceCache.Length)
                    continue;
                int surfaceY = surfaceCache[surfaceIndex];
                int minY = ClampInt(surfaceY + 8, 20, maxY - 10);
                int maxYLocal = ClampInt(surfaceY + 140, minY + 6, maxY - 10);
                int y = WorldGen.genRand.Next(minY, maxYLocal + 1);

                ushort gem = gemTypes[WorldGen.genRand.Next(gemTypes.Length)];
                double strength = WorldGen.genRand.NextFloat(2.2f, 4.0f);
                int steps = WorldGen.genRand.Next(6, 12);
                WorldGen.TileRunner(x, y, strength, steps, gem);
            }
        }

        private static void EnforceForestAroundValley(SacredValleyProfile profile, int radius)
        {
            const int IslandPadding = 4;
            int left = ClampInt(profile.CenterX - radius, 10, Main.maxTilesX - 10);
            int right = ClampInt(profile.CenterX + radius, 10, Main.maxTilesX - 10);
            int top = ClampInt(profile.TopY - radius, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(profile.Bounds.Bottom + radius, 10, Main.maxTilesY - 10);
            GetPortalReservedBounds(profile, out int portalLeft, out int portalRight, out int portalTop, out int portalBottom);

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    if (IsInPortalBounds(x, y, portalLeft, portalRight, portalTop, portalBottom))
                        continue;
                    if (x >= profile.Bounds.Left - IslandPadding &&
                        x <= profile.Bounds.Right + IslandPadding &&
                        y >= profile.Bounds.Top - IslandPadding &&
                        y <= profile.Bounds.Bottom + IslandPadding)
                    {
                        continue;
                    }

                    if (IsInSpaceLayer(y))
                        continue;

                    Tile tile = Framing.GetTileSafely(x, y);
                    if (!tile.HasTile || !IsSnowTile(tile.TileType))
                        continue;

                    ushort replacement;
                    if (y <= profile.TopY + 1)
                        replacement = TileID.Grass;
                    else if (y <= profile.TopY + 5)
                        replacement = TileID.Dirt;
                    else
                        replacement = TileID.Stone;

                    tile.TileType = replacement;
                    tile.HasTile = true;
                    tile.IsHalfBlock = false;
                    tile.Slope = SlopeType.Solid;
                }
            }

            WorldGen.RangeFrame(left - 1, top - 1, right + 1, bottom + 1);

            NaturalizeForestAroundValley(profile, radius);
        }

        private static void NaturalizeForestAroundValley(SacredValleyProfile profile, int radius)
        {
            int left = ClampInt(profile.CenterX - radius, 10, Main.maxTilesX - 10);
            int right = ClampInt(profile.CenterX + radius, 10, Main.maxTilesX - 10);
            int top = ClampInt(profile.TopY - 6, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(profile.Bounds.Bottom + radius, 10, Main.maxTilesY - 10);
            int surfaceSearchTop = ClampInt(profile.TopY - 20, 10, Main.maxTilesY - 10);
            GetPortalReservedBounds(profile, out int portalLeft, out int portalRight, out int portalTop, out int portalBottom);

            int saddleY = profile.TopY;
            for (int x = left; x <= right; x++)
            {
                if (!TryFindSurfaceY(x, surfaceSearchTop, bottom, out int surfaceY))
                    continue;
                if (IsInPortalBounds(x, surfaceY, portalLeft, portalRight, portalTop, portalBottom))
                    continue;
                if (IsInSaddleBelt(x, surfaceY, saddleY, profile))
                    continue;

                if (IsInSpaceLayer(surfaceY))
                    continue;

                if (x >= profile.Bounds.Left - 4 &&
                    x <= profile.Bounds.Right + 4 &&
                    surfaceY >= profile.Bounds.Top - 6 &&
                    surfaceY <= profile.Bounds.Bottom + 6)
                {
                    continue;
                }

                Tile surf = Framing.GetTileSafely(x, surfaceY);
                if (!surf.HasTile || !IsNaturalTerrainTile(surf.TileType))
                    continue;

                surf.TileType = TileID.Grass;
                surf.IsHalfBlock = false;
                surf.Slope = SlopeType.Solid;

                int dirtDepth = WorldGen.genRand.Next(4, 9);
                for (int y = surfaceY + 1; y <= surfaceY + dirtDepth && y <= bottom; y++)
                {
                    Tile t = Framing.GetTileSafely(x, y);
                    if (!t.HasTile || !IsNaturalTerrainTile(t.TileType))
                        continue;
                    t.TileType = TileID.Dirt;
                    t.IsHalfBlock = false;
                    t.Slope = SlopeType.Solid;
                }

                int stoneStart = surfaceY + dirtDepth + WorldGen.genRand.Next(2, 5);
                for (int y = stoneStart; y <= Math.Min(bottom, stoneStart + 18); y++)
                {
                    Tile t = Framing.GetTileSafely(x, y);
                    if (!t.HasTile || !IsNaturalTerrainTile(t.TileType))
                        continue;
                    t.TileType = TileID.Stone;
                    t.IsHalfBlock = false;
                    t.Slope = SlopeType.Solid;
                }
            }

            WorldGen.RangeFrame(left - 1, top - 1, right + 1, bottom + 1);

            CarveSacredValleyRootCaves(profile);
            DecorateForestAroundValley(profile, radius);
        }

        private const float RootCaveWidthScale = 0.80f;
        private const float RootCaveMinimumRadius = 1.08f;
        private const float RootCaveMaximumRadius = 6.72f;

        private static void CarveSacredValleyRootCaves(SacredValleyProfile profile)
        {
            int leftEntranceX = ClampInt(
                profile.Bounds.Left - WorldGen.genRand.Next(8, 16),
                20,
                Main.maxTilesX - 20);
            int rightEntranceX = ClampInt(
                profile.Bounds.Right + WorldGen.genRand.Next(8, 16),
                20,
                Main.maxTilesX - 20);
            int searchTop = profile.TopY - 50;
            int searchBottom = profile.TopY + 90;
            int leftSurfaceY = TryFindSurfaceY(leftEntranceX, searchTop, searchBottom, out int foundLeftY)
                ? foundLeftY
                : profile.TopY;
            int rightSurfaceY = TryFindSurfaceY(rightEntranceX, searchTop, searchBottom, out int foundRightY)
                ? foundRightY
                : profile.TopY;

            Vector2 leftEntrance = new(leftEntranceX, leftSurfaceY - 1);
            Vector2 rightEntrance = new(rightEntranceX, rightSurfaceY - 1);
            Vector2 leftOuterTurn = new(
                leftEntranceX - WorldGen.genRand.Next(80, 137),
                leftSurfaceY + WorldGen.genRand.Next(14, 27));
            Vector2 rightOuterTurn = new(
                rightEntranceX + WorldGen.genRand.Next(80, 137),
                rightSurfaceY + WorldGen.genRand.Next(14, 27));
            Vector2 leftInnerTurn = new(
                profile.CenterX - WorldGen.genRand.Next(30, 46),
                profile.TopY + WorldGen.genRand.Next(52, 72));
            Vector2 rightInnerTurn = new(
                profile.CenterX + WorldGen.genRand.Next(30, 46),
                profile.TopY + WorldGen.genRand.Next(52, 72));
            Vector2 junction = new(
                profile.CenterX + WorldGen.genRand.Next(-4, 5),
                profile.TopY + WorldGen.genRand.Next(92, 116));

            CarveRootTunnel(leftEntrance, leftOuterTurn, 4.8f, 5.8f, 2.2f);
            CarveRootTunnel(leftOuterTurn, leftInnerTurn, 5.8f, 6.6f, 3.2f);
            CarveRootTunnel(leftInnerTurn, junction, 6.6f, 7.4f, 3.6f);
            CarveRootTunnel(rightEntrance, rightOuterTurn, 4.8f, 5.8f, 2.2f);
            CarveRootTunnel(rightOuterTurn, rightInnerTurn, 5.8f, 6.6f, 3.2f);
            CarveRootTunnel(rightInnerTurn, junction, 6.6f, 7.4f, 3.6f);

            int deepY = GetRootCaveDeepY(profile);
            var trunkNodes = new List<Vector2> { junction };
            Vector2 current = junction;
            int direction = WorldGen.genRand.NextBool() ? 1 : -1;
            while (current.Y < deepY - 35)
            {
                float nextY = Math.Min(deepY, current.Y + WorldGen.genRand.Next(45, 72));
                float drift = WorldGen.genRand.NextFloat(12f, 30f) * direction;
                float nextX = MathHelper.Clamp(
                    current.X + drift,
                    profile.CenterX - profile.PlainHalfWidth * 0.75f,
                    profile.CenterX + profile.PlainHalfWidth * 0.75f);
                Vector2 next = new(nextX, nextY);
                CarveRootTunnel(current, next, 7.2f, 5.8f, 4.5f);
                trunkNodes.Add(next);
                current = next;
                if (WorldGen.genRand.NextFloat() < 0.72f)
                    direction *= -1;
            }

            for (int i = 1; i < trunkNodes.Count; i++)
            {
                int branchCount = WorldGen.genRand.Next(2, 5);
                for (int branch = 0; branch < branchCount; branch++)
                {
                    int side = ((i + branch) & 1) == 0 ? 1 : -1;
                    Vector2 start = trunkNodes[i] + new Vector2(side * WorldGen.genRand.NextFloat(1f, 4f), 0f);
                    Vector2 end = start + new Vector2(
                        side * WorldGen.genRand.NextFloat(52f, 124f),
                        WorldGen.genRand.NextFloat(18f, 72f));
                    end.X = MathHelper.Clamp(end.X, 20f, Main.maxTilesX - 20f);
                    end.Y = MathHelper.Clamp(end.Y, profile.TopY + 80f, Main.maxTilesY - 240f);
                    CarveRootTunnel(start, end, 4.1f, 2.2f, 5.2f);

                    int fineBranchCount = WorldGen.genRand.NextFloat() < 0.82f
                        ? WorldGen.genRand.Next(1, 4)
                        : 0;
                    for (int fineBranch = 0; fineBranch < fineBranchCount; fineBranch++)
                    {
                        Vector2 fineRoot = end + new Vector2(
                            -side * WorldGen.genRand.NextFloat(24f, 72f),
                            WorldGen.genRand.NextFloat(14f, 58f));
                        fineRoot.X = MathHelper.Clamp(fineRoot.X, 20f, Main.maxTilesX - 20f);
                        fineRoot.Y = MathHelper.Clamp(fineRoot.Y, profile.TopY + 100f, Main.maxTilesY - 220f);
                        CarveRootTunnel(end, fineRoot, 2.4f, 1.5f, 4.2f);

                        if (WorldGen.genRand.NextFloat() < 0.46f)
                        {
                            Vector2 twig = fineRoot + new Vector2(
                                side * WorldGen.genRand.NextFloat(16f, 42f),
                                WorldGen.genRand.NextFloat(-8f, 32f));
                            twig.X = MathHelper.Clamp(twig.X, 20f, Main.maxTilesX - 20f);
                            twig.Y = MathHelper.Clamp(twig.Y, profile.TopY + 90f, Main.maxTilesY - 210f);
                            CarveRootTunnel(fineRoot, twig, 1.7f, 1.35f, 3.1f);
                        }
                    }
                }
            }

            OpenRootCaveEntrance(leftEntranceX, leftSurfaceY);
            OpenRootCaveEntrance(rightEntranceX, rightSurfaceY);
            UpdateRootCaveBounds();
            DecorateRootCaves(profile, deepY);
        }

        private static void OpenRootCaveEntrance(int centerX, int surfaceY)
        {
            const int HalfWidth = 9;
            const int ClearHeight = 12;
            const int MaximumClearDepth = 4;
            int left = ClampInt(centerX - HalfWidth, 10, Main.maxTilesX - 10);
            int right = ClampInt(centerX + HalfWidth, 10, Main.maxTilesX - 10);
            int top = ClampInt(surfaceY - ClearHeight, 10, Main.maxTilesY - 10);

            for (int x = left; x <= right; x++)
            {
                float horizontalT = Math.Abs(x - centerX) / (float)HalfWidth;
                float arch = 1f - MathF.Pow(horizontalT, 1.55f);
                float irregularity = MathF.Sin(x * 1.37f + surfaceY * 0.19f) * 0.42f;
                int clearDepth = Math.Max(
                    0,
                    (int)MathF.Round(arch * MaximumClearDepth + irregularity));
                int bottom = ClampInt(surfaceY + clearDepth, top, Main.maxTilesY - 10);

                for (int y = top; y <= bottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    tile.WallType = WallID.None;
                    tile.WallColor = 0;
                }
            }

            WorldGen.RangeFrame(left - 1, top - 1, right + 1, surfaceY + MaximumClearDepth + 1);
        }

        private static int GetRootCaveDeepY(SacredValleyProfile profile)
        {
            return ClampInt(
                Math.Max(profile.FillBottomY + 260, profile.TopY + (int)(Main.maxTilesY * 0.28f)),
                profile.TopY + 320,
                Main.maxTilesY - 260);
        }

        private static void CarveRootTunnel(
            Vector2 start,
            Vector2 end,
            float startRadius,
            float endRadius,
            float roughness)
        {
            Vector2 delta = end - start;
            float length = Math.Max(1f, delta.Length());
            int steps = Math.Max(2, (int)Math.Ceiling(length * 0.85f));
            Vector2 perpendicular = Vector2.Normalize(new Vector2(-delta.Y, delta.X));
            float phase = WorldGen.genRand.NextFloat(MathHelper.TwoPi);
            float frequency = WorldGen.genRand.NextFloat(1.6f, 3.4f);
            float localMinimumRadius = Math.Max(
                RootCaveMinimumRadius,
                (Math.Min(startRadius, endRadius) - 1.35f) * RootCaveWidthScale);
            float localMaximumRadius = Math.Min(
                RootCaveMaximumRadius,
                (Math.Max(startRadius, endRadius) + 1.45f) * RootCaveWidthScale);
            float widthNoise = WorldGen.genRand.NextFloat(-1f, 1f);
            float targetWidthNoise = WorldGen.genRand.NextFloat(-1f, 1f);
            int nextWidthTargetStep = WorldGen.genRand.Next(7, 16);

            for (int step = 0; step <= steps; step++)
            {
                if (step >= nextWidthTargetStep)
                {
                    targetWidthNoise = WorldGen.genRand.NextFloat(-1f, 1f);
                    nextWidthTargetStep += WorldGen.genRand.Next(7, 16);
                }

                widthNoise = MathHelper.Lerp(widthNoise, targetWidthNoise, 0.16f);
                float t = step / (float)steps;
                float envelope = MathF.Sin(MathHelper.Pi * t);
                float wave = MathF.Sin(phase + t * MathHelper.TwoPi * frequency);
                float randomJitter = WorldGen.genRand.NextFloat(-0.72f, 0.72f);
                Vector2 center = Vector2.Lerp(start, end, t) +
                    perpendicular * (wave * roughness * envelope + randomJitter);
                float radius = (MathHelper.Lerp(startRadius, endRadius, t) +
                    widthNoise * 1.25f +
                    MathF.Sin(phase * 0.7f + t * MathHelper.TwoPi * 2.1f) * 0.62f) *
                    RootCaveWidthScale;
                CarveRootCaveBrush(center, MathHelper.Clamp(radius, localMinimumRadius, localMaximumRadius));
            }

            int padding = (int)Math.Ceiling(Math.Max(startRadius, endRadius) + roughness + 3f);
            WorldGen.RangeFrame(
                (int)Math.Min(start.X, end.X) - padding,
                (int)Math.Min(start.Y, end.Y) - padding,
                (int)Math.Max(start.X, end.X) + padding,
                (int)Math.Max(start.Y, end.Y) + padding);
        }

        private static void CarveRootCaveBrush(Vector2 center, float radius)
        {
            float radiusX = radius * WorldGen.genRand.NextFloat(0.88f, 1.16f);
            float radiusY = radius * WorldGen.genRand.NextFloat(0.72f, 1.02f);
            int left = ClampInt((int)MathF.Floor(center.X - radiusX - 1f), 10, Main.maxTilesX - 10);
            int right = ClampInt((int)MathF.Ceiling(center.X + radiusX + 1f), 10, Main.maxTilesX - 10);
            int top = ClampInt((int)MathF.Floor(center.Y - radiusY - 1f), 10, Main.maxTilesY - 10);
            int bottom = ClampInt((int)MathF.Ceiling(center.Y + radiusY + 1f), 10, Main.maxTilesY - 10);

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    float dx = (x - center.X) / Math.Max(0.1f, radiusX);
                    float dy = (y - center.Y) / Math.Max(0.1f, radiusY);
                    if (dx * dx + dy * dy > 1f + WorldGen.genRand.NextFloat(-0.10f, 0.10f))
                        continue;

                    Tile tile = Framing.GetTileSafely(x, y);
                    if (tile.HasTile && IsProtectedRootCaveTile(tile.TileType))
                        continue;

                    if (tile.HasTile)
                        ClearTile(x, y);
                    tile.WallType = SelectRootCaveWall(x, y);
                    tile.WallColor = 0;
                    RootCaveCells.Add(new Point(x, y));
                }
            }
        }

        private static void UpdateRootCaveBounds()
        {
            if (RootCaveCells.Count == 0)
                return;

            int left = Main.maxTilesX;
            int right = 0;
            int top = Main.maxTilesY;
            int bottom = 0;
            foreach (Point point in RootCaveCells)
            {
                left = Math.Min(left, point.X);
                right = Math.Max(right, point.X);
                top = Math.Min(top, point.Y);
                bottom = Math.Max(bottom, point.Y);
            }

            OlympusRangeWorldSystem.SetRootCaveBounds(left, right, top, bottom);
        }

        private static ushort SelectRootCaveWall(int x, int y)
        {
            float patchNoise = MathF.Sin(x * 0.091f + y * 0.037f) +
                MathF.Sin(x * 0.029f - y * 0.083f) * 0.72f;
            bool upperCave = y < Main.worldSurface + 95f;
            if (upperCave)
            {
                if (patchNoise > 0.78f)
                    return WallID.GrassUnsafe;
                if (patchNoise > -0.62f)
                    return WallID.DirtUnsafe;

                return WallID.CaveUnsafe;
            }

            if (patchNoise > 1.18f)
                return WallID.DirtUnsafe;
            if (patchNoise > 0.08f)
                return WallID.Cave2Unsafe;

            return WallID.CaveUnsafe;
        }

        private static void DecorateRootCaves(SacredValleyProfile profile, int deepY)
        {
            int horizontalReach = profile.PlainHalfWidth * 3;
            int left = ClampInt(profile.CenterX - horizontalReach, 12, Main.maxTilesX - 12);
            int right = ClampInt(profile.CenterX + horizontalReach, 12, Main.maxTilesX - 12);
            int top = ClampInt(profile.TopY + 4, 12, Main.maxTilesY - 12);
            int bottom = ClampInt(deepY + 90, top + 1, Main.maxTilesY - 12);

            NaturalizeRootCaveSurfaces(left, right, top, bottom);

            for (int x = left; x <= right; x++)
            {
                for (int y = top + 1; y <= bottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (tile.HasTile || tile.WallType == WallID.None)
                        continue;

                    OlympusRootCaveDepthBand depthBand =
                        OlympusRangeCaveEcology.ClassifyDepth(y, top, bottom);

                    if (TryPlaceRootCaveAmbientLight(x, y, depthBand))
                        continue;

                    Tile floor = Framing.GetTileSafely(x, y + 1);
                    bool jungleFloor = floor.HasTile && floor.TileType == TileID.JungleGrass;
                    bool grassFloor = jungleFloor || (floor.HasTile && floor.TileType == TileID.Grass);
                    float plantChance = depthBand switch
                    {
                        OlympusRootCaveDepthBand.Upper => 0.18f,
                        OlympusRootCaveDepthBand.Middle => 0.11f,
                        _ => 0.025f
                    };
                    if (grassFloor && WorldGen.genRand.NextFloat() < plantChance)
                    {
                        ushort plantType = jungleFloor
                            ? (WorldGen.genRand.NextFloat() < 0.45f ? TileID.JunglePlants2 : TileID.JunglePlants)
                            : (WorldGen.genRand.NextFloat() < 0.30f ? TileID.Plants2 : TileID.Plants);
                        WorldGen.PlaceTile(x, y, plantType, mute: true, forced: true);
                        continue;
                    }

                    float vineChance = depthBand switch
                    {
                        OlympusRootCaveDepthBand.Upper => 0.10f,
                        OlympusRootCaveDepthBand.Middle => 0.055f,
                        _ => 0f
                    };
                    Tile ceiling = Framing.GetTileSafely(x, y - 1);
                    if (!ceiling.HasTile || !IsNaturalTerrainTile(ceiling.TileType) ||
                        WorldGen.genRand.NextFloat() >= vineChance)
                    {
                        continue;
                    }

                    bool jungleCeiling = ceiling.TileType == TileID.JungleGrass;
                    if (!jungleCeiling && ceiling.TileType != TileID.Grass)
                        ceiling.TileType = WorldGen.genRand.NextFloat() < 0.28f
                            ? TileID.JungleGrass
                            : TileID.Grass;
                    ceiling.IsHalfBlock = false;
                    ceiling.Slope = SlopeType.Solid;
                    int vineLength = depthBand == OlympusRootCaveDepthBand.Upper
                        ? WorldGen.genRand.Next(4, 13)
                        : WorldGen.genRand.Next(3, 9);
                    ushort vineType = jungleCeiling || ceiling.TileType == TileID.JungleGrass
                        ? TileID.JungleVines
                        : TileID.Vines;
                    for (int vineOffset = 0; vineOffset < vineLength; vineOffset++)
                    {
                        int vineY = y + vineOffset;
                        Tile vineTile = Framing.GetTileSafely(x, vineY);
                        if (vineTile.HasTile || vineTile.WallType == WallID.None)
                            break;

                        WorldGen.PlaceTile(x, vineY, vineType, mute: true, forced: true);
                    }
                }
            }

            WorldGen.RangeFrame(left - 1, top - 1, right + 1, bottom + 1);
        }

        private static bool TryPlaceRootCaveAmbientLight(
            int x,
            int y,
            OlympusRootCaveDepthBand depthBand)
        {
            float chance = depthBand switch
            {
                OlympusRootCaveDepthBand.Upper => 0.0015f,
                OlympusRootCaveDepthBand.Middle => 0.0035f,
                _ => 0.0055f
            };
            Tile tile = Framing.GetTileSafely(x, y);
            if (tile.LiquidAmount > 0 ||
                WorldGen.genRand.NextFloat() >= chance ||
                HasNearbyRootCaveTile(x, y, TileID.Torches, 8))
            {
                return false;
            }

            const int PurpleTorchStyle = 4;
            WorldGen.PlaceTile(
                x,
                y,
                TileID.Torches,
                mute: true,
                forced: true,
                plr: -1,
                style: PurpleTorchStyle);
            Tile placed = Framing.GetTileSafely(x, y);
            return placed.HasTile && placed.TileType == TileID.Torches;
        }

        private static bool HasNearbyRootCaveTile(int centerX, int centerY, ushort tileType, int radius)
        {
            int left = ClampInt(centerX - radius, 10, Main.maxTilesX - 10);
            int right = ClampInt(centerX + radius, 10, Main.maxTilesX - 10);
            int top = ClampInt(centerY - radius, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(centerY + radius, 10, Main.maxTilesY - 10);
            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (tile.HasTile && tile.TileType == tileType)
                        return true;
                }
            }

            return false;
        }

        private static void NaturalizeRootCaveSurfaces(int left, int right, int top, int bottom)
        {
            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    Tile caveSpace = Framing.GetTileSafely(x, y);
                    if (caveSpace.HasTile || caveSpace.WallType == WallID.None)
                        continue;

                    OlympusRootCaveDepthBand depthBand =
                        OlympusRangeCaveEcology.ClassifyDepth(y, top, bottom);
                    NaturalizeExposedRootCaveTile(x - 1, y, depthBand);
                    NaturalizeExposedRootCaveTile(x + 1, y, depthBand);
                    NaturalizeExposedRootCaveTile(x, y - 1, depthBand);
                    NaturalizeExposedRootCaveTile(x, y + 1, depthBand);
                }
            }
        }

        private static void NaturalizeExposedRootCaveTile(
            int x,
            int y,
            OlympusRootCaveDepthBand depthBand)
        {
            Tile tile = Framing.GetTileSafely(x, y);
            if (!tile.HasTile || !IsRootCaveConvertibleTerrain(tile.TileType))
                return;

            float patchNoise = MathF.Sin(x * 0.083f + y * 0.027f) +
                MathF.Sin(x * 0.022f - y * 0.071f) * 0.74f;
            ushort replacement;
            if (depthBand == OlympusRootCaveDepthBand.Upper)
            {
                if (patchNoise > 0.68f)
                    replacement = TileID.JungleGrass;
                else if (patchNoise > -0.08f)
                    replacement = TileID.Grass;
                else if (patchNoise > -0.58f)
                    replacement = TileID.Dirt;
                else
                    replacement = TileID.ClayBlock;
            }
            else if (depthBand == OlympusRootCaveDepthBand.Middle)
            {
                if (patchNoise > 0.88f)
                    replacement = TileID.JungleGrass;
                else if (patchNoise > 0.36f)
                    replacement = TileID.Grass;
                else if (patchNoise > -0.02f)
                    replacement = TileID.Mud;
                else if (patchNoise > -0.52f)
                    replacement = TileID.Dirt;
                else
                    replacement = TileID.ClayBlock;
            }
            else
            {
                if (patchNoise > 1.08f)
                    replacement = TileID.JungleGrass;
                else if (patchNoise > 0.46f)
                    replacement = TileID.Mud;
                else if (patchNoise > -0.12f)
                    replacement = TileID.ClayBlock;
                else
                    replacement = TileID.Stone;
            }

            tile.TileType = replacement;
            tile.IsHalfBlock = false;
            tile.Slope = SlopeType.Solid;
        }

        private static bool IsRootCaveConvertibleTerrain(ushort tileType)
        {
            return tileType == TileID.Stone ||
                tileType == TileID.Dirt ||
                tileType == TileID.Grass ||
                tileType == TileID.JungleGrass ||
                tileType == TileID.ClayBlock ||
                tileType == TileID.Mud ||
                tileType == TileID.SnowBlock ||
                tileType == TileID.IceBlock;
        }

        private static void PlaceRootCaveChests(SacredValleyProfile profile, int deepY)
        {
            int top = ClampInt(profile.TopY + 36, 16, Main.maxTilesY - 16);
            int bottom = ClampInt(deepY + 70, top + 1, Main.maxTilesY - 16);
            int targetCount = ClampInt(profile.PlainHalfWidth / 40, 3, 5);
            var placedPositions = new List<Point>(targetCount);
            int placed = PlacePreparedRootCaveChestSites(top, bottom, targetCount, placedPositions);

            UpdateRootCaveBounds();

            global::Luxcinder.Luxcinder mod = ModContent.GetInstance<global::Luxcinder.Luxcinder>();
            if (placed < targetCount)
                mod.Logger.Warn($"[OlympusRange] Root cave chests: placed {placed}/{targetCount}.");
            else
                mod.Logger.Info($"[OlympusRange] Root cave chests: placed {placed}/{targetCount}.");

            RootCaveCells.Clear();
        }

        private static bool CanPlaceRootCaveChestAt(int leftX, int floorY)
        {
            int foundationLeft = leftX - 1;
            int foundationRight = leftX + 2;
            for (int x = foundationLeft; x <= foundationRight; x++)
            {
                Tile floor = Framing.GetTileSafely(x, floorY);
                if (!floor.HasTile || !Main.tileSolid[floor.TileType] || Main.tileSolidTop[floor.TileType])
                    return false;

                for (int y = floorY - 4; y <= floorY - 1; y++)
                {
                    Tile space = Framing.GetTileSafely(x, y);
                    if (!RootCaveCells.Contains(new Point(x, y)) ||
                        space.HasTile ||
                        space.LiquidAmount > 0 ||
                        !OlympusRangeCaveEcology.IsRootCaveWall(space.WallType))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static int PlacePreparedRootCaveChestSites(
            int top,
            int bottom,
            int requestedCount,
            List<Point> placedPositions)
        {
            var anchors = new List<Point>();
            foreach (Point cell in RootCaveCells)
            {
                if (cell.Y >= top && cell.Y <= bottom - 5)
                    anchors.Add(cell);
            }
            Shuffle(anchors);

            int placed = 0;
            int maximumAttempts = Math.Min(anchors.Count, Math.Max(48, requestedCount * 64));
            for (int i = 0; i < maximumAttempts && placed < requestedCount; i++)
            {
                Point candidate = new(anchors[i].X + 1, anchors[i].Y + 4);
                if (!IsFarEnoughFromPoints(candidate, placedPositions, 28))
                    continue;

                Tile[,] snapshot = CaptureRootCaveChestSite(candidate.X, candidate.Y);
                if (!PrepareRootCaveChestSite(candidate.X, candidate.Y))
                    continue;

                if (!TryPlaceRootCaveChest(candidate, notNearOtherChests: false))
                {
                    RestoreRootCaveChestSite(candidate.X, candidate.Y, snapshot);
                    continue;
                }

                placedPositions.Add(candidate);
                placed++;
            }

            return placed;
        }

        private static bool PrepareRootCaveChestSite(int leftX, int floorY)
        {
            int foundationLeft = leftX - 1;
            int foundationRight = leftX + 2;
            if (foundationLeft < 12 || foundationRight >= Main.maxTilesX - 12 ||
                floorY < 16 || floorY >= Main.maxTilesY - 12)
            {
                return false;
            }

            for (int x = foundationLeft; x <= foundationRight; x++)
            {
                Tile floor = Framing.GetTileSafely(x, floorY);
                if (floor.HasTile && IsProtectedRootCaveTile(floor.TileType))
                    return false;

                for (int y = floorY - 4; y <= floorY - 1; y++)
                {
                    Tile space = Framing.GetTileSafely(x, y);
                    if (space.HasTile && IsProtectedRootCaveTile(space.TileType))
                        return false;
                }
            }

            for (int x = foundationLeft; x <= foundationRight; x++)
            {
                for (int y = floorY - 4; y <= floorY - 1; y++)
                {
                    ClearTile(x, y);
                    Tile space = Framing.GetTileSafely(x, y);
                    space.WallType = SelectRootCaveWall(x, y);
                    space.WallColor = 0;
                    RootCaveCells.Add(new Point(x, y));
                }

                SetTile(x, floorY, TileID.Stone);
            }

            WorldGen.RangeFrame(foundationLeft - 1, floorY - 5, foundationRight + 1, floorY + 1);
            return CanPlaceRootCaveChestAt(leftX, floorY);
        }

        private static Tile[,] CaptureRootCaveChestSite(int leftX, int floorY)
        {
            var snapshot = new Tile[4, 5];
            for (int offsetX = 0; offsetX < 4; offsetX++)
            {
                for (int offsetY = 0; offsetY < 5; offsetY++)
                {
                    snapshot[offsetX, offsetY] = new Tile();
                    snapshot[offsetX, offsetY].CopyFrom(
                        Framing.GetTileSafely(leftX - 1 + offsetX, floorY - 4 + offsetY));
                }
            }

            return snapshot;
        }

        private static void RestoreRootCaveChestSite(int leftX, int floorY, Tile[,] snapshot)
        {
            for (int offsetX = 0; offsetX < 4; offsetX++)
            {
                for (int offsetY = 0; offsetY < 5; offsetY++)
                {
                    Framing.GetTileSafely(leftX - 1 + offsetX, floorY - 4 + offsetY)
                        .CopyFrom(snapshot[offsetX, offsetY]);
                }
            }

            WorldGen.RangeFrame(leftX - 2, floorY - 5, leftX + 3, floorY + 1);
        }

        private static bool TryPlaceRootCaveChest(Point candidate, bool notNearOtherChests)
        {
            int chestIndex = WorldGen.PlaceChest(
                candidate.X,
                candidate.Y - 1,
                TileID.Containers,
                notNearOtherChests,
                style: 0);
            if (chestIndex < 0 || chestIndex >= Main.maxChests || Main.chest[chestIndex] == null)
                return false;

            FillRootCaveChest(Main.chest[chestIndex]);
            return true;
        }

        private static bool IsFarEnoughFromPoints(Point candidate, List<Point> placedPositions, int minimumSeparation)
        {
            int minimumDistanceSquared = minimumSeparation * minimumSeparation;
            for (int i = 0; i < placedPositions.Count; i++)
            {
                int deltaX = candidate.X - placedPositions[i].X;
                int deltaY = candidate.Y - placedPositions[i].Y;
                if (deltaX * deltaX + deltaY * deltaY < minimumDistanceSquared)
                    return false;
            }

            return true;
        }

        private static void Shuffle(List<Point> points)
        {
            for (int i = points.Count - 1; i > 0; i--)
            {
                int swapIndex = WorldGen.genRand.Next(i + 1);
                (points[i], points[swapIndex]) = (points[swapIndex], points[i]);
            }
        }

        private static void FillRootCaveChest(Chest chest)
        {
            OlympusRootCaveDepthBand depthBand = OlympusRootCaveDepthBand.Upper;
            OlympusRangeCaveEcology.TryGetDepthBand(chest.x, chest.y, out depthBand);

            int slot = 0;
            AddChestItem(chest, ref slot, ItemID.Rope, WorldGen.genRand.Next(28, 61));
            AddChestItem(chest, ref slot, ItemID.Torch, WorldGen.genRand.Next(14, 33));
            AddChestItem(chest, ref slot, ItemID.LesserHealingPotion, WorldGen.genRand.Next(2, 6));

            if (depthBand != OlympusRootCaveDepthBand.Upper)
                AddChestItem(chest, ref slot, ItemID.Glowstick, WorldGen.genRand.Next(12, 29));

            if (WorldGen.genRand.NextFloat() < 0.78f)
                AddChestItem(chest, ref slot, ItemID.RecallPotion, WorldGen.genRand.Next(1, 4));
            float utilityPotionChance = depthBand switch
            {
                OlympusRootCaveDepthBand.Upper => 0.52f,
                OlympusRootCaveDepthBand.Middle => 0.68f,
                _ => 0.82f
            };
            if (WorldGen.genRand.NextFloat() < utilityPotionChance)
            {
                int[] utilityPotions =
                {
                    ItemID.ShinePotion,
                    ItemID.MiningPotion,
                    ItemID.SpelunkerPotion,
                    ItemID.HunterPotion
                };
                AddChestItem(
                    chest,
                    ref slot,
                    utilityPotions[WorldGen.genRand.Next(utilityPotions.Length)],
                    WorldGen.genRand.Next(1, 3));
            }
            if (WorldGen.genRand.NextFloat() < 0.42f)
                AddChestItem(chest, ref slot, ItemID.Bomb, WorldGen.genRand.Next(2, 6));

            int silverCoins = depthBand switch
            {
                OlympusRootCaveDepthBand.Upper => WorldGen.genRand.Next(9, 31),
                OlympusRootCaveDepthBand.Middle => WorldGen.genRand.Next(18, 46),
                _ => WorldGen.genRand.Next(28, 61)
            };
            AddChestItem(chest, ref slot, ItemID.SilverCoin, silverCoins);

            if (depthBand == OlympusRootCaveDepthBand.Deep)
            {
                AddChestItem(chest, ref slot, ItemID.GoldCoin, WorldGen.genRand.Next(1, 3));
                if (WorldGen.genRand.NextFloat() < 0.28f)
                    AddChestItem(chest, ref slot, ItemID.Dynamite, 1);
            }

            float accessoryChance = depthBand switch
            {
                OlympusRootCaveDepthBand.Upper => 0.24f,
                OlympusRootCaveDepthBand.Middle => 0.34f,
                _ => 0.44f
            };
            if (WorldGen.genRand.NextFloat() < accessoryChance)
            {
                int[] accessories =
                {
                    ItemID.Aglet,
                    ItemID.Radar,
                    ItemID.ClimbingClaws,
                    ItemID.ShoeSpikes,
                    ItemID.BandofRegeneration
                };
                AddChestItem(
                    chest,
                    ref slot,
                    accessories[WorldGen.genRand.Next(accessories.Length)],
                    1);
            }
        }

        private static void AddChestItem(Chest chest, ref int slot, int itemType, int stack)
        {
            if (chest == null || slot < 0 || slot >= Chest.maxItems || itemType <= ItemID.None || stack <= 0)
                return;

            chest.item[slot].SetDefaults(itemType);
            chest.item[slot].stack = stack;
            slot++;
        }

        private static void PlaceChapterOneBookCaches(OlympusRangeContext context)
        {
            int leftMountainX = context.Region.StartX + (int)Math.Round(context.Region.Width * 0.28f);
            int leftSurfaceY = GetMountainSurfaceTarget(context, leftMountainX);
            int mountainBottomY = context.BaseSurfaceY + context.Settings.MountainFillDepth;
            int leftRoomY = ClampInt(
                (int)Math.Round(MathHelper.Lerp(leftSurfaceY, mountainBottomY, 0.52f)),
                leftSurfaceY + 18,
                mountainBottomY - 12);

            int rightMountainOffset = Math.Max(
                context.Settings.CentralGapHalfWidth + context.Settings.MountainEdgeBuffer + 32,
                (int)Math.Round(context.Region.Width * 0.20f));
            int lowerRoomX = ClampInt(
                context.Region.CenterX + rightMountainOffset,
                context.Region.StartX + 20,
                context.Region.EndX - 20);
            int lowerRoomY = ClampInt(
                context.BaseSurfaceY + (int)Math.Round(context.Settings.MountainFillDepth * 0.72f),
                context.BaseSurfaceY + 28,
                mountainBottomY - 12);

            bool logbookPlaced = TryBuildStoryBookChamber(
                lowerRoomX,
                lowerRoomY,
                ModContent.ItemType<StrandedLogbook>());
            bool prayerPlaced = TryPlaceRuinsSite(
                leftMountainX,
                leftRoomY + FateEntrustedStatue.TileHeight / 2,
                RuinsSiteId.FateEntrustedStatue,
                WallID.StoneSlab);
            bool fairyTalePlaced = context.HasTempleProfile && TryPlaceTempleRuinsSite(
                context.TempleProfile,
                RuinsSiteId.AncientRomanGate);

            global::Luxcinder.Luxcinder mod = ModContent.GetInstance<global::Luxcinder.Luxcinder>();
            if (!logbookPlaced || !prayerPlaced || !fairyTalePlaced)
            {
                mod.Logger.Warn(
                    $"[OlympusRange] Chapter one book caches: logbook={logbookPlaced}, prayer={prayerPlaced}, fairyTale={fairyTalePlaced}.");
            }
        }

        private static int GetMountainSurfaceTarget(OlympusRangeContext context, int worldX)
        {
            int index = worldX - context.Region.StartX;
            if (index >= 0 && index < context.MountainSurfaceTargets.Length &&
                context.MountainSurfaceTargets[index] > 0)
            {
                return context.MountainSurfaceTargets[index];
            }

            return context.BaseSurfaceY;
        }

        private static bool TryBuildStoryBookChamber(int centerX, int centerY, int itemType)
        {
            const int HalfWidth = 6;
            const int HalfHeight = 4;
            int left = centerX - HalfWidth;
            int right = centerX + HalfWidth;
            int top = centerY - HalfHeight;
            int bottom = centerY + HalfHeight;
            if (left < 12 || right >= Main.maxTilesX - 12 || top < 12 || bottom >= Main.maxTilesY - 12)
                return false;

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    bool shell = x == left || x == right || y == top || y == bottom;
                    if (shell)
                    {
                        SetTile(x, y, TileID.StoneSlab);
                        continue;
                    }

                    ClearTile(x, y);
                    Tile interior = Framing.GetTileSafely(x, y);
                    interior.WallType = WallID.StoneSlab;
                    interior.WallColor = 0;
                }
            }

            int chestIndex = WorldGen.PlaceChest(
                centerX - 1,
                bottom - 1,
                TileID.Containers,
                notNearOtherChests: false,
                style: 1);
            if (chestIndex < 0 || chestIndex >= Main.maxChests || Main.chest[chestIndex] == null)
                return false;

            int slot = 0;
            AddChestItem(Main.chest[chestIndex], ref slot, itemType, 1);
            AddChestItem(Main.chest[chestIndex], ref slot, ItemID.Torch, WorldGen.genRand.Next(8, 17));
            WorldGen.RangeFrame(left - 1, top - 1, right + 1, bottom + 1);
            return true;
        }

        private static bool TryPlaceTempleRuinsSite(TempleProfile profile, RuinsSiteId siteId)
        {
            int preferredX = profile.CenterX + Math.Max(4, profile.IslandHalfWidth / 3);
            for (int offset = 0; offset <= profile.IslandHalfWidth / 2; offset++)
            {
                int[] candidates = offset == 0
                    ? new[] { preferredX }
                    : new[] { preferredX - offset, preferredX + offset };
                foreach (int centerX in candidates)
                {
                    int floorY = FindGrassSurfaceY(centerX, profile.Bounds.Top, profile.Bounds.Bottom);
                    if (floorY <= 0)
                        continue;

                    if (TryPlaceRuinsSite(centerX, floorY, siteId, WallID.None))
                        return true;
                }
            }

            return false;
        }

        private static bool TryPlaceRuinsSite(
            int centerX,
            int foundationY,
            RuinsSiteId siteId,
            ushort interiorWallType)
        {
            RuinsSiteInfo info = RuinsBuildingShared.GetInfo(siteId);
            int left = centerX - info.Width / 2;
            int top = foundationY - info.Height;
            int right = left + info.Width - 1;
            if (left < 12 || right >= Main.maxTilesX - 12 || top < 12 || foundationY >= Main.maxTilesY - 12)
                return false;

            for (int x = left - 1; x <= right + 1; x++)
            {
                for (int y = top - 1; y < foundationY; y++)
                {
                    ClearTile(x, y);
                    Tile tile = Framing.GetTileSafely(x, y);
                    tile.LiquidAmount = 0;
                    if (interiorWallType != WallID.None && x >= left && x <= right && y >= top)
                    {
                        tile.WallType = interiorWallType;
                        tile.WallColor = 0;
                    }
                }
            }

            for (int x = left; x <= right; x++)
                SetTile(x, foundationY, TileID.StoneSlab);

            Point topLeft = new(left, top);
            if (!RuinsBuildingPlacement.TryPlacePreparedSite(siteId, topLeft))
            {
                ClearSlabFoundation(left, right, foundationY);
                return false;
            }

            return true;
        }

        private static bool IsProtectedRootCaveTile(ushort tileType)
        {
            return IsFrameImportant(tileType) ||
                IsDungeonTile(tileType);
        }

        private static bool IsDungeonTile(ushort tileType)
        {
            return tileType == TileID.BlueDungeonBrick ||
                tileType == TileID.GreenDungeonBrick ||
                tileType == TileID.PinkDungeonBrick ||
                tileType == TileID.LihzahrdBrick;
        }

        private static bool GetDungeonXSpan(out int minX, out int maxX)
        {
            minX = int.MaxValue;
            maxX = int.MinValue;
            bool found = false;

            const int XStep = 3;
            const int YStep = 6;
            for (int x = 10; x < Main.maxTilesX - 10; x += XStep)
            {
                for (int y = 10; y < Main.maxTilesY - 10; y += YStep)
                {
                    Tile tile = Main.tile[x, y];
                    if (tile == null || !tile.HasTile || !IsDungeonTile(tile.TileType))
                        continue;

                    found = true;
                    if (x < minX)
                        minX = x;
                    if (x > maxX)
                        maxX = x;
                    break;
                }
            }

            if (!found)
            {
                minX = 0;
                maxX = 0;
                return false;
            }

            return true;
        }

        private static bool IsNaturalTerrainTile(ushort tileType)
        {
            return tileType == TileID.Dirt
                   || tileType == TileID.Grass
                   || tileType == TileID.Stone
                   || tileType == TileID.ClayBlock
                   || tileType == TileID.Mud
                   || tileType == TileID.JungleGrass
                   || tileType == TileID.SnowBlock
                   || tileType == TileID.IceBlock
                   || IsDesertTile(tileType)
                   || IsEvilTile(tileType);
        }

        private static void DecorateForestAroundValley(SacredValleyProfile profile, int radius)
        {
            int left = ClampInt(profile.CenterX - radius, 10, Main.maxTilesX - 10);
            int right = ClampInt(profile.CenterX + radius, 10, Main.maxTilesX - 10);
            int top = ClampInt(profile.TopY - 12, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(profile.Bounds.Bottom + radius, 10, Main.maxTilesY - 10);
            GetPortalReservedBounds(profile, out int portalLeft, out int portalRight, out int portalTop, out int portalBottom);

            for (int x = left; x <= right; x++)
            {
                if (!TryFindSurfaceY(x, top, bottom, out int surfaceY))
                    continue;
                if (IsInPortalBounds(x, surfaceY, portalLeft, portalRight, portalTop, portalBottom))
                    continue;
                if (x >= profile.Bounds.Left - 4 &&
                    x <= profile.Bounds.Right + 4 &&
                    surfaceY >= profile.Bounds.Top - 6 &&
                    surfaceY <= profile.Bounds.Bottom + 6)
                {
                    continue;
                }

                int decorationY = surfaceY - 1;
                Tile decorationSpace = Framing.GetTileSafely(x, decorationY);
                if (decorationSpace.WallType != WallID.None ||
                    RootCaveCells.Contains(new Point(x, decorationY)))
                {
                    continue;
                }

                if (WorldGen.genRand.NextFloat() < 0.07f)
                    WorldGen.PlaceTile(x, decorationY, TileID.Plants, mute: true, forced: true);
            }
        }

        private static bool TryFindSurfaceY(int x, int startY, int endY, out int surfaceY)
        {
            surfaceY = -1;
            int top = ClampInt(startY, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(endY, 10, Main.maxTilesY - 10);
            if (bottom < top)
                return false;

            for (int y = top; y <= bottom; y++)
            {
                Tile tile = Framing.GetTileSafely(x, y);
                if (tile.HasTile)
                {
                    surfaceY = y;
                    return true;
                }
            }

            return false;
        }

        private static void PreclearTempleArea(TempleProfile profile, SacredValleyProfile? valleyProfile)
        {
            IslandBounds bounds = profile.Bounds;
            int down = ClampInt(profile.IslandHeight + 12, 16, 90);
            int maxBottom = bounds.Bottom + down;
            if (valleyProfile.HasValue)
                maxBottom = Math.Min(maxBottom, valleyProfile.Value.TopY - 4);

            ClearTilesAndWallsInRect(bounds.Left - 6, bounds.Right + 6, bounds.Top - 6, maxBottom);
            ClearBackgroundInRect(bounds.Left - 10, bounds.Right + 10, bounds.Top - 8, maxBottom + 12);
        }

        private static void SealTempleIsland(TempleProfile profile)
        {
            IslandBounds bounds = profile.Bounds;
            int left = bounds.Left;
            int right = bounds.Right;
            int top = bounds.Top;
            int bottom = bounds.Bottom;
            int centerX = profile.CenterX;
            int centerY = profile.CenterY;
            int islandHalfWidth = Math.Max(1, profile.IslandHalfWidth);
            int islandHeight = Math.Max(1, profile.IslandHeight);
            int plateauTopY = ClampInt(profile.PlateauTopY, top, bottom);

            for (int x = left; x <= right; x++)
            {
                float dxAbs = Math.Abs((x - centerX) / (float)islandHalfWidth);
                if (dxAbs > 1f)
                    continue;

                int colTop = plateauTopY;
                int colBottom = GetTempleColumnBottom(centerX, centerY, islandHalfWidth, islandHeight, x, top, bottom);

                for (int y = colTop; y <= colBottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (tile.HasTile)
                        continue;

                    ushort tileType;
                    if (y <= colTop + 1)
                        tileType = TileID.Grass;
                    else if (y <= colTop + 5)
                        tileType = TileID.Dirt;
                    else
                        tileType = TileID.Stone;

                    SetTile(x, y, tileType);
                }
            }

            WorldGen.RangeFrame(left - 1, top - 1, right + 1, bottom + 1);
        }

        private static int GetTempleColumnBottom(int centerX, int centerY, int islandHalfWidth, int islandHeight, int x, int top, int bottom)
        {
            float dxAbs = Math.Abs((x - centerX) / (float)Math.Max(1, islandHalfWidth));
            if (dxAbs >= 1f)
                return top;

            const float BottomFlatRatio = 0.18f;
            float t = dxAbs;
            float flatT = MathHelper.Clamp((t - BottomFlatRatio) / Math.Max(0.0001f, 1f - BottomFlatRatio), 0f, 1f);
            float heightFactor = 1f - flatT;
            heightFactor = SmoothStep(heightFactor);

            int height = (int)Math.Round(islandHeight * heightFactor);
            if (t <= BottomFlatRatio)
                height = islandHeight;

            int colBottom = centerY + height;
            if (colBottom < top + 2)
                colBottom = top + 2;
            if (colBottom > bottom)
                colBottom = bottom;
            return colBottom;
        }

        private static void ClearBackgroundBetweenIslands(IslandBounds lower, IslandBounds upper)
        {
            int top = ClampInt(upper.Bottom + 1, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(lower.Top - 1, 10, Main.maxTilesY - 10);
            if (bottom <= top)
                return;

            int left = ClampInt(Math.Min(lower.Left, upper.Left), 10, Main.maxTilesX - 10);
            int right = ClampInt(Math.Max(lower.Right, upper.Right), 10, Main.maxTilesX - 10);

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (tile.WallType != 0)
                    {
                        tile.WallType = 0;
                        tile.WallColor = 0;
                    }
                }
            }

            WorldGen.RangeFrame(left - 1, top - 1, right + 1, bottom + 1);
        }

        private static void ClearBackgroundInRect(int left, int right, int top, int bottom)
        {
            int clampedLeft = ClampInt(left, 10, Main.maxTilesX - 10);
            int clampedRight = ClampInt(right, 10, Main.maxTilesX - 10);
            int clampedTop = ClampInt(top, 10, Main.maxTilesY - 10);
            int clampedBottom = ClampInt(bottom, 10, Main.maxTilesY - 10);
            if (clampedRight < clampedLeft || clampedBottom < clampedTop)
                return;

            for (int x = clampedLeft; x <= clampedRight; x++)
            {
                for (int y = clampedTop; y <= clampedBottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (tile.WallType != 0)
                    {
                        tile.WallType = 0;
                        tile.WallColor = 0;
                    }
                }
            }

            WorldGen.RangeFrame(clampedLeft - 1, clampedTop - 1, clampedRight + 1, clampedBottom + 1);
        }

        private static void ClearTilesAndWallsInRect(int left, int right, int top, int bottom)
        {
            int clampedLeft = ClampInt(left, 10, Main.maxTilesX - 10);
            int clampedRight = ClampInt(right, 10, Main.maxTilesX - 10);
            int clampedTop = ClampInt(top, 10, Main.maxTilesY - 10);
            int clampedBottom = ClampInt(bottom, 10, Main.maxTilesY - 10);
            if (clampedRight < clampedLeft || clampedBottom < clampedTop)
                return;

            for (int x = clampedLeft; x <= clampedRight; x++)
            {
                for (int y = clampedTop; y <= clampedBottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    ClearTile(x, y);
                    if (tile.WallType != 0)
                    {
                        tile.WallType = 0;
                        tile.WallColor = 0;
                    }
                }
            }

            WorldGen.RangeFrame(clampedLeft - 1, clampedTop - 1, clampedRight + 1, clampedBottom + 1);
        }

        private static void DecorateTempleSanctuaryIsland(int left, int right, int top, int bottom, int plateauTopY)
        {
            const float PlantChance = 0.10f;
            const float SaplingChance = 0.08f;

            for (int x = left + 2; x <= right - 2; x++)
            {
                float roll = WorldGen.genRand.NextFloat();
                if (roll > (PlantChance + SaplingChance))
                    continue;

                int surfaceY = FindGrassSurfaceY(x, top, bottom);
                if (surfaceY <= 0)
                    continue;
                if (surfaceY < plateauTopY - 2)
                    continue;

                Tile above = Main.tile[x, surfaceY - 1];
                if (above != null && (above.HasTile || above.LiquidAmount > 0))
                    continue;

                if (roll <= SaplingChance)
                {
                    ForceGrowTree(x, surfaceY, 20);
                }
                else
                {
                    WorldGen.PlaceTile(x, surfaceY - 1, TileID.Plants, true);
                }
            }

            PlaceRandomStatues(left, right, top, bottom, plateauTopY);
        }

        private static void PlaceRandomStatues(int left, int right, int top, int bottom, int plateauTopY)
        {
            int attempts = 10;
            int placed = 0;
            int maxPlaced = 3;

            for (int i = 0; i < attempts && placed < maxPlaced; i++)
            {
                int x = WorldGen.genRand.Next(left + 6, right - 6);
                int surfaceY = FindGrassSurfaceY(x, top, bottom);
                if (surfaceY <= 0 || surfaceY < plateauTopY - 2)
                    continue;

                if (!HasVerticalClearance(x, surfaceY - 1, 10))
                    continue;

                int style = WorldGen.genRand.Next(0, 18);
                if (WorldGen.PlaceObject(x, surfaceY - 1, TileID.Statues, true, style))
                    placed++;
            }
        }

        private enum MountainEcologyBand
        {
            Foothill,
            Montane,
            Alpine
        }

        private static void BuildMountainEcology(
            OlympusRangeRegion region,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            int noTreeHalfWidth = settings.CentralGapHalfWidth + settings.CentralGapExtraWidth + settings.MountainEdgeBuffer + 8;
            int leftStart = ClampInt(region.StartX + 4, 10, Main.maxTilesX - 10);
            int leftEnd = ClampInt(region.CenterX - noTreeHalfWidth, 10, Main.maxTilesX - 10);
            int rightStart = ClampInt(region.CenterX + noTreeHalfWidth, 10, Main.maxTilesX - 10);
            int rightEnd = ClampInt(region.EndX - 4, 10, Main.maxTilesX - 10);

            if (leftEnd > leftStart)
                BuildMountainSideEcology(leftStart, leftEnd, baseSurfaceY, settings);
            if (rightEnd > rightStart)
                BuildMountainSideEcology(rightStart, rightEnd, baseSurfaceY, settings);
        }

        private static void BuildMountainSideEcology(
            int startX,
            int endX,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            ShapeMountainSurfaceLandforms(startX, endX, baseSurfaceY, settings);
            DecorateMountainGroundCover(startX, endX, baseSurfaceY, settings);
            DecorateMountainTrees(startX, endX, baseSurfaceY, settings);
        }

        private static void ShapeMountainSurfaceLandforms(
            int startX,
            int endX,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            int width = Math.Max(1, endX - startX + 1);
            int hummockAttempts = ClampInt(width / 62, 3, 16);
            int outcropAttempts = ClampInt(width / 46, 4, 22);
            int butteAttempts = ClampInt(width / 150, 2, 8);

            for (int attempt = 0; attempt < hummockAttempts; attempt++)
            {
                int centerX = WorldGen.genRand.Next(startX + 5, endX - 4);
                if (!TryFindSurfaceY(centerX, out int centerSurfaceY))
                    continue;

                float heightT = GetMountainHeightT(centerSurfaceY, baseSurfaceY, settings);
                if (GetMountainEcologyBand(heightT) == MountainEcologyBand.Alpine)
                    continue;

                BuildMountainHummock(
                    centerX,
                    WorldGen.genRand.Next(4, 9),
                    WorldGen.genRand.Next(2, 5),
                    settings);
            }

            for (int attempt = 0; attempt < outcropAttempts; attempt++)
            {
                int centerX = WorldGen.genRand.Next(startX + 4, endX - 3);
                if (!TryFindSurfaceY(centerX, out int centerSurfaceY))
                    continue;

                float heightT = GetMountainHeightT(centerSurfaceY, baseSurfaceY, settings);
                BuildMountainRockOutcrop(
                    centerX,
                    WorldGen.genRand.Next(2, heightT > 0.68f ? 6 : 5),
                    WorldGen.genRand.Next(2, heightT > 0.68f ? 6 : 4),
                    heightT,
                    settings);
            }

            for (int attempt = 0; attempt < butteAttempts; attempt++)
            {
                int centerX = WorldGen.genRand.Next(startX + 8, endX - 7);
                if (!TryFindSurfaceY(centerX, out int centerSurfaceY))
                    continue;

                float heightT = GetMountainHeightT(centerSurfaceY, baseSurfaceY, settings);
                if (heightT < 0.55f)
                    continue;

                BuildMountainButte(
                    centerX,
                    WorldGen.genRand.Next(3, heightT > 0.78f ? 7 : 5),
                    WorldGen.genRand.Next(7, heightT > 0.78f ? 16 : 11),
                    heightT,
                    settings);
            }
        }

        private static void BuildMountainHummock(
            int centerX,
            int halfWidth,
            int maximumHeight,
            OlympusRangeSettings settings)
        {
            for (int offsetX = -halfWidth; offsetX <= halfWidth; offsetX++)
            {
                int x = centerX + offsetX;
                if (!TryFindSurfaceY(x, out int surfaceY))
                    continue;

                float normalized = offsetX / (float)Math.Max(1, halfWidth);
                float profile = MathF.Sin((normalized + 1f) * MathHelper.PiOver2);
                int height = Math.Max(0, (int)MathF.Round(profile * maximumHeight + WorldGen.genRand.NextFloat(-0.45f, 0.45f)));
                for (int layer = height; layer >= 0; layer--)
                {
                    int y = surfaceY - layer;
                    bool snowy = IsInSpaceLayer(y);
                    ushort tileType;
                    if (layer == height && snowy)
                        tileType = TileID.SnowBlock;
                    else if (layer == height)
                        tileType = TileID.Grass;
                    else
                        tileType = TileID.Dirt;
                    SetTile(x, y, tileType);
                }
            }
        }

        private static void BuildMountainRockOutcrop(
            int centerX,
            int halfWidth,
            int maximumHeight,
            float heightT,
            OlympusRangeSettings settings)
        {
            for (int offsetX = -halfWidth; offsetX <= halfWidth; offsetX++)
            {
                int x = centerX + offsetX;
                if (!TryFindSurfaceY(x, out int surfaceY))
                    continue;

                float normalized = Math.Abs(offsetX) / (float)Math.Max(1, halfWidth);
                float profile = 1f - normalized;
                int height = Math.Max(0, (int)MathF.Round(profile * maximumHeight + WorldGen.genRand.NextFloat(-0.6f, 0.65f)));
                for (int layer = height; layer >= 0; layer--)
                {
                    int y = surfaceY - layer;
                    bool snowCap = heightT > 0.68f && layer == height &&
                        IsInSpaceLayer(y) && WorldGen.genRand.NextFloat() < 0.72f;
                    SetTile(x, y, snowCap ? TileID.SnowBlock : TileID.Stone);
                }

                if (Math.Abs(offsetX) == halfWidth && height > 1)
                {
                    Tile side = Framing.GetTileSafely(x, surfaceY - height + 1);
                    if (offsetX < 0)
                        side.Slope = SlopeType.SlopeDownLeft;
                    else
                        side.Slope = SlopeType.SlopeDownRight;
                    side.IsHalfBlock = false;
                }
            }
        }

        private static void BuildMountainButte(
            int centerX,
            int halfWidth,
            int maximumHeight,
            float heightT,
            OlympusRangeSettings settings)
        {
            for (int offsetX = -halfWidth; offsetX <= halfWidth; offsetX++)
            {
                int x = centerX + offsetX;
                if (!TryFindSurfaceY(x, out int surfaceY))
                    continue;

                float normalized = Math.Abs(offsetX) / (float)Math.Max(1, halfWidth);
                float profile = MathF.Max(0f, 1f - normalized * normalized * 0.85f);
                int height = Math.Max(0, (int)MathF.Round(profile * maximumHeight + WorldGen.genRand.NextFloat(-1.6f, 0.2f)));
                int columnTop = height;
                for (int layer = columnTop; layer >= 0; layer--)
                {
                    int y = surfaceY - layer;
                    bool snowy = layer >= columnTop - 1 && IsInSpaceLayer(y);
                    if (layer == columnTop && snowy)
                        SetTile(x, y, TileID.SnowBlock);
                    else
                        SetTile(x, y, TileID.Stone);
                }
            }
        }

        private static void DecorateMountainGroundCover(
            int startX,
            int endX,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            bool hasCtx = TryGetContext(out OlympusRangeContext ctx) && ctx != null && ctx.MountainSurfaceTargets != null;
            for (int x = startX; x <= endX; x++)
            {
                if (!TryFindSurfaceY(x, out int surfaceY))
                    continue;

                if (hasCtx)
                {
                    int idx = x - ctx.Region.StartX;
                    if (idx >= 0 && idx < ctx.MountainSurfaceTargets.Length)
                    {
                        int top = ctx.MountainSurfaceTargets[idx];
                        if (top > 0 && Math.Abs(surfaceY - top) > 3)
                            continue;
                    }
                    if (ctx.HasValleyProfile)
                    {
                        int sY = ctx.ValleyProfile.TopY;
                        if (IsInSaddleBelt(x, surfaceY, sY, ctx.ValleyProfile))
                            continue;
                    }
                }

                Tile surface = Framing.GetTileSafely(x, surfaceY);
                Tile above = Framing.GetTileSafely(x, surfaceY - 1);
                if (!surface.HasTile || above.HasTile || above.LiquidAmount > 0)
                    continue;

                float heightT = GetMountainHeightT(surfaceY, baseSurfaceY, settings);
                MountainEcologyBand band = GetMountainEcologyBand(heightT);

                float plantChance = band switch
                {
                    MountainEcologyBand.Foothill => 0.34f,
                    MountainEcologyBand.Montane => 0.21f,
                    _ => 0.025f
                };
                float stoneDetailChance = band switch
                {
                    MountainEcologyBand.Foothill => 0.055f,
                    MountainEcologyBand.Montane => 0.12f,
                    _ => 0.20f
                };

                float roll = WorldGen.genRand.NextFloat();
                if (roll < plantChance && surface.TileType == TileID.Grass)
                {
                    ushort plantType = WorldGen.genRand.NextFloat() < 0.28f
                        ? TileID.Plants2
                        : TileID.Plants;
                    WorldGen.PlaceTile(x, surfaceY - 1, plantType, mute: true, forced: true);
                }
                else if (roll < plantChance + stoneDetailChance)
                {
                    WorldGen.PlaceTile(x, surfaceY - 1, TileID.SmallPiles, mute: true, forced: true);
                }
            }
        }

        private static void DecorateMountainTrees(
            int startX,
            int endX,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            bool hasCtx = TryGetContext(out OlympusRangeContext tctx) && tctx != null && tctx.MountainSurfaceTargets != null;
            int lastTreeX = int.MinValue / 2;
            for (int x = startX; x <= endX; x++)
            {
                if (!TryFindSurfaceY(x, out int surfaceY))
                    continue;
                if (hasCtx)
                {
                    int idx = x - tctx.Region.StartX;
                    if (idx >= 0 && idx < tctx.MountainSurfaceTargets.Length)
                    {
                        int top = tctx.MountainSurfaceTargets[idx];
                        if (top > 0 && Math.Abs(surfaceY - top) > 3)
                            continue;
                    }
                    if (tctx.HasValleyProfile)
                    {
                        int sY = tctx.ValleyProfile.TopY;
                        if (IsInSaddleBelt(x, surfaceY, sY, tctx.ValleyProfile))
                            continue;
                    }
                }

                float heightT = GetMountainHeightT(surfaceY, baseSurfaceY, settings);
                MountainEcologyBand band = GetMountainEcologyBand(heightT);
                bool snowTree = false;
                float density;
                int minSpacing;
                int minClearance;

                if (band == MountainEcologyBand.Foothill)
                {
                    density = MathHelper.Lerp(0.34f, 0.26f, heightT / 0.38f);
                    minSpacing = 5;
                    minClearance = 20;
                }
                else if (band == MountainEcologyBand.Montane)
                {
                    float bandProgress = MathHelper.Clamp((heightT - 0.38f) / 0.34f, 0f, 1f);
                    density = MathHelper.Lerp(0.27f, 0.16f, bandProgress);
                    minSpacing = (int)MathF.Round(MathHelper.Lerp(7f, 11f, bandProgress));
                    minClearance = (int)MathF.Round(MathHelper.Lerp(18f, 15f, bandProgress));
                }
                else
                {
                    float bandProgress = MathHelper.Clamp((heightT - 0.72f) / 0.28f, 0f, 1f);
                    density = MathHelper.Lerp(0.06f, 0.02f, bandProgress);
                    minSpacing = (int)MathF.Round(MathHelper.Lerp(17f, 24f, bandProgress));
                    minClearance = 14;
                }

                if (x - lastTreeX < minSpacing || WorldGen.genRand.NextFloat() > density)
                    continue;

                if (ForceGrowTree(x, surfaceY, minClearance, snowTree))
                    lastTreeX = x;
            }
        }

        private static float GetMountainHeightT(
            int surfaceY,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            int heightSpan = Math.Max(30, baseSurfaceY - settings.PeakTargetY);
            return MathHelper.Clamp((baseSurfaceY - surfaceY) / (float)heightSpan, 0f, 1f);
        }

        private static MountainEcologyBand GetMountainEcologyBand(float heightT)
        {
            if (heightT < 0.38f)
                return MountainEcologyBand.Foothill;
            if (heightT < 0.72f)
                return MountainEcologyBand.Montane;
            return MountainEcologyBand.Alpine;
        }

        private static bool TryPrepareTreeSoil(int x, int surfaceY, bool snowTree)
        {
            if (surfaceY <= 5 || surfaceY >= Main.maxTilesY - 10)
                return false;

            Tile tile = Main.tile[x, surfaceY];
            if (tile == null || !tile.HasTile)
                return false;

            if (tile.TileType == TileID.Grass)
                return !snowTree;

            if (snowTree)
            {
                if (!IsSnowTile(tile.TileType))
                    return false;

                tile.TileType = TileID.SnowBlock;
                tile.HasTile = true;
                tile.IsHalfBlock = false;
                tile.Slope = SlopeType.Solid;
                WorldGen.SquareTileFrame(x, surfaceY, true);
                return true;
            }

            if (tile.TileType == TileID.Dirt || tile.TileType == TileID.Stone)
            {
                tile.TileType = TileID.Grass;
                tile.HasTile = true;
                tile.IsHalfBlock = false;
                tile.Slope = SlopeType.Solid;
                WorldGen.SquareTileFrame(x, surfaceY, true);
                return true;
            }

            return false;
        }

        private static bool ForceGrowTree(int x, int surfaceY, int clearance, bool snowTree = false)
        {
            // 祈祷之手两侧留 2 格，别让树冠/树干长进雕像里。
            if (OverlapsPrayerHandX(x - 2, x + 2))
                return false;

            if (!TryPrepareTreeSoil(x, surfaceY, snowTree))
                return false;

            int top = Math.Max(5, surfaceY - Math.Max(6, clearance));
            const int TrunkClearanceHalfWidth = 2;
            for (int clearX = x - TrunkClearanceHalfWidth; clearX <= x + TrunkClearanceHalfWidth; clearX++)
            {
                for (int y = surfaceY - 1; y >= top; y--)
                    ClearTile(clearX, y);
            }

            WorldGen.RangeFrame(
                x - TrunkClearanceHalfWidth - 1,
                top - 1,
                x + TrunkClearanceHalfWidth + 1,
                surfaceY);

            WorldGen.GrowTree(x, surfaceY);
            Tile trunk = Main.tile[x, surfaceY - 1];
            if (trunk != null && trunk.HasTile && trunk.TileType == TileID.Trees)
                return true;

            WorldGen.GrowTree(x, surfaceY);
            trunk = Main.tile[x, surfaceY - 1];
            if (trunk != null && trunk.HasTile && trunk.TileType == TileID.Trees)
                return true;

            return false;
        }

        private static bool HasVerticalClearance(int x, int startY, int height)
        {
            int top = Math.Max(5, startY - height);
            for (int y = startY; y >= top; y--)
            {
                Tile t = Main.tile[x, y];
                if (t != null && (t.HasTile || t.LiquidAmount > 0))
                    return false;
            }

            return true;
        }

        private static void ClearSacredValleyTrees(SacredValleyProfile profile)
        {
            int left = ClampInt(profile.Bounds.Left - 8, 10, Main.maxTilesX - 10);
            int right = ClampInt(profile.Bounds.Right + 8, 10, Main.maxTilesX - 10);
            int top = ClampInt(profile.TopY - 40, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(profile.TopY + 16, 10, Main.maxTilesY - 10);

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (!tile.HasTile || !IsSacredValleyTreeTile(tile.TileType))
                        continue;

                    WorldGen.KillTile(x, y, false, false, true);
                }
            }

            WorldGen.RangeFrame(left, top, right, bottom);
        }

        private static bool IsSacredValleyTreeTile(ushort tileType)
        {
            return tileType == TileID.Trees ||
                   tileType == TileID.Saplings ||
                   tileType == TileID.VanityTreeSakura ||
                   tileType == TileID.VanityTreeYellowWillow ||
                   tileType == TileID.VanityTreeSakuraSaplings;
        }

        private static void DecorateSacredValley(SacredValleyProfile profile)
        {
            GetPortalReservedBounds(profile, out int portalLeft, out int portalRight, out _, out _);
            int availableWidth = Math.Max(1, profile.Bounds.Right - profile.Bounds.Left - (portalRight - portalLeft));
            int treeTarget = ClampInt(availableWidth / 9, 10, 18);
            int treesPlaced = 0;
            int attempts = treeTarget * 14;

            for (int attempt = 0; attempt < attempts && treesPlaced < treeTarget; attempt++)
            {
                int x = WorldGen.genRand.Next(profile.Bounds.Left + 4, profile.Bounds.Right - 3);
                if (x >= portalLeft - 6 && x <= portalRight + 6)
                    continue;
                if (!TryFindSurfaceY(x, profile.TopY - 8, profile.TopY + 14, out int surfaceY))
                    continue;
                if (!HasTreeSpacing(x, profile.TopY - 28, profile.TopY + 4, 7))
                    continue;

                SacredValleyTreeKind treeKind = WorldGen.genRand.NextFloat() < 0.60f
                    ? SacredValleyTreeKind.YellowWillow
                    : SacredValleyTreeKind.Sakura;
                if (ForceGrowVanityTree(x, surfaceY, treeKind))
                    treesPlaced++;
            }

            for (int x = profile.Bounds.Left + 3; x <= profile.Bounds.Right - 3; x++)
            {
                if (x >= portalLeft && x <= portalRight)
                    continue;
                if (WorldGen.genRand.NextFloat() >= 0.16f)
                    continue;
                if (!TryFindSurfaceY(x, profile.TopY - 8, profile.TopY + 14, out int surfaceY))
                    continue;

                Tile above = Framing.GetTileSafely(x, surfaceY - 1);
                if (!above.HasTile && above.LiquidAmount == 0)
                    WorldGen.PlaceTile(x, surfaceY - 1, TileID.Plants, mute: true, forced: true);
            }
        }

        private static bool HasTreeSpacing(int x, int top, int bottom, int radius)
        {
            int left = ClampInt(x - radius, 10, Main.maxTilesX - 10);
            int right = ClampInt(x + radius, 10, Main.maxTilesX - 10);
            int scanTop = ClampInt(top, 10, Main.maxTilesY - 10);
            int scanBottom = ClampInt(bottom, 10, Main.maxTilesY - 10);
            for (int checkX = left; checkX <= right; checkX++)
            {
                for (int y = scanTop; y <= scanBottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(checkX, y);
                    if (tile.HasTile &&
                        (tile.TileType == TileID.VanityTreeSakura ||
                         tile.TileType == TileID.VanityTreeYellowWillow))
                        return false;
                }
            }

            return true;
        }

        private static bool ForceGrowVanityTree(
            int x,
            int surfaceY,
            SacredValleyTreeKind treeKind)
        {
            if (!TryPrepareTreeSoil(x, surfaceY, snowTree: false))
                return false;

            int top = Math.Max(5, surfaceY - 28);
            for (int clearX = x - 2; clearX <= x + 2; clearX++)
            {
                for (int y = surfaceY - 1; y >= top; y--)
                    ClearTile(clearX, y);
            }

            WorldGen.RangeFrame(x - 3, top - 1, x + 3, surfaceY);
            int saplingY = surfaceY - 1;
            int saplingStyle = treeKind == SacredValleyTreeKind.YellowWillow ? 1 : 0;
            ushort expectedTreeType = treeKind == SacredValleyTreeKind.YellowWillow
                ? TileID.VanityTreeYellowWillow
                : TileID.VanityTreeSakura;
            WorldGen.PlaceObject(
                x,
                saplingY,
                TileID.VanityTreeSakuraSaplings,
                true,
                saplingStyle);
            WorldGen.GrowTree(x, surfaceY);

            Tile trunk = Framing.GetTileSafely(x, surfaceY - 1);
            if (trunk.HasTile && trunk.TileType == expectedTreeType)
                return true;

            WorldGen.GrowTree(x, surfaceY);
            trunk = Framing.GetTileSafely(x, surfaceY - 1);
            if (trunk.HasTile && trunk.TileType == expectedTreeType)
                return true;

            Tile sapling = Framing.GetTileSafely(x, saplingY);
            if (sapling.HasTile && sapling.TileType == TileID.VanityTreeSakuraSaplings)
                WorldGen.KillTile(x, saplingY, false, false, true);
            return false;
        }

        private static void ClearPortalVegetation(SacredValleyProfile profile)
        {
            GetPortalReservedBounds(profile, out int left, out int right, out int top, out int bottom);
            int clearTop = ClampInt(top - 12, 10, Main.maxTilesY - 10);
            int clearBottom = ClampInt(bottom + 6, 10, Main.maxTilesY - 10);

            for (int x = ClampInt(left, 10, Main.maxTilesX - 10); x <= ClampInt(right, 10, Main.maxTilesX - 10); x++)
            {
                for (int y = clearTop; y <= clearBottom; y++)
                {
                    Tile t = Main.tile[x, y];
                    if (t == null || !t.HasTile)
                        continue;
                    if (t.TileType == TileID.Trees ||
                        t.TileType == TileID.VanityTreeSakura ||
                        t.TileType == TileID.VanityTreeYellowWillow ||
                        t.TileType == TileID.VanityTreeSakuraSaplings ||
                        t.TileType == TileID.Saplings ||
                        t.TileType == TileID.Plants)
                    {
                        WorldGen.KillTile(x, y, false, false, true);
                        WorldGen.SquareTileFrame(x, y, true);
                    }
                }
            }
        }

        private static void GetPortalReservedBounds(SacredValleyProfile profile, out int left, out int right, out int top, out int bottom)
        {
            PortalFoundationProfile foundation = ComputePortalFoundationProfile(profile);
            int topLeftY = foundation.TopY - AncientDeepLightPortalShared.OriginY;

            left = foundation.BottomLeft - 2;
            right = foundation.BottomRight + 2;
            top = topLeftY - 3;
            bottom = foundation.BottomY + 2;
        }

        private static PortalFoundationProfile ComputePortalFoundationProfile(SacredValleyProfile profile)
        {
            int minimumTopHalfWidth = AncientDeepLightPortalShared.Width / 2 + 4;
            int desiredTopHalfWidth = AncientDeepLightPortalShared.Width / 2 + 24;
            int availableBottomHalfWidth = Math.Max(
                AncientDeepLightPortalShared.Width / 2 + 4,
                profile.PlainHalfWidth - 4);
            int topHalfWidth = Math.Min(
                desiredTopHalfWidth,
                Math.Max(minimumTopHalfWidth, availableBottomHalfWidth * 2 / 3));
            int bottomHalfWidth = Math.Min(
                availableBottomHalfWidth,
                (int)Math.Round(topHalfWidth * 1.5f));
            bottomHalfWidth = Math.Max(topHalfWidth, bottomHalfWidth);

            int height = PortalFoundationRiseTiles + 1;
            return new PortalFoundationProfile(
                profile.CenterX,
                profile.TopY - PortalFoundationRiseTiles,
                topHalfWidth,
                bottomHalfWidth,
                height);
        }

        private static bool IsInPortalBounds(int x, int y, int left, int right, int top, int bottom)
        {
            return x >= left && x <= right && y >= top && y <= bottom;
        }

        private static int FindGrassSurfaceY(int x, int top, int bottom)
        {
            int scanTop = ClampInt(top, 10, Main.maxTilesY - 10);
            int scanBottom = ClampInt(bottom, 10, Main.maxTilesY - 10);
            if (scanBottom < scanTop)
                return -1;

            for (int y = scanTop; y <= scanBottom; y++)
            {
                Tile t = Main.tile[x, y];
                if (t != null && t.HasTile && t.TileType == TileID.Grass)
                    return y;
            }

            return -1;
        }

        private static void ClearSaplingsInRange(OlympusRangeRegion region, int topY, int bottomY)
        {
            int left = ClampInt(region.StartX, 10, Main.maxTilesX - 10);
            int right = ClampInt(region.EndX, 10, Main.maxTilesX - 10);
            int top = ClampInt(topY, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(bottomY, 10, Main.maxTilesY - 10);

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    Tile t = Main.tile[x, y];
                    if (t != null && t.HasTile &&
                        (t.TileType == TileID.Saplings || t.TileType == TileID.VanityTreeSakuraSaplings))
                    {
                        WorldGen.KillTile(x, y, false, false, true);
                        WorldGen.SquareTileFrame(x, y, true);
                    }
                }
            }
        }

        private static void SetTile(int x, int y, ushort tileType)
        {
            if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                return;

            Tile tile = Framing.GetTileSafely(x, y);

            if (tile.HasTile && IsDungeonTile(tile.TileType))
                return;

            // 同上：不要用世界生成的地形覆盖祈祷之手。
            if (IsPrayerHandCell(x, y))
                return;

            if (tile.HasTile && tile.TileType != tileType && IsFrameImportant(tile.TileType))
                WorldGen.KillTile(x, y, false, false, true);

            tile.HasTile = true;
            tile.TileType = tileType;
            tile.IsHalfBlock = false;
            tile.Slope = SlopeType.Solid;
            tile.LiquidAmount = 0;
        }

        private static void BuildPortalFoundation(PortalFoundationProfile foundation)
        {
            for (int depth = 0; depth < foundation.Height; depth++)
            {
                int y = foundation.TopY + depth;
                float expansionProgress = depth / (float)Math.Max(1, foundation.Height - 1);
                int halfWidth = (int)Math.Round(MathHelper.Lerp(
                    foundation.TopHalfWidth,
                    foundation.BottomHalfWidth,
                    expansionProgress));
                int left = foundation.CenterX - halfWidth;
                int right = foundation.CenterX + halfWidth;

                for (int x = left; x <= right; x++)
                {
                    SetTile(x, y, TileID.StoneSlab);
                }
            }

            WorldGen.RangeFrame(
                foundation.BottomLeft - 1,
                foundation.TopY - 1,
                foundation.BottomRight + 1,
                foundation.BottomY + 1);
        }

        private static void ClearTile(int x, int y)
        {
            if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                return;

            // 祈祷之手是刻意摆放的地标，任何清场（伐木 5 格宽清列等）都不许碰它。
            if (IsPrayerHandCell(x, y))
                return;

            Tile tile = Framing.GetTileSafely(x, y);

            if (tile.HasTile && IsFrameImportant(tile.TileType))
                WorldGen.KillTile(x, y, false, false, true);

            tile.HasTile = false;
            tile.LiquidAmount = 0;
        }

        private static bool IsFrameImportant(ushort tileType)
        {
            return tileType < Main.tileFrameImportant.Length && Main.tileFrameImportant[tileType];
        }

        private static int AverageSurfaceY(int[] surfaceCache, int centerIndex, int radius)
        {
            if (surfaceCache.Length == 0)
                return 0;

            int left = Math.Max(0, centerIndex - radius);
            int right = Math.Min(surfaceCache.Length - 1, centerIndex + radius);
            int count = 0;
            int sum = 0;

            for (int i = left; i <= right; i++)
            {
                sum += surfaceCache[i];
                count++;
            }

            return count == 0 ? 0 : sum / count;
        }

        private static int LerpInt(int a, int b, float t)
        {
            if (t <= 0f)
                return a;
            if (t >= 1f)
                return b;
            return (int)Math.Round(a + (b - a) * t);
        }

        private static float SmoothStep(float t)
        {
            if (t <= 0f)
                return 0f;
            if (t >= 1f)
                return 1f;
            return t * t * (3f - 2f * t);
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (min > max)
            {
                int swap = min;
                min = max;
                max = swap;
            }

            if (value < min)
                return min;
            if (value > max)
                return max;
            return value;
        }

        private static bool TryFindSurfaceY(int x, out int surfaceY)
        {
            surfaceY = -1;

            int startScanY = Math.Max(50, (int)(Main.worldSurface * 0.55f));
            int endY = (int)Main.worldSurface;

            if (endY <= startScanY + 5)
                endY = startScanY + 5;

            for (int y = startScanY; y < endY; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile != null && tile.HasTile && Main.tileSolid[tile.TileType])
                {
                    if (y - 1 <= 0)
                        continue;

                    Tile above = Main.tile[x, y - 1];
                    bool aboveIsSolid = above != null && above.HasTile && Main.tileSolid[above.TileType];
                    if (!aboveIsSolid)
                    {
                        surfaceY = y;
                        return true;
                    }
                }
            }

            return false;
        }

        private static int FindHighestPeakY(OlympusRangeRegion region)
        {
            int minY = Main.maxTilesY;
            const int SampleStep = 2;

            for (int x = region.StartX; x <= region.EndX; x += SampleStep)
            {
                if (!TryFindSurfaceYFromTop(x, 10, out int surfaceY))
                    continue;

                if (surfaceY < minY)
                    minY = surfaceY;
            }

            if (minY >= Main.maxTilesY)
                minY = ClampInt((int)(Main.worldSurface * 0.35f), 20, (int)Main.worldSurface);

            return minY;
        }

        private static bool TryFindSurfaceYFromTop(int x, int startY, out int surfaceY)
        {
            surfaceY = -1;

            int start = ClampInt(startY, 5, Main.maxTilesY - 10);
            int endY = (int)Main.worldSurface;
            if (endY <= start + 5)
                endY = start + 5;

            for (int y = start; y < endY; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile != null && tile.HasTile && Main.tileSolid[tile.TileType])
                {
                    if (y - 1 <= 0)
                        continue;

                    Tile above = Main.tile[x, y - 1];
                    bool aboveIsSolid = above != null && above.HasTile && Main.tileSolid[above.TileType];
                    if (!aboveIsSolid)
                    {
                        surfaceY = y;
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
