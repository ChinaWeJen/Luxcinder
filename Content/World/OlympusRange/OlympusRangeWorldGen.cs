using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.Utilities;
using Terraria.WorldBuilding;
using Terraria.Localization;
using Luxcinder.Configs;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder;

namespace Luxcinder.Content.World.OlympusRange
{
    public static class OlympusRangeWorldGen
    {
        private const string OlympusRangeNameKey = "Mods.Luxcinder.WorldGen.OlympusRange.Name";
        private const string ProgressMountainsKey = "Mods.Luxcinder.WorldGen.OlympusRange.ProgressMountains";
        private const string ProgressPitKey = "Mods.Luxcinder.WorldGen.OlympusRange.ProgressPit";
        private const string ProgressXiaKey = "Mods.Luxcinder.WorldGen.OlympusRange.ProgressXia";
        private const string ProgressTempleKey = "Mods.Luxcinder.WorldGen.OlympusRange.ProgressTemple";

        private static string OlympusRangeName => GetLocalizedTextOrFallback(OlympusRangeNameKey, "Olympus Range");
        private static string MountainsProgressText => GetLocalizedTextOrFallback(ProgressMountainsKey, $"{OlympusRangeName} is rising.");
        private static string PitProgressText => GetLocalizedTextOrFallback(ProgressPitKey, "An endless force alien to this world pierces heaven and hell.");
        private static string XiaProgressText => GetLocalizedTextOrFallback(ProgressXiaKey, "A massive island awakens from the abyss.");
        private static string TempleProgressText => GetLocalizedTextOrFallback(ProgressTempleKey, "A structure unseen descends from the cosmos onto Terraria.");
        private static volatile string _currentProgressText = MountainsProgressText;
        public static string OlympusRangeProgressText => _currentProgressText ?? MountainsProgressText;
        public static volatile bool OlympusRangeActive;

        private const string PassMountainsName = "Luxcinder_OlympusRange_Mountains";
        private const string PassPitName = "Luxcinder_OlympusRange_Pit";
        private const string PassXiaName = "Luxcinder_OlympusRange_XiaLake";
        private const string PassTempleName = "Luxcinder_OlympusRange_Temple";
        private const string PassFinalCleanupName = "Luxcinder_OlympusRange_FinalCleanup";
        private const int MinProgressMessageMs = 1500;

        private static OlympusRangeContext _context;
        private static bool _contextReady;

        public static void Reset()
        {
            OlympusRangeActive = false;
            _contextReady = false;
            _context = null;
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
            tasks.Insert(insertIndex, new PassLegacy(PassMountainsName, GenerateMountainsPass));
            tasks.Insert(insertIndex + 1, new PassLegacy(PassPitName, GeneratePitPass));
        }

        public static void InsertFinalCleanupTask(List<GenPass> tasks)
        {
            if (tasks == null)
                return;
            if (tasks.Exists(pass => pass.Name == PassFinalCleanupName))
                return;

            int insertIndex = FindLastIndex(tasks, "Final Cleanup", "Final Cleanup 2", "Final Cleanup 3");
            if (insertIndex == -1)
                insertIndex = tasks.Count;
            else
                insertIndex++;

            tasks.Insert(insertIndex, new PassLegacy(PassXiaName, GenerateXiaLakePass));
            tasks.Insert(insertIndex + 1, new PassLegacy(PassTempleName, GenerateTemplePass));
            tasks.Insert(insertIndex + 2, new PassLegacy(PassFinalCleanupName, GenerateFinalCleanupPass));
        }

        private static void GenerateMountainsPass(GenerationProgress progress, GameConfiguration configuration)
        {
            RunOlympusPass(progress, MountainsProgressText, context =>
            {
                BuildMountains(context.Region, context.SurfaceCache, context.PitSurfaceY, context.Settings);
                DecorateMountainTrees(context.Region, context.PitSurfaceY, context.Settings);
                int peakY = FindHighestPeakY(context.Region);
                OlympusRangeWorldSystem.SetPeakY(peakY);
                ComputePeakSpan(context.Region, context.Settings, out int leftPeakX, out int rightPeakX);
                OlympusRangeWorldSystem.SetPeakSpan(leftPeakX, rightPeakX);
            });
        }

        private static void GeneratePitPass(GenerationProgress progress, GameConfiguration configuration)
        {
            RunOlympusPass(progress, PitProgressText, context =>
            {
                CarvePit(context.Region.CenterX, context.PitSurfaceY, context.Settings);
                int pitMouthTopY = Math.Max(5, context.PitSurfaceY - context.Settings.PitTopOffset);
                OlympusRangeWorldSystem.SetPitMouthTopY(pitMouthTopY);
            });
        }

        private static void GenerateXiaLakePass(GenerationProgress progress, GameConfiguration configuration)
        {
            RunOlympusPass(progress, XiaProgressText, context =>
            {
                XiaLakeProfile preview = ComputeXiaLakeProfile(context.Region.CenterX, context.PitSurfaceY, context.Settings);
                PreclearXiaLakeArea(preview);
                BuildXiaLakeIsland(preview);
                XiaLakeProfile profile = preview;
                context.XiaProfile = profile;
                context.HasXiaProfile = true;
                context.XiaBounds = profile.Bounds;
                context.HasXiaBounds = true;
                EnforceForestAroundXia(profile, 200);
            });
        }

        private static void GenerateTemplePass(GenerationProgress progress, GameConfiguration configuration)
        {
            RunOlympusPass(progress, TempleProgressText, context =>
            {
                TempleProfile preview = ComputeTempleProfile(context.Region.CenterX, context.Settings);
                PreclearTempleArea(preview, context.HasXiaProfile ? context.XiaProfile : (XiaLakeProfile?)null);
                BuildTempleSanctuaryIsland(preview);
                TempleProfile profile = preview;
                context.TempleProfile = profile;
                context.HasTempleProfile = true;
                context.TempleBounds = profile.Bounds;
                context.HasTempleBounds = true;
                OlympusRangeWorldSystem.SetTempleBounds(profile.Bounds.Left, profile.Bounds.Right, profile.Bounds.Top, profile.Bounds.Bottom);

                ClearBackgroundInRect(profile.Bounds.Left - 6, profile.Bounds.Right + 6, profile.Bounds.Top - 6, profile.Bounds.Bottom + 6);

                if (context.HasXiaBounds && context.HasTempleBounds)
                    ClearBackgroundBetweenIslands(context.XiaBounds, context.TempleBounds);

                FrameRiftArea(context.Region, context.PitSurfaceY, context.Settings);
            });
        }

        private static void GenerateFinalCleanupPass(GenerationProgress progress, GameConfiguration configuration)
        {
            if (!TryGetContext(out OlympusRangeContext context))
                return;

            if (context.HasTempleProfile)
                SealTempleIsland(context.TempleProfile);
            if (context.HasXiaProfile)
                SealXiaLakeIsland(context.XiaProfile);
            IslandBounds? protectedIsland = context.HasXiaBounds ? context.XiaBounds : (IslandBounds?)null;
            ClearPitMouth(context.Region.CenterX, context.PitSurfaceY, context.Settings, protectedIsland);
            ClearSaplingsInRange(context.Region, 10, ClampInt((int)Main.worldSurface + 120, 10, Main.maxTilesY - 10));

            if (context.HasXiaBounds)
                ClearBackgroundInRect(context.XiaBounds.Left - 4, context.XiaBounds.Right + 4, context.XiaBounds.Top - 6, context.XiaBounds.Bottom + 6);
            if (context.HasTempleBounds)
                ClearBackgroundInRect(context.TempleBounds.Left - 6, context.TempleBounds.Right + 6, context.TempleBounds.Top - 8, context.TempleBounds.Bottom + 8);
            if (context.HasXiaBounds && context.HasTempleBounds)
                ClearBackgroundBetweenIslands(context.XiaBounds, context.TempleBounds);

            if (context.HasXiaProfile)
            {
                PlaceAncientDeepLightPortalAtXiaLake(context.XiaProfile);
                ClearPortalVegetation(context.XiaProfile);
                TryGrowForestAboveXia(context.XiaProfile);
            }

            RebuildMountainsOverDesert(context);
            RemovePreciousOresAndScatterGems(context);
            CarveMountainTriangleCavities(context);
        }

        private static void RebuildMountainsOverDesert(OlympusRangeContext context)
        {
            OlympusRangeRegion region = context.Region;
            OlympusRangeSettings settings = context.Settings;
            int[] surfaceCache = BuildSurfaceCache(region);
            int pitSurfaceY = AverageSurfaceY(surfaceCache, region.Width / 2, 6);
            if (pitSurfaceY <= 0)
                pitSurfaceY = context.PitSurfaceY;

            int pitEdgeBuffer = settings.PitEdgeBuffer;
            int leftStart = region.StartX;
            int leftEnd = region.CenterX - settings.PitTopHalfWidth - pitEdgeBuffer;
            int rightStart = region.CenterX + settings.PitTopHalfWidth + pitEdgeBuffer;
            int rightEnd = region.EndX;

            if (leftEnd > leftStart)
            {
                int leftPeakX = (leftStart + leftEnd) / 2;
                RaiseMountainRange(region, surfaceCache, leftStart, leftEnd, leftPeakX, pitSurfaceY, settings);
                RaiseSecondaryPeak(region, surfaceCache, leftStart, leftEnd, leftPeakX, pitSurfaceY, settings, towardPit: true);
            }

            if (rightEnd > rightStart)
            {
                int rightPeakX = (rightStart + rightEnd) / 2;
                RaiseMountainRange(region, surfaceCache, rightStart, rightEnd, rightPeakX, pitSurfaceY, settings);
            }

            DecorateMountainTrees(region, pitSurfaceY, settings);
            ClearSaplingsInRange(region, 10, ClampInt((int)Main.worldSurface + 120, 10, Main.maxTilesY - 10));
        }

        private static int[] BuildSurfaceCache(OlympusRangeRegion region)
        {
            int[] surfaceCache = new int[region.Width];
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
                Stopwatch stopwatch = Stopwatch.StartNew();
                _currentProgressText = string.IsNullOrWhiteSpace(message) ? MountainsProgressText : message;
                if (progress != null)
                    progress.Message = _currentProgressText;

                action(context);

                long elapsedMs = stopwatch.ElapsedMilliseconds;
                if (elapsedMs < MinProgressMessageMs)
                    Thread.Sleep((int)(MinProgressMessageMs - elapsedMs));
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

            int pitSurfaceY = AverageSurfaceY(surfaceCache, region.Width / 2, 6);
            if (pitSurfaceY <= 0)
                pitSurfaceY = surfaceCache[region.Width / 2];

            context = new OlympusRangeContext(region, settings, surfaceCache, pitSurfaceY);
            _context = context;
            return true;
        }

        private sealed class OlympusRangeContext
        {
            public readonly OlympusRangeRegion Region;
            public readonly OlympusRangeSettings Settings;
            public readonly int[] SurfaceCache;
            public readonly int PitSurfaceY;
            public bool HasXiaBounds;
            public bool HasTempleBounds;
            public bool HasTempleProfile;
            public bool HasXiaProfile;
            public IslandBounds XiaBounds;
            public IslandBounds TempleBounds;
            public TempleProfile TempleProfile;
            public XiaLakeProfile XiaProfile;

            public OlympusRangeContext(OlympusRangeRegion region, OlympusRangeSettings settings, int[] surfaceCache, int pitSurfaceY)
            {
                Region = region;
                Settings = settings;
                SurfaceCache = surfaceCache;
                PitSurfaceY = pitSurfaceY;
                HasXiaBounds = false;
                HasTempleBounds = false;
                HasTempleProfile = false;
                HasXiaProfile = false;
                XiaBounds = default;
                TempleBounds = default;
                TempleProfile = default;
                XiaProfile = default;
            }
        }

        private readonly struct OlympusRangeSettings
        {
            public readonly int RegionWidth;
            public readonly int PitTopHalfWidth;
            public readonly int PitMidHalfWidth;
            public readonly int PitBottomHalfWidth;
            public readonly float PitTopHeightRatio;
            public readonly float PitMidHeightRatio;
            public readonly int PitMouthExtra;
            public readonly int PitJitter;
            public readonly float PitJaggedFrequency;
            public readonly int PitJaggedAmplitude;
            public readonly int PitTopOffset;
            public readonly int PitBottomMargin;
            public readonly int PitEdgeBuffer;
            public readonly int PitRimCleanupUp;
            public readonly int PitRimCleanupDown;
            public readonly int PeakTargetY;
            public readonly int SnowLineY;
            public readonly int DirtDepth;
            public readonly int SnowDepth;
            public readonly int MountainFillDepth;
            public readonly float SecondaryPeakOffsetFraction;
            public readonly float SecondaryPeakRangeFraction;
            public readonly float SecondaryPeakHeightFactor;
            public readonly float SecondaryPeakWidthFactor;

            public OlympusRangeSettings(float scale)
            {
                const float PitWidthScale = 0.5f;
                const float PitMouthWidthScale = 0.8f;
                const float PitMidWidthScale = 0.8f;
                const float PitMouthHeightScale = 0.7f;
                const float MountainGapScale = 0.3f;
                const float PitEdgeBufferScale = 2.5f;
                const float PeakHeightBoost = 0.10f;
                const float SecondaryPeakOffset = 0.22f;
                const float SecondaryPeakRange = 0.45f;
                const float SecondaryPeakHeight = 0.70f;
                const float SecondaryPeakWidth = 0.60f;

                int worldWidth = Main.maxTilesX;
                RegionWidth = ClampInt((int)(worldWidth * 0.16f * scale), 720, 1700);

                int pitTopBase = ClampInt((int)(RegionWidth * 0.18f * scale * PitWidthScale), 45, RegionWidth / 3);
                PitTopHalfWidth = ClampInt((int)Math.Round(pitTopBase * PitMouthWidthScale), 36, RegionWidth / 3);
                int pitMidMax = Math.Max(24, PitTopHalfWidth - 8);
                int pitMidRaw = ClampInt((int)(RegionWidth * 0.10f * scale * PitWidthScale), 24, pitMidMax);
                PitMidHalfWidth = ClampInt((int)Math.Round(pitMidRaw * 0.6f * PitMidWidthScale), 16, pitMidMax);
                PitBottomHalfWidth = PitTopHalfWidth;
                PitTopHeightRatio = 0.20f * PitMouthHeightScale;
                PitMidHeightRatio = Math.Min(0.90f, 1f - 2f * PitTopHeightRatio);

                int pitMouthExtraBase = ClampInt((int)(RegionWidth * 0.05f * scale * PitWidthScale), 6, 70);
                PitMouthExtra = ClampInt((int)Math.Round(pitMouthExtraBase * PitMouthWidthScale), 4, 70);
                PitJitter = ClampInt((int)(6 * scale * PitWidthScale), 2, 10);
                PitJaggedFrequency = 0.05f;
                PitJaggedAmplitude = ClampInt((int)(10 * scale * PitWidthScale), 4, 14);

                PitTopOffset = ClampInt((int)(8 * scale), 6, 16);
                PitBottomMargin = 50;
                PitEdgeBuffer = ClampInt((int)(10 * scale * MountainGapScale * PitEdgeBufferScale), 4, 24);
                PitRimCleanupUp = ClampInt((int)(12 * scale), 8, 24);
                PitRimCleanupDown = ClampInt((int)(6 * scale), 4, 16);

                PeakTargetY = Math.Max(40, (int)(Main.worldSurface * 0.35f * (1f - PeakHeightBoost) * 0.8f));
                SnowLineY = Math.Max(80, (int)(Main.worldSurface * 0.45f));

                DirtDepth = 8;
                SnowDepth = 10;
                MountainFillDepth = ClampInt((int)(140 * scale), 100, 220);

                SecondaryPeakOffsetFraction = SecondaryPeakOffset;
                SecondaryPeakRangeFraction = SecondaryPeakRange;
                SecondaryPeakHeightFactor = SecondaryPeakHeight;
                SecondaryPeakWidthFactor = SecondaryPeakWidth;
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

        private static bool TryPickOlympusRangeRegion(OlympusRangeSettings settings, out OlympusRangeRegion region)
        {
            int worldWidth = Main.maxTilesX;
            int bandLeftMin = (int)(worldWidth * 0.20f);
            int bandLeftMax = (int)(worldWidth * 0.40f);
            int bandRightMin = (int)(worldWidth * 0.60f);
            int bandRightMax = (int)(worldWidth * 0.80f);

            bool useLeftBand = WorldGen.genRand.NextBool();
            int bandMin = useLeftBand ? bandLeftMin : bandRightMin;
            int bandMax = useLeftBand ? bandLeftMax : bandRightMax;

            int regionWidth = settings.RegionWidth;
            int halfWidth = regionWidth / 2;

            int centerMin = bandMin + halfWidth;
            int centerMax = bandMax - halfWidth;

            if (centerMax < centerMin)
            {
                int bandWidth = bandMax - bandMin;
                regionWidth = ClampInt((int)(bandWidth * 0.9f), 600, regionWidth);
                halfWidth = regionWidth / 2;
                centerMin = bandMin + halfWidth;
                centerMax = bandMax - halfWidth;
            }

            const int MaxAttempts = 28;
            double bestScore = double.MaxValue;
            int bestStartX = 0;
            int bestEndX = 0;
            bool hasCandidate = false;

            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                int centerX = centerMax >= centerMin
                    ? WorldGen.genRand.Next(centerMin, centerMax + 1)
                    : (bandMin + bandMax) / 2;

                int startX = centerX - halfWidth;
                startX = ClampInt(startX, 20, worldWidth - regionWidth - 20);
                int endX = startX + regionWidth - 1;

                double score = ScoreOlympusRangeRegion(startX, endX, settings);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestStartX = startX;
                    bestEndX = endX;
                    hasCandidate = true;

                    if (score <= 0.0001)
                        break;
                }
            }

            if (hasCandidate)
            {
                region = new OlympusRangeRegion(bestStartX, bestEndX);
                return true;
            }

            int fallbackStart = ClampInt(bandMin, 20, worldWidth - regionWidth - 20);
            region = new OlympusRangeRegion(fallbackStart, fallbackStart + regionWidth - 1);
            return true;
        }

        private static double ScoreOlympusRangeRegion(int startX, int endX, OlympusRangeSettings settings)
        {
            int margin = ClampInt((int)(settings.RegionWidth * 0.06f), 30, 120);
            int scanStart = ClampInt(startX - margin, 10, Main.maxTilesX - 10);
            int scanEnd = ClampInt(endX + margin, 10, Main.maxTilesX - 10);
            const int sampleStep = 6;
            const int sampleDepth = 6;

            int samples = 0;
            int desertHits = 0;
            int snowHits = 0;
            int evilHits = 0;

            for (int x = scanStart; x <= scanEnd; x += sampleStep)
            {
                if (!TryFindSurfaceY(x, out int surfaceY))
                    continue;

                bool desert = false;
                bool snow = false;
                bool evil = false;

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
                }

                if (desert)
                    desertHits++;
                if (snow)
                    snowHits++;
                if (evil)
                    evilHits++;
                samples++;
            }

            if (samples <= 0)
                return double.MaxValue;

            double snowRatio = snowHits / (double)samples;
            double evilRatio = evilHits / (double)samples;

            double score = 0;
            if (evilHits > 0)
                score += 1000 + evilRatio * 1000;
            if (snowHits > 0)
                score += 200 + snowRatio * 200;

            if (IsPitBandDesert(startX, endX, settings))
                score += 3000;

            return score;
        }

        private static bool IsPitBandDesert(int startX, int endX, OlympusRangeSettings settings)
        {
            int centerX = (startX + endX) / 2;
            int pitHalfWidth = settings.PitTopHalfWidth + settings.PitMouthExtra;
            int bandLeft = ClampInt(centerX - pitHalfWidth, 10, Main.maxTilesX - 10);
            int bandRight = ClampInt(centerX + pitHalfWidth, 10, Main.maxTilesX - 10);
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
        private static void BuildMountains(OlympusRangeRegion region, int[] surfaceCache, int pitSurfaceY, OlympusRangeSettings settings)
        {
            int pitEdgeBuffer = settings.PitEdgeBuffer;
            int leftStart = region.StartX;
            int leftEnd = region.CenterX - settings.PitTopHalfWidth - pitEdgeBuffer;
            int rightStart = region.CenterX + settings.PitTopHalfWidth + pitEdgeBuffer;
            int rightEnd = region.EndX;

            if (leftEnd > leftStart)
            {
                int leftPeakX = (leftStart + leftEnd) / 2;
                RaiseMountainRange(region, surfaceCache, leftStart, leftEnd, leftPeakX, pitSurfaceY, settings);
                RaiseSecondaryPeak(region, surfaceCache, leftStart, leftEnd, leftPeakX, pitSurfaceY, settings, towardPit: true);
            }

            if (rightEnd > rightStart)
            {
                int rightPeakX = (rightStart + rightEnd) / 2;
                RaiseMountainRange(region, surfaceCache, rightStart, rightEnd, rightPeakX, pitSurfaceY, settings);
            }
        }

        private static void ComputePeakSpan(OlympusRangeRegion region, OlympusRangeSettings settings, out int leftPeakX, out int rightPeakX)
        {
            int pitEdgeBuffer = settings.PitEdgeBuffer;
            int leftStart = region.StartX;
            int leftEnd = region.CenterX - settings.PitTopHalfWidth - pitEdgeBuffer;
            int rightStart = region.CenterX + settings.PitTopHalfWidth + pitEdgeBuffer;
            int rightEnd = region.EndX;

            leftPeakX = leftEnd > leftStart ? (leftStart + leftEnd) / 2 : region.StartX;
            rightPeakX = rightEnd > rightStart ? (rightStart + rightEnd) / 2 : region.EndX;

            if (rightPeakX <= leftPeakX)
            {
                leftPeakX = region.StartX;
                rightPeakX = region.EndX;
            }
        }

        private static void RaiseMountainRange(
            OlympusRangeRegion region,
            int[] surfaceCache,
            int startX,
            int endX,
            int peakX,
            int pitSurfaceY,
            OlympusRangeSettings settings,
            float peakHeightFactor = 1f,
            float widthFactor = 1f)
        {
            int halfWidth = Math.Max(1, (int)Math.Round((endX - startX + 1) * 0.5f * Math.Max(0.05f, widthFactor)));
            int peakTargetY = Math.Min(settings.PeakTargetY, pitSurfaceY - 30);
            const int MaxSurfaceStep = 3;
            bool hasLast = false;
            int lastTargetY = 0;

            for (int x = startX; x <= endX; x++)
            {
                int baseSurfaceY = surfaceCache[x - region.StartX];
                float dist = Math.Abs(x - peakX);
                float t = 1f - dist / halfWidth;
                if (t <= 0f)
                    continue;

                t = t * t;
                float heightT = Math.Min(1f, t * Math.Max(0.05f, peakHeightFactor));
                float targetYFloat = baseSurfaceY - (baseSurfaceY - peakTargetY) * heightT;
                int targetSurfaceY = (int)Math.Round(targetYFloat) + WorldGen.genRand.Next(-2, 3);

                if (targetSurfaceY >= baseSurfaceY)
                    targetSurfaceY = baseSurfaceY - 1;

                if (hasLast)
                {
                    int minY = lastTargetY - MaxSurfaceStep;
                    int maxY = lastTargetY + MaxSurfaceStep;
                    if (targetSurfaceY < minY)
                        targetSurfaceY = minY;
                    if (targetSurfaceY > maxY)
                        targetSurfaceY = maxY;
                }
                else
                {
                    hasLast = true;
                }

                lastTargetY = targetSurfaceY;
                int fillDepth = (int)(settings.MountainFillDepth * (0.4f + 0.6f * heightT));
                RaiseTerrainColumn(x, targetSurfaceY, baseSurfaceY, fillDepth, settings);
            }
        }

        private static void RaiseSecondaryPeak(
            OlympusRangeRegion region,
            int[] surfaceCache,
            int startX,
            int endX,
            int primaryPeakX,
            int pitSurfaceY,
            OlympusRangeSettings settings,
            bool towardPit)
        {
            int width = endX - startX + 1;
            if (width <= 10)
                return;

            int offset = (int)Math.Round(width * settings.SecondaryPeakOffsetFraction);
            int peakX = towardPit ? primaryPeakX + offset : primaryPeakX - offset;
            peakX = ClampInt(peakX, startX + 2, endX - 2);

            int rangeHalf = (int)Math.Round(width * settings.SecondaryPeakRangeFraction * 0.5f);
            if (rangeHalf <= 2)
                return;

            int subStart = Math.Max(startX, peakX - rangeHalf);
            int subEnd = Math.Min(endX, peakX + rangeHalf);

            RaiseMountainRange(
                region,
                surfaceCache,
                subStart,
                subEnd,
                peakX,
                pitSurfaceY,
                settings,
                settings.SecondaryPeakHeightFactor,
                settings.SecondaryPeakWidthFactor);
        }

        private static void RaiseTerrainColumn(int x, int targetSurfaceY, int baseSurfaceY, int fillDepth, OlympusRangeSettings settings)
        {
            int bottomY = Math.Min(baseSurfaceY + fillDepth, Main.maxTilesY - 10);
            bool useSnow = targetSurfaceY <= settings.SnowLineY;

            for (int y = targetSurfaceY; y <= bottomY; y++)
            {
                ushort tileType;
                if (useSnow && y <= targetSurfaceY + settings.SnowDepth)
                    tileType = TileID.SnowBlock;
                else if (y <= targetSurfaceY + settings.DirtDepth)
                    tileType = TileID.Dirt;
                else
                    tileType = TileID.Stone;

                SetTile(x, y, tileType);
            }
        }

        // 奇迹天坑
        private static void CarvePit(int centerX, int pitSurfaceY, OlympusRangeSettings settings)
        {
            int topY = Math.Max(5, pitSurfaceY - settings.PitTopOffset);
            int bottomY = Main.maxTilesY - settings.PitBottomMargin;
            int height = Math.Max(1, bottomY - topY);

            for (int y = topY; y <= bottomY; y++)
            {
                float depthT = (y - topY) / (float)height;
                int halfWidth = GetPitHalfWidth(depthT, settings);

                float jaggedScale = 0.35f + 0.65f * SmoothStep(MathHelper.Clamp((depthT - 0.08f) / 0.84f, 0f, 1f));
                halfWidth += (int)(Math.Sin(y * settings.PitJaggedFrequency) * settings.PitJaggedAmplitude * jaggedScale);
                halfWidth += (int)Math.Round(WorldGen.genRand.Next(-settings.PitJitter, settings.PitJitter + 1) * jaggedScale);
                halfWidth = ClampInt(halfWidth, settings.PitMidHalfWidth, settings.PitTopHalfWidth + settings.PitMouthExtra);

                int left = Math.Max(10, centerX - halfWidth);
                int right = Math.Min(Main.maxTilesX - 10, centerX + halfWidth);

                for (int x = left; x <= right; x++)
                {
                    ClearTile(x, y);
                }
            }

            if (settings.PitRimCleanupUp > 0 || settings.PitRimCleanupDown > 0)
            {
                int cleanupTop = Math.Max(5, topY - settings.PitRimCleanupUp);
                int cleanupBottom = Math.Min(Main.maxTilesY - 10, pitSurfaceY + settings.PitRimCleanupDown);
                int mouthHalfWidth = settings.PitTopHalfWidth + settings.PitMouthExtra;
                int left = Math.Max(10, centerX - mouthHalfWidth);
                int right = Math.Min(Main.maxTilesX - 10, centerX + mouthHalfWidth);

                for (int y = cleanupTop; y <= cleanupBottom; y++)
                {
                    for (int x = left; x <= right; x++)
                    {
                        ClearTile(x, y);
                    }
                }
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

        private readonly struct XiaLakeProfile
        {
            public readonly int CenterX;
            public readonly int TopY;
            public readonly int IslandHalfWidth;
            public readonly int LowerDepth;
            public readonly int LakeRadius;
            public readonly int LakeMaxDepth;
            public readonly IslandBounds Bounds;

            public XiaLakeProfile(int centerX, int topY, int islandHalfWidth, int lowerDepth, int lakeRadius, int lakeMaxDepth, IslandBounds bounds)
            {
                CenterX = centerX;
                TopY = topY;
                IslandHalfWidth = islandHalfWidth;
                LowerDepth = lowerDepth;
                LakeRadius = lakeRadius;
                LakeMaxDepth = lakeMaxDepth;
                Bounds = bounds;
            }
        }

        private static XiaLakeProfile ComputeXiaLakeProfile(int centerX, int pitSurfaceY, OlympusRangeSettings settings)
        {
            int mouthHalfWidth = settings.PitTopHalfWidth + settings.PitMouthExtra;
            int gap = ClampInt((int)(mouthHalfWidth * 0.18f), 10, 18);
            int islandHalfWidth = Math.Max(16, mouthHalfWidth - gap);

            int topY = pitSurfaceY - ClampInt((int)Math.Round(islandHalfWidth * 0.55f), 16, 30);
            int lowerDepth = ClampInt((int)Math.Round(islandHalfWidth * 0.40f), 6, islandHalfWidth);
            int bottomY = ClampInt(topY + lowerDepth, 10, Main.maxTilesY - 10);

            int left = ClampInt(centerX - islandHalfWidth, 10, Main.maxTilesX - 10);
            int right = ClampInt(centerX + islandHalfWidth, 10, Main.maxTilesX - 10);
            int top = ClampInt(topY, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(bottomY, 10, Main.maxTilesY - 10);

            IslandBounds bounds = new IslandBounds(left, right, top, bottom);

            const int LakeWidth = 170;
            const int LakeDepth = 3;
            int lakeHalfWidth = ClampInt(LakeWidth / 2, 8, Math.Max(8, islandHalfWidth - 6));
            int lakeMaxDepth = ClampInt(LakeDepth, 1, Math.Max(2, lowerDepth - 2));
            int lakeRadius = lakeHalfWidth;
            return new XiaLakeProfile(centerX, top, islandHalfWidth, lowerDepth, lakeRadius, lakeMaxDepth, bounds);
        }

        private static void BuildXiaLakeIsland(int centerX, int pitSurfaceY, OlympusRangeSettings settings, out XiaLakeProfile profile)
        {
            profile = ComputeXiaLakeProfile(centerX, pitSurfaceY, settings);
            BuildXiaLakeIsland(profile);
        }

        private static void BuildXiaLakeIsland(XiaLakeProfile profile)
        {
            IslandBounds bounds = profile.Bounds;
            int centerX = profile.CenterX;
            int islandHalfWidth = profile.IslandHalfWidth;
            int lowerDepth = profile.LowerDepth;
            int lakeRadius = profile.LakeRadius;
            int lakeMaxDepth = profile.LakeMaxDepth;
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

                float roundProfile = MathF.Sqrt(1f - dxAbs * dxAbs);
                int roundDepth = (int)Math.Round(roundProfile * lowerDepth);
                int diamondDepth = (int)Math.Round((1f - dxAbs) * lowerDepth);
                int depth = LerpInt(roundDepth, diamondDepth, 0.55f) + WorldGen.genRand.Next(-1, 2);
                depth = ClampInt(depth, 4, lowerDepth + 2);

                int colTop = top;
                int colBottom = ClampInt(top + depth, top + 2, bottom);

                for (int y = colTop; y <= colBottom; y++)
                {
                    bool isTop = y <= colTop + 1;
                    ushort tileType = isTop ? TileID.Grass : (y <= colTop + 4 ? TileID.Dirt : TileID.Stone);
                    SetTile(x, y, tileType);
                }
            }

            int lakeLeft = ClampInt(centerX - lakeRadius, left, right);
            int lakeRight = ClampInt(centerX + lakeRadius - 1, left, right);
            int lakeTop = top + 1;
            int lakeClearTop = ClampInt(lakeTop - 3, 5, bottom - 2);
            int cornerRadius = ClampInt(5, 0, Math.Max(0, (lakeRight - lakeLeft) / 2));

            for (int x = lakeLeft; x <= lakeRight; x++)
            {
                int depth = GetRectLakeDepth(x, lakeLeft, lakeRight, lakeMaxDepth, cornerRadius);
                if (depth <= 0)
                    continue;

                int colTop = lakeTop;
                int colBottom = ClampInt(lakeTop + depth - 1, lakeTop, bottom - 2);

                for (int y = lakeClearTop; y < colTop; y++)
                    ClearTile(x, y);
                for (int y = colTop; y <= colBottom; y++)
                {
                    ClearTile(x, y);
                    SetLiquid(x, y, 255, LiquidID.Water);
                }
            }

            ClearBackgroundInRect(left - 2, right + 2, top - 2, bottom + 2);

            DecorateXiaLakeIsland(profile);
        }
        private static TempleProfile ComputeTempleProfile(int centerX, OlympusRangeSettings settings)
        {
            int mouthHalfWidth = settings.PitTopHalfWidth + settings.PitMouthExtra;
            int gap = ClampInt((int)(mouthHalfWidth * 0.18f), 10, 18);
            int islandHalfWidth = Math.Max(14, mouthHalfWidth - gap);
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

            DecorateTempleSanctuaryIsland(left, right, top, bottom, plateauTopY);
        }

        private static void PreclearXiaLakeArea(XiaLakeProfile profile)
        {
            IslandBounds bounds = profile.Bounds;
            const int Up = 100;
            int down = ClampInt(profile.LowerDepth + 12, 12, 80);
            int topClear = bounds.Top - 6 - Up;
            ClearTilesAndWallsInRect(bounds.Left - 6, bounds.Right + 6, topClear, bounds.Bottom + down);
            ClearBackgroundInRect(bounds.Left - 10, bounds.Right + 10, bounds.Top - 8 - Up, bounds.Bottom + down + 12);
        }

        private static void PlaceAncientDeepLightPortalAtXiaLake(XiaLakeProfile profile)
        {
            int width = AncientDeepLightPortalShared.Width;
            int height = AncientDeepLightPortalShared.Height;
            int centerX = profile.CenterX;
            int lakeTop = profile.TopY + 1;
            int baseY = lakeTop - 2;

            int left = centerX - AncientDeepLightPortalShared.OriginX;
            int right = left + width - 1;
            int top = baseY - height;

            if (left < 10 || right > Main.maxTilesX - 10)
                return;
            if (top < 10 || baseY > Main.maxTilesY - 10)
                return;

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y < baseY; y++)
                {
                    ClearTile(x, y);
                }
            }

            FillSlabs(left - 4, baseY, width + 8, 2);

            int placeY = baseY - 1;
            int tileType = AncientDeepLightPortalShared.BrokenTileType;
            bool placed = WorldGen.PlaceObject(centerX, placeY, tileType);
            if (!placed)
                return;

            int topLeftX = centerX - AncientDeepLightPortalShared.OriginX;
            int topLeftY = placeY - AncientDeepLightPortalShared.OriginY;
            LuxcinderWorld.ancientDeepLightPortalActivated = false;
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

        private static void TryGrowForestAboveXia(XiaLakeProfile profile)
        {
            int left = ClampInt(profile.Bounds.Left, 10, Main.maxTilesX - 10);
            int right = ClampInt(profile.Bounds.Right, 10, Main.maxTilesX - 10);
            int top = ClampInt(profile.TopY - 50, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(profile.TopY - 1, 10, Main.maxTilesY - 10);
            GetPortalReservedBounds(profile, out int portalLeft, out int portalRight, out int portalTop, out int portalBottom);

            bool hasSoil = false;
            for (int x = left; x <= right && !hasSoil; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    if (IsInPortalBounds(x, y, portalLeft, portalRight, portalTop, portalBottom))
                        continue;
                    Tile t = Framing.GetTileSafely(x, y);
                    if (!t.HasTile)
                        continue;
                    if (t.TileType == TileID.Dirt || t.TileType == TileID.Grass)
                    {
                        hasSoil = true;
                        break;
                    }
                }
            }

            if (!hasSoil)
                return;

            for (int x = left; x <= right; x++)
            {
                if (!TryFindSurfaceY(x, top, bottom, out int surfaceY))
                    continue;
                if (IsInPortalBounds(x, surfaceY, portalLeft, portalRight, portalTop, portalBottom))
                    continue;

                Tile t = Framing.GetTileSafely(x, surfaceY);
                if (!t.HasTile)
                    continue;

                if (t.TileType != TileID.Grass && t.TileType != TileID.Dirt)
                {
                    t.TileType = TileID.Grass;
                    t.HasTile = true;
                    t.IsHalfBlock = false;
                    t.Slope = SlopeType.Solid;
                    WorldGen.SquareTileFrame(x, surfaceY, true);
                }

                ForceGrowTree(x, surfaceY, 10);
            }

            ClearSaplingsInRect(left, right, top, bottom);
        }

        private static void ClearSaplingsInRect(int left, int right, int top, int bottom)
        {
            int l = ClampInt(left, 10, Main.maxTilesX - 10);
            int r = ClampInt(right, 10, Main.maxTilesX - 10);
            int t = ClampInt(top, 10, Main.maxTilesY - 10);
            int b = ClampInt(bottom, 10, Main.maxTilesY - 10);

            for (int x = l; x <= r; x++)
            {
                for (int y = t; y <= b; y++)
                {
                    Tile tile = Main.tile[x, y];
                    if (tile != null && tile.HasTile && tile.TileType == TileID.Saplings)
                    {
                        WorldGen.KillTile(x, y, false, false, true);
                        WorldGen.SquareTileFrame(x, y, true);
                    }
                }
            }
        }

        private static void RemovePreciousOresAndScatterGems(OlympusRangeContext context)
        {
            OlympusRangeRegion region = context.Region;
            OlympusRangeSettings settings = context.Settings;
            int pitSurfaceY = context.PitSurfaceY;

            int pitEdgeBuffer = settings.PitEdgeBuffer;
            int leftStart = region.StartX;
            int leftEnd = region.CenterX - settings.PitTopHalfWidth - pitEdgeBuffer;
            int rightStart = region.CenterX + settings.PitTopHalfWidth + pitEdgeBuffer;
            int rightEnd = region.EndX;

            int maxY = ClampInt(pitSurfaceY + settings.MountainFillDepth + 80, 10, Main.maxTilesY - 10);

            RemovePreciousOresInRange(region, context.SurfaceCache, leftStart, leftEnd, maxY);
            RemovePreciousOresInRange(region, context.SurfaceCache, rightStart, rightEnd, maxY);

            ScatterGemsInRange(region, context.SurfaceCache, leftStart, leftEnd, maxY);
            ScatterGemsInRange(region, context.SurfaceCache, rightStart, rightEnd, maxY);
        }

        // 奥林匹斯密室
        private static void CarveMountainTriangleCavities(OlympusRangeContext context)
        {
            OlympusRangeRegion region = context.Region;
            OlympusRangeSettings settings = context.Settings;

            int pitEdgeBuffer = settings.PitEdgeBuffer;
            int leftStart = region.StartX;
            int leftEnd = region.CenterX - settings.PitTopHalfWidth - pitEdgeBuffer;
            int rightStart = region.CenterX + settings.PitTopHalfWidth + pitEdgeBuffer;
            int rightEnd = region.EndX;

            const int LairOffsetX = 600;
            const int LairOffsetY = 600;
            CarveTriangleInRange(region, context.SurfaceCache, leftStart, leftEnd, -LairOffsetX, LairOffsetY);
            CarveTriangleInRange(region, context.SurfaceCache, rightStart, rightEnd, LairOffsetX, LairOffsetY);
        }

        private static void CarveTriangleInRange(
            OlympusRangeRegion region,
            int[] surfaceCache,
            int startX,
            int endX,
            int offsetX,
            int offsetY)
        {
            if (endX <= startX)
                return;

            int left = ClampInt(startX, 10, Main.maxTilesX - 10);
            int right = ClampInt(endX, 10, Main.maxTilesX - 10);

            int peakX = left;
            int peakY = Main.maxTilesY;
            for (int x = left; x <= right; x++)
            {
                int index = x - region.StartX;
                if (index < 0 || index >= surfaceCache.Length)
                    continue;
                int surfaceY = surfaceCache[index];
                if (surfaceY < peakY)
                {
                    peakY = surfaceY;
                    peakX = x;
                }
            }

            if (peakY >= Main.maxTilesY)
                return;

            const int BaseWidth = 50;
            const int SideLength = 80;
            int halfBase = BaseWidth / 2;
            int height = (int)Math.Round(Math.Sqrt(SideLength * SideLength - halfBase * halfBase));
            if (height < 8)
                return;

            int minPeakX = ClampInt(left + halfBase + 2, 10, Main.maxTilesX - 10);
            int maxPeakX = ClampInt(right - halfBase - 2, 10, Main.maxTilesX - 10);
            if (maxPeakX <= minPeakX)
                return;

            peakX = ClampInt(peakX + offsetX, minPeakX, maxPeakX);
            int adjustedIndex = peakX - region.StartX;
            if (adjustedIndex >= 0 && adjustedIndex < surfaceCache.Length)
                peakY = surfaceCache[adjustedIndex];

            int apexYRaw = peakY + 120 - offsetY;
            int apexY = ClampInt(apexYRaw, peakY + 20, Main.maxTilesY - 10);
            int baseY = ClampInt(apexY + height, apexY + 2, Main.maxTilesY - 10);
            int actualHeight = Math.Max(1, baseY - apexY);

            for (int y = apexY; y <= baseY; y++)
            {
                float t = (y - apexY) / (float)actualHeight;
                int halfWidth = ClampInt((int)Math.Round(halfBase * t), 0, halfBase);
                int rowLeft = ClampInt(peakX - halfWidth, 10, Main.maxTilesX - 10);
                int rowRight = ClampInt(peakX + halfWidth, 10, Main.maxTilesX - 10);

                for (int x = rowLeft; x <= rowRight; x++)
                {
                    ClearTileAndWall(x, y);
                }
            }
        }

        private static void RemovePreciousOresInRange(OlympusRangeRegion region, int[] surfaceCache, int startX, int endX, int maxY)
        {
            if (endX <= startX)
                return;

            int left = ClampInt(startX, 10, Main.maxTilesX - 10);
            int right = ClampInt(endX, 10, Main.maxTilesX - 10);

            for (int x = left; x <= right; x++)
            {
                int surfaceIndex = x - region.StartX;
                if (surfaceIndex < 0 || surfaceIndex >= surfaceCache.Length)
                    continue;
                int surfaceY = surfaceCache[surfaceIndex];
                int top = ClampInt(surfaceY - 2, 10, maxY);
                for (int y = top; y <= maxY; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (!tile.HasTile)
                        continue;
                    if (!IsPreciousOre(tile.TileType))
                        continue;

                    tile.TileType = TileID.Stone;
                    tile.HasTile = true;
                    tile.IsHalfBlock = false;
                    tile.Slope = SlopeType.Solid;
                    WorldGen.SquareTileFrame(x, y, true);
                }
            }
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

        private static bool IsPreciousOre(ushort tileType)
        {
            return tileType == TileID.Gold
                   || tileType == TileID.Platinum
                   || tileType == TileID.Silver
                   || tileType == TileID.Tungsten;
        }

        private static void EnforceForestAroundXia(XiaLakeProfile profile, int radius)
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
                    WorldGen.SquareTileFrame(x, y, true);
                }
            }

            NaturalizeForestAroundXia(profile, radius);
        }

        private static void NaturalizeForestAroundXia(XiaLakeProfile profile, int radius)
        {
            int left = ClampInt(profile.CenterX - radius, 10, Main.maxTilesX - 10);
            int right = ClampInt(profile.CenterX + radius, 10, Main.maxTilesX - 10);
            int top = ClampInt(profile.TopY - 6, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(profile.Bounds.Bottom + radius, 10, Main.maxTilesY - 10);
            int surfaceSearchTop = ClampInt(profile.TopY - 20, 10, Main.maxTilesY - 10);
            GetPortalReservedBounds(profile, out int portalLeft, out int portalRight, out int portalTop, out int portalBottom);

            for (int x = left; x <= right; x++)
            {
                if (!TryFindSurfaceY(x, surfaceSearchTop, bottom, out int surfaceY))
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

                Tile surf = Framing.GetTileSafely(x, surfaceY);
                if (!surf.HasTile)
                    continue;

                surf.TileType = TileID.Grass;
                surf.IsHalfBlock = false;
                surf.Slope = SlopeType.Solid;
                WorldGen.SquareTileFrame(x, surfaceY, true);

                int dirtDepth = WorldGen.genRand.Next(4, 9);
                for (int y = surfaceY + 1; y <= surfaceY + dirtDepth && y <= bottom; y++)
                {
                    Tile t = Framing.GetTileSafely(x, y);
                    if (!t.HasTile)
                        continue;
                    t.TileType = TileID.Dirt;
                    t.IsHalfBlock = false;
                    t.Slope = SlopeType.Solid;
                }

                int stoneStart = surfaceY + dirtDepth + WorldGen.genRand.Next(2, 5);
                for (int y = stoneStart; y <= Math.Min(bottom, stoneStart + 18); y++)
                {
                    Tile t = Framing.GetTileSafely(x, y);
                    if (!t.HasTile)
                        continue;
                    t.TileType = TileID.Stone;
                    t.IsHalfBlock = false;
                    t.Slope = SlopeType.Solid;
                }
            }

            CarveSmallCavesAroundXia(profile, radius);
            DecorateForestAroundXia(profile, radius);
        }

        private static void CarveSmallCavesAroundXia(XiaLakeProfile profile, int radius)
        {
            int left = ClampInt(profile.CenterX - radius, 10, Main.maxTilesX - 10);
            int right = ClampInt(profile.CenterX + radius, 10, Main.maxTilesX - 10);
            int top = ClampInt(profile.TopY + 8, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(profile.Bounds.Bottom + radius, 10, Main.maxTilesY - 10);
            int caveCount = ClampInt(radius / 40, 4, 10);

            for (int i = 0; i < caveCount; i++)
            {
                int cx = WorldGen.genRand.Next(left, right + 1);
                int cy = WorldGen.genRand.Next(top, Math.Min(bottom, top + 28));
                int r = WorldGen.genRand.Next(2, 6);

                for (int x = cx - r; x <= cx + r; x++)
                {
                    for (int y = cy - r; y <= cy + r; y++)
                    {
                        if (x < 10 || x >= Main.maxTilesX - 10 || y < 10 || y >= Main.maxTilesY - 10)
                            continue;
                        float dx = x - cx;
                        float dy = y - cy;
                        if (dx * dx + dy * dy > r * r)
                            continue;

                        Tile tile = Framing.GetTileSafely(x, y);
                        tile.HasTile = false;
                        tile.LiquidAmount = 0;
                        WorldGen.SquareTileFrame(x, y, true);
                    }
                }
            }
        }

        private static void DecorateForestAroundXia(XiaLakeProfile profile, int radius)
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

                if (WorldGen.genRand.NextFloat() < 0.07f)
                {
                    WorldGen.PlaceTile(x, surfaceY - 1, TileID.Plants, mute: true, forced: true);
                }
                else if (WorldGen.genRand.NextFloat() < 0.05f)
                {
                    WorldGen.PlaceTile(x, surfaceY - 1, TileID.SmallPiles, mute: true, forced: true);
                }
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

        private static void PreclearTempleArea(TempleProfile profile, XiaLakeProfile? xiaProfile)
        {
            IslandBounds bounds = profile.Bounds;
            int down = ClampInt(profile.IslandHeight + 12, 16, 90);
            int maxBottom = bounds.Bottom + down;
            if (xiaProfile.HasValue)
                maxBottom = Math.Min(maxBottom, xiaProfile.Value.TopY - 4);

            ClearTilesAndWallsInRect(bounds.Left - 6, bounds.Right + 6, bounds.Top - 6, maxBottom);
            ClearBackgroundInRect(bounds.Left - 10, bounds.Right + 10, bounds.Top - 8, maxBottom + 12);
        }

        private static void SealXiaLakeIsland(XiaLakeProfile profile)
        {
            IslandBounds bounds = profile.Bounds;
            int left = bounds.Left;
            int right = bounds.Right;
            int top = bounds.Top;
            int bottom = bounds.Bottom;
            int centerX = profile.CenterX;
            int islandHalfWidth = Math.Max(1, profile.IslandHalfWidth);
            int lowerDepth = Math.Max(1, profile.LowerDepth);
            int lakeRadius = Math.Max(1, profile.LakeRadius);
            int lakeMaxDepth = Math.Max(1, profile.LakeMaxDepth);
            int lakeLeft = ClampInt(centerX - lakeRadius, left, right);
            int lakeRight = ClampInt(centerX + lakeRadius - 1, left, right);
            int cornerRadius = ClampInt(5, 0, Math.Max(0, (lakeRight - lakeLeft) / 2));

            for (int x = left; x <= right; x++)
            {
                float dx = (x - centerX) / (float)islandHalfWidth;
                float dxAbs = Math.Abs(dx);
                if (dxAbs > 1f)
                    continue;

                float roundProfile = MathF.Sqrt(1f - dxAbs * dxAbs);
                int roundDepth = (int)Math.Round(roundProfile * lowerDepth);
                int diamondDepth = (int)Math.Round((1f - dxAbs) * lowerDepth);
                int depth = ClampInt(LerpInt(roundDepth, diamondDepth, 0.55f), 4, lowerDepth + 2);

                int colTop = top;
                int colBottom = ClampInt(top + depth, top + 2, bottom);

                int lakeDepth = 0;
                bool inLake = x >= lakeLeft && x <= lakeRight;
                if (inLake)
                    lakeDepth = GetRectLakeDepth(x, lakeLeft, lakeRight, lakeMaxDepth, cornerRadius);

                for (int y = colTop; y <= colBottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (tile.HasTile || tile.LiquidAmount > 0)
                        continue;

                    if (inLake && lakeDepth > 0 && y >= colTop && y <= colTop + lakeDepth - 1)
                        continue;

                    ushort tileType;
                    if (y <= colTop + 1)
                        tileType = TileID.Grass;
                    else if (y <= colTop + 4)
                        tileType = TileID.Dirt;
                    else
                        tileType = TileID.Stone;

                    SetTile(x, y, tileType);
                    WorldGen.SquareTileFrame(x, y, true);
                }
            }
        }

        private static int GetRectLakeDepth(int x, int left, int right, int maxDepth, int cornerRadius)
        {
            if (maxDepth <= 0 || right < left)
                return 0;

            int distLeft = x - left;
            int distRight = right - x;
            int edgeDist = Math.Min(distLeft, distRight);
            int radius = ClampInt(cornerRadius, 0, Math.Max(0, (right - left) / 2));
            if (radius <= 0 || edgeDist >= radius)
                return maxDepth;

            float d = radius - edgeDist;
            float y = maxDepth - radius + MathF.Sqrt(MathF.Max(0f, radius * radius - d * d));
            return ClampInt((int)Math.Round(y), 0, maxDepth);
        }

        private static void ClearPitMouth(int centerX, int pitSurfaceY, OlympusRangeSettings settings, IslandBounds? protectedIsland)
        {
            int topClearOffset = settings.PitTopOffset + settings.PitRimCleanupUp + 4;
            topClearOffset = (int)Math.Round(topClearOffset * 1.2f);
            int topY = Math.Max(5, pitSurfaceY - topClearOffset);
            int bottomY = Math.Min(Main.maxTilesY - 10, pitSurfaceY + settings.PitRimCleanupDown + 10);
            int height = Math.Max(1, bottomY - topY);

            int topHalf = settings.PitTopHalfWidth + settings.PitMouthExtra + 6;
            int bottomHalf = settings.PitTopHalfWidth + settings.PitMouthExtra + 2;
            bool protect = protectedIsland.HasValue;
            IslandBounds protectedBounds = protectedIsland.GetValueOrDefault();
            const int ProtectPadding = 1;

            for (int y = topY; y <= bottomY; y++)
            {
                float t = (y - topY) / (float)height;
                int halfWidth = ClampInt(LerpInt(topHalf, bottomHalf, t), settings.PitMidHalfWidth, topHalf);
                int left = Math.Max(10, centerX - halfWidth);
                int right = Math.Min(Main.maxTilesX - 10, centerX + halfWidth);

                for (int x = left; x <= right; x++)
                {
                    if (protect &&
                        x >= protectedBounds.Left - ProtectPadding &&
                        x <= protectedBounds.Right + ProtectPadding &&
                        y >= protectedBounds.Top - ProtectPadding &&
                        y <= protectedBounds.Bottom + ProtectPadding)
                    {
                        continue;
                    }
                    Tile tile = Framing.GetTileSafely(x, y);
                    tile.HasTile = false;
                    tile.LiquidAmount = 0;
                    if (tile.WallType != 0)
                    {
                        tile.WallType = 0;
                        tile.WallColor = 0;
                        WorldGen.SquareWallFrame(x, y, true);
                    }
                    WorldGen.SquareTileFrame(x, y, true);
                }
            }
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
                    WorldGen.SquareTileFrame(x, y, true);
                }
            }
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
                        WorldGen.SquareWallFrame(x, y, true);
                    }
                }
            }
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
                        WorldGen.SquareWallFrame(x, y, true);
                    }
                }
            }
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
                    tile.HasTile = false;
                    tile.LiquidAmount = 0;
                    if (tile.WallType != 0)
                    {
                        tile.WallType = 0;
                        tile.WallColor = 0;
                    }

                    WorldGen.SquareTileFrame(x, y, true);
                    WorldGen.SquareWallFrame(x, y, true);
                }
            }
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

        private static void DecorateMountainTrees(OlympusRangeRegion region, int pitSurfaceY, OlympusRangeSettings settings)
        {
            int noTreeHalfWidth = settings.PitTopHalfWidth + settings.PitMouthExtra + settings.PitEdgeBuffer + 8;
            int leftStart = ClampInt(region.StartX + 4, 10, Main.maxTilesX - 10);
            int leftEnd = ClampInt(region.CenterX - noTreeHalfWidth, 10, Main.maxTilesX - 10);
            int rightStart = ClampInt(region.CenterX + noTreeHalfWidth, 10, Main.maxTilesX - 10);
            int rightEnd = ClampInt(region.EndX - 4, 10, Main.maxTilesX - 10);

            if (leftEnd > leftStart)
                DecorateMountainSide(leftStart, leftEnd, pitSurfaceY, settings);
            if (rightEnd > rightStart)
                DecorateMountainSide(rightStart, rightEnd, pitSurfaceY, settings);
        }

        private static void DecorateMountainSide(int startX, int endX, int pitSurfaceY, OlympusRangeSettings settings)
        {
            int heightSpan = Math.Max(30, pitSurfaceY - settings.PeakTargetY);
            for (int pass = 0; pass < 3; pass++)
            {
                int lastTreeX = int.MinValue / 2;
                float densityBoost = pass == 0 ? 1.25f : (pass == 1 ? 1.0f : 0.85f);

                for (int x = startX; x <= endX; x++)
                {
                    if (!TryFindSurfaceY(x, out int surfaceY))
                        continue;

                    float heightT = (pitSurfaceY - surfaceY) / (float)heightSpan;
                    if (heightT < 0f)
                        heightT = 0f;
                    if (heightT > 1f)
                        heightT = 1f;

                    float density = (1.15f + (0.45f - 1.15f) * heightT) * densityBoost;
                    density = MathHelper.Clamp(density, 0.15f, 1.35f);
                    int minSpacing = (int)Math.Round(1 + 1.2f * heightT);
                    int minClearance = (int)Math.Round(18 - 6 * heightT);

                    if (x - lastTreeX < minSpacing)
                        continue;
                    if (WorldGen.genRand.NextFloat() > density)
                        continue;

                    if (ForceGrowTree(x, surfaceY, minClearance))
                        lastTreeX = x;
                }
            }
        }

        private static bool TryPrepareTreeSoil(int x, int surfaceY)
        {
            if (surfaceY <= 5 || surfaceY >= Main.maxTilesY - 10)
                return false;

            Tile tile = Main.tile[x, surfaceY];
            if (tile == null || !tile.HasTile)
                return false;

            if (tile.TileType == TileID.Grass)
                return true;

            if (tile.TileType == TileID.Dirt || tile.TileType == TileID.Stone || IsSnowTile(tile.TileType))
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

        private static bool ForceGrowTree(int x, int surfaceY, int clearance)
        {
            if (!TryPrepareTreeSoil(x, surfaceY))
                return false;

            int top = Math.Max(5, surfaceY - Math.Max(6, clearance));
            for (int y = surfaceY - 1; y >= top; y--)
            {
                Tile t = Framing.GetTileSafely(x, y);
                t.HasTile = false;
                t.LiquidAmount = 0;
            }

            for (int y = surfaceY - 1; y >= top; y--)
                WorldGen.SquareTileFrame(x, y, true);

            int saplingY = surfaceY - 1;
            if (saplingY <= 5)
                return false;

            WorldGen.PlaceObject(x, saplingY, TileID.Saplings, true);
            Tile saplingTile = Framing.GetTileSafely(x, saplingY);
            if (!saplingTile.HasTile || saplingTile.TileType != TileID.Saplings)
                return false;

            WorldGen.GrowTree(x, surfaceY);
            Tile trunk = Main.tile[x, surfaceY - 1];
            if (trunk != null && trunk.HasTile && trunk.TileType == TileID.Trees)
                return true;

            WorldGen.GrowTree(x, surfaceY);
            trunk = Main.tile[x, surfaceY - 1];
            if (trunk != null && trunk.HasTile && trunk.TileType == TileID.Trees)
                return true;

            if (saplingTile.HasTile && saplingTile.TileType == TileID.Saplings)
                WorldGen.KillTile(x, saplingY, false, false, true);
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

        private static void DecorateXiaLakeIsland(XiaLakeProfile profile)
        {
            const float PlantChance = 0.10f;
            const int TreeSpacingMin = 2;
            const int TreeSpacingMax = 3;
            int left = profile.Bounds.Left;
            int right = profile.Bounds.Right;
            int top = profile.Bounds.Top;
            int bottom = profile.Bounds.Bottom;
            GetPortalReservedBounds(profile, out int portalLeft, out int portalRight, out int portalTop, out int portalBottom);

            int nextTreeX = left + 2;
            for (int x = left + 2; x <= right - 2; x++)
            {
                if (x >= portalLeft && x <= portalRight)
                    continue;

                int surfaceY = FindGrassSurfaceY(x, top, bottom);
                if (surfaceY <= 0)
                    continue;

                if (surfaceY >= portalTop && surfaceY <= portalBottom)
                    continue;

                Tile above = Main.tile[x, surfaceY - 1];
                if (above != null && (above.HasTile || above.LiquidAmount > 0))
                    continue;

                if (x >= nextTreeX)
                {
                    if (ForceGrowTree(x, surfaceY, 18))
                    {
                        int spacing = WorldGen.genRand.Next(TreeSpacingMin, TreeSpacingMax + 1);
                        nextTreeX = x + spacing;
                    }
                }
                else if (WorldGen.genRand.NextFloat() < PlantChance)
                {
                    WorldGen.PlaceTile(x, surfaceY - 1, TileID.Plants, true);
                }
            }
        }

        private static void ClearPortalVegetation(XiaLakeProfile profile)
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
                        t.TileType == TileID.Saplings ||
                        t.TileType == TileID.Plants)
                    {
                        WorldGen.KillTile(x, y, false, false, true);
                        WorldGen.SquareTileFrame(x, y, true);
                    }
                }
            }
        }

        private static void GetPortalReservedBounds(XiaLakeProfile profile, out int left, out int right, out int top, out int bottom)
        {
            int lakeTop = profile.TopY + 1;
            int baseY = lakeTop - 2;
            int topLeftX = profile.CenterX - AncientDeepLightPortalShared.OriginX;
            int topLeftY = baseY - AncientDeepLightPortalShared.OriginY;

            left = topLeftX - 3;
            right = topLeftX + AncientDeepLightPortalShared.Width + 2;
            top = topLeftY - 3;
            bottom = topLeftY + AncientDeepLightPortalShared.Height + 2;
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
                    if (t != null && t.HasTile && t.TileType == TileID.Saplings)
                    {
                        WorldGen.KillTile(x, y, false, false, true);
                        WorldGen.SquareTileFrame(x, y, true);
                    }
                }
            }
        }

        private static int GetPitHalfWidth(float depthT, OlympusRangeSettings settings)
        {
            float topEnd = settings.PitTopHeightRatio;
            float midEnd = Math.Min(1f, topEnd + settings.PitMidHeightRatio);

            if (depthT < topEnd)
            {
                float t = SmoothStep(MathHelper.Clamp(depthT / Math.Max(0.0001f, topEnd), 0f, 1f));
                return LerpInt(settings.PitTopHalfWidth + settings.PitMouthExtra, settings.PitMidHalfWidth, t);
            }
            if (depthT < midEnd)
            {
                return settings.PitMidHalfWidth;
            }

            float bottomT = SmoothStep(MathHelper.Clamp((depthT - midEnd) / Math.Max(0.0001f, 1f - midEnd), 0f, 1f));
            return LerpInt(settings.PitMidHalfWidth, settings.PitBottomHalfWidth + settings.PitMouthExtra, bottomT);
        }

        private static void FrameRiftArea(OlympusRangeRegion region, int pitSurfaceY, OlympusRangeSettings settings)
        {
            int frameTop = ClampInt(pitSurfaceY - 60, 10, Main.maxTilesY - 10);
            int frameBottom = ClampInt(pitSurfaceY + settings.MountainFillDepth + 80, 10, Main.maxTilesY - 10);

            for (int x = region.StartX; x <= region.EndX; x++)
            {
                for (int y = frameTop; y <= frameBottom; y++)
                {
                    WorldGen.SquareTileFrame(x, y, true);
                }
            }
        }
        private static void SetTile(int x, int y, ushort tileType)
        {
            if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                return;

            Tile tile = Framing.GetTileSafely(x, y);

            tile.HasTile = true;
            tile.TileType = tileType;
            tile.IsHalfBlock = false;
            tile.Slope = SlopeType.Solid;
            tile.LiquidAmount = 0;
        }

        private static void FillSlabs(int startX, int startY, int width, int height)
        {
            int left = ClampInt(startX, 0, Main.maxTilesX - 1);
            int right = ClampInt(startX + width - 1, 0, Main.maxTilesX - 1);
            int top = ClampInt(startY, 0, Main.maxTilesY - 1);
            int bottom = ClampInt(startY + height - 1, 0, Main.maxTilesY - 1);

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    tile.TileType = TileID.StoneSlab;
                    tile.HasTile = true;
                    tile.Slope = SlopeType.Solid;
                    tile.IsHalfBlock = false;
                    tile.LiquidAmount = 0;
                }
            }
        }

        private static void ClearTile(int x, int y)
        {
            if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                return;

            Tile tile = Framing.GetTileSafely(x, y);

            tile.HasTile = false;
            tile.LiquidAmount = 0;
        }

        private static void ClearTileAndWall(int x, int y)
        {
            if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                return;

            Tile tile = Framing.GetTileSafely(x, y);
            tile.HasTile = false;
            tile.LiquidAmount = 0;
            if (tile.WallType != 0)
            {
                tile.WallType = 0;
                tile.WallColor = 0;
                WorldGen.SquareWallFrame(x, y, true);
            }
            WorldGen.SquareTileFrame(x, y, true);
        }

        private static void SetLiquid(int x, int y, byte amount, int liquidType)
        {
            if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                return;

            Tile tile = Framing.GetTileSafely(x, y);
            tile.LiquidType = liquidType;
            tile.LiquidAmount = amount;
            if (amount > 0)
                tile.HasTile = false;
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
            if (value < min)
                return min;
            if (value > max)
                return max;
            return value;
        }

        private static bool TryFindSurfaceY(int x, out int surfaceY)
        {
            surfaceY = -1;

            const int StartScanY = 50;
            int endY = (int)Main.worldSurface;

            if (endY <= StartScanY + 5)
                endY = StartScanY + 5;

            for (int y = StartScanY; y < endY; y++)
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
