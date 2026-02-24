using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.Utilities;
using Terraria.WorldBuilding;
using Luxcinder.Configs;

namespace Luxcinder.Content.World.OlympusRange
{
    public static class OlympusRangeWorldGen
    {
        public const string OlympusRangeName = "神圣而伟大的山脉";
        private const string MountainsProgressText = OlympusRangeName + "正在拔地而起。";
        private const string PitProgressText = "有一种不属于这里的无穷的力量贯穿了人间和地狱";
        private const string XiaProgressText = "有巨大岛屿从深坑中苏醒了";
        private const string TempleProgressText = "放眼望去，从未见过建筑从宇宙中降落在了泰拉大陆";
        private static volatile string _currentProgressText = MountainsProgressText;
        public static string OlympusRangeProgressText => _currentProgressText ?? MountainsProgressText;
        public static volatile bool OlympusRangeActive;

        private const string PassMountainsName = "Luxcinder_OlympusRange_Mountains";
        private const string PassPitName = "Luxcinder_OlympusRange_Pit";
        private const string PassXiaName = "Luxcinder_OlympusRange_XiaLake";
        private const string PassTempleName = "Luxcinder_OlympusRange_Temple";
        private const string PassFinalCleanupName = "Luxcinder_OlympusRange_FinalCleanup";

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
            tasks.Insert(insertIndex + 2, new PassLegacy(PassXiaName, GenerateXiaLakePass));
            tasks.Insert(insertIndex + 3, new PassLegacy(PassTempleName, GenerateTemplePass));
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

            tasks.Insert(insertIndex, new PassLegacy(PassFinalCleanupName, GenerateFinalCleanupPass));
        }

        private static void GenerateMountainsPass(GenerationProgress progress, GameConfiguration configuration)
        {
            RunOlympusPass(progress, MountainsProgressText, context =>
            {
                BuildMountains(context.Region, context.SurfaceCache, context.PitSurfaceY, context.Settings);
                DecorateMountainTrees(context.Region, context.PitSurfaceY, context.Settings);
            });
        }

        private static void GeneratePitPass(GenerationProgress progress, GameConfiguration configuration)
        {
            RunOlympusPass(progress, PitProgressText, context =>
            {
                CarvePit(context.Region.CenterX, context.PitSurfaceY, context.Settings);
            });
        }

        private static void GenerateXiaLakePass(GenerationProgress progress, GameConfiguration configuration)
        {
            RunOlympusPass(progress, XiaProgressText, context =>
            {
                BuildXiaLakeIsland(context.Region.CenterX, context.PitSurfaceY, context.Settings, out IslandBounds bounds);
                context.XiaBounds = bounds;
                context.HasXiaBounds = true;
            });
        }

        private static void GenerateTemplePass(GenerationProgress progress, GameConfiguration configuration)
        {
            RunOlympusPass(progress, TempleProgressText, context =>
            {
                BuildTempleSanctuaryIsland(context.Region.CenterX, context.Settings, out IslandBounds bounds);
                context.TempleBounds = bounds;
                context.HasTempleBounds = true;

                ClearBackgroundInRect(bounds.Left - 6, bounds.Right + 6, bounds.Top - 6, bounds.Bottom + 6);

                if (context.HasXiaBounds && context.HasTempleBounds)
                    ClearBackgroundBetweenIslands(context.XiaBounds, context.TempleBounds);

                FrameRiftArea(context.Region, context.PitSurfaceY, context.Settings);
            });
        }

        private static void GenerateFinalCleanupPass(GenerationProgress progress, GameConfiguration configuration)
        {
            if (!TryGetContext(out OlympusRangeContext context))
                return;

            if (context.HasXiaBounds)
                ClearBackgroundInRect(context.XiaBounds.Left - 4, context.XiaBounds.Right + 4, context.XiaBounds.Top - 6, context.XiaBounds.Bottom + 6);
            if (context.HasTempleBounds)
                ClearBackgroundInRect(context.TempleBounds.Left - 6, context.TempleBounds.Right + 6, context.TempleBounds.Top - 8, context.TempleBounds.Bottom + 8);
            if (context.HasXiaBounds && context.HasTempleBounds)
                ClearBackgroundBetweenIslands(context.XiaBounds, context.TempleBounds);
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
            public IslandBounds XiaBounds;
            public IslandBounds TempleBounds;

            public OlympusRangeContext(OlympusRangeRegion region, OlympusRangeSettings settings, int[] surfaceCache, int pitSurfaceY)
            {
                Region = region;
                Settings = settings;
                SurfaceCache = surfaceCache;
                PitSurfaceY = pitSurfaceY;
                HasXiaBounds = false;
                HasTempleBounds = false;
                XiaBounds = default;
                TempleBounds = default;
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

            double desertRatio = desertHits / (double)samples;
            double snowRatio = snowHits / (double)samples;
            double evilRatio = evilHits / (double)samples;

            double score = 0;
            if (evilHits > 0)
                score += 1000 + evilRatio * 1000;
            if (desertHits > 0)
                score += 300 + desertRatio * 300;
            if (snowHits > 0)
                score += 200 + snowRatio * 200;

            return score;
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

        private static void BuildXiaLakeIsland(int centerX, int pitSurfaceY, OlympusRangeSettings settings, out IslandBounds bounds)
        {
            int mouthHalfWidth = settings.PitTopHalfWidth + settings.PitMouthExtra;
            int gap = ClampInt((int)(mouthHalfWidth * 0.18f), 10, 18);
            int islandHalfWidth = Math.Max(12, mouthHalfWidth - gap);
            int radius = islandHalfWidth;
            const float XiaLowerScale = 0.4f;
            int lowerRadius = ClampInt((int)Math.Round(radius * XiaLowerScale), 6, radius);
            int topY = pitSurfaceY - ClampInt((int)Math.Round(radius * 0.55f), 16, 28);
            int bottomY = ClampInt(topY + lowerRadius, 10, Main.maxTilesY - 10);

            int left = ClampInt(centerX - islandHalfWidth, 10, Main.maxTilesX - 10);
            int right = ClampInt(centerX + islandHalfWidth, 10, Main.maxTilesX - 10);
            int top = ClampInt(topY, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(bottomY, 10, Main.maxTilesY - 10);

            bounds = new IslandBounds(left, right, top, bottom);

            for (int x = left; x <= right; x++)
            {
                float dx = (x - centerX) / (float)Math.Max(1, islandHalfWidth);
                float dxAbs = Math.Abs(dx);
                if (dxAbs > 1f)
                    continue;

                float circleProfile = MathF.Sqrt(1f - dxAbs * dxAbs);
                int circleDepth = (int)Math.Round(circleProfile * radius);
                int diamondDepth = (int)Math.Round((1f - dxAbs) * radius);
                int depth = (int)Math.Round(LerpInt(circleDepth, diamondDepth, 0.45f) * XiaLowerScale)
                            + WorldGen.genRand.Next(-2, 3);
                depth = ClampInt(depth, 3, lowerRadius + 3);

                int colTop = top;
                int colBottom = ClampInt(top + depth, top + 2, bottom);

                for (int y = colTop; y <= colBottom; y++)
                {
                    bool isTop = y <= colTop + 1;
                    ushort tileType = isTop ? TileID.Grass : (y <= colTop + 4 ? TileID.Dirt : TileID.Stone);
                    SetTile(x, y, tileType);
                }
            }

            int lakeRadius = ClampInt((int)Math.Round(islandHalfWidth * 0.45f * 1.4f), 10, islandHalfWidth - 4);
            int lakeLeft = ClampInt(centerX - lakeRadius, left, right);
            int lakeRight = ClampInt(centerX + lakeRadius, left, right);
            int lakeTop = top + 1;
            int lakeBottom = ClampInt(top + lakeRadius, top + 4, bottom - 2);

            int lakeClearRadius = ClampInt(lakeRadius + 6, 12, islandHalfWidth);
            int lakeClearLeft = ClampInt(centerX - lakeClearRadius, left, right);
            int lakeClearRight = ClampInt(centerX + lakeClearRadius, left, right);
            int lakeClearTop = ClampInt(top - 3, 10, lakeTop);

            for (int x = lakeClearLeft; x <= lakeClearRight; x++)
            {
                float dx = (x - centerX) / (float)Math.Max(1, lakeClearRadius);
                float dxAbs = Math.Abs(dx);
                if (dxAbs > 1f)
                    continue;

                float profile = MathF.Sqrt(1f - dxAbs * dxAbs);
                int depth = (int)Math.Round(profile * lakeClearRadius * 0.5f);
                int colTop = lakeClearTop;
                int colBottom = ClampInt(lakeTop + depth, lakeTop + 1, bottom);

                for (int y = colTop; y <= colBottom; y++)
                {
                    ClearTile(x, y);
                }
            }

            for (int x = lakeLeft; x <= lakeRight; x++)
            {
                float dx = (x - centerX) / (float)Math.Max(1, lakeRadius);
                float dxAbs = Math.Abs(dx);
                if (dxAbs > 1f)
                    continue;

                float profile = MathF.Sqrt(1f - dxAbs * dxAbs);
                int depth = (int)Math.Round(profile * lakeRadius * 0.5f);
                int colTop = lakeTop;
                int colBottom = ClampInt(lakeTop + depth, lakeTop + 2, lakeBottom);

                for (int y = colTop; y <= colBottom; y++)
                {
                    ClearTile(x, y);
                    SetLiquid(x, y, 255, LiquidID.Water);
                }
            }

            ClearBackgroundInRect(left - 2, right + 2, top - 2, bottom + 2);

            DecorateXiaLakeIsland(left, right, top, bottom);
        }
        private static void BuildTempleSanctuaryIsland(int centerX, OlympusRangeSettings settings, out IslandBounds bounds)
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

            bounds = new IslandBounds(left, right, top, bottom);

            ClearTilesAndWallsInRect(left - 6, right + 6, top - 6, bottom + 6);

            int plateauTopY = ClampInt(centerY - (int)Math.Round(islandHeight * 0.85f), top, centerY);

            for (int x = left; x <= right; x++)
            {
                float dx = (x - centerX) / (float)Math.Max(1, islandHalfWidth);
                float dxAbs = Math.Abs(dx);
                if (dxAbs > 1f)
                    continue;

                float profile = MathF.Sqrt(1f - dxAbs * dxAbs);
                int columnHalf = Math.Max(1, (int)Math.Round(profile * islandHeight));
                int colTop = plateauTopY;
                int colBottom = ClampInt(centerY + columnHalf, top, bottom);

                int rugged = (int)Math.Round((1f - profile) * 8f);
                int noise = WorldGen.genRand.Next(-2, 5);
                colBottom = ClampInt(colBottom + rugged + noise, top, bottom);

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
            for (int pass = 0; pass < 2; pass++)
            {
                int lastTreeX = int.MinValue / 2;
                float densityBoost = pass == 0 ? 1f : 0.7f;

                for (int x = startX; x <= endX; x++)
                {
                    if (!TryFindSurfaceY(x, out int surfaceY))
                        continue;

                    float heightT = (pitSurfaceY - surfaceY) / (float)heightSpan;
                    if (heightT < 0f)
                        heightT = 0f;
                    if (heightT > 1f)
                        heightT = 1f;

                    float density = (0.95f + (0.25f - 0.95f) * heightT) * densityBoost;
                    int minSpacing = (int)Math.Round(1 + 2 * heightT);
                    int minClearance = (int)Math.Round(22 - 10 * heightT);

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

            if (tile.TileType == TileID.Dirt)
            {
                tile.TileType = TileID.Grass;
                tile.HasTile = true;
                WorldGen.SquareTileFrame(x, surfaceY, true);
                return true;
            }

            if (tile.TileType == TileID.SnowBlock)
                return true;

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

            WorldGen.GrowTree(x, surfaceY);
            Tile trunk = Main.tile[x, surfaceY - 1];
            if (trunk != null && trunk.HasTile && trunk.TileType == TileID.Trees)
                return true;

            WorldGen.GrowTree(x, surfaceY);
            trunk = Main.tile[x, surfaceY - 1];
            return trunk != null && trunk.HasTile && trunk.TileType == TileID.Trees;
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

        private static void DecorateXiaLakeIsland(int left, int right, int top, int bottom)
        {
            const float PlantChance = 0.14f;
            const float SaplingChance = 0.04f;

            for (int x = left + 2; x <= right - 2; x++)
            {
                float roll = WorldGen.genRand.NextFloat();
                if (roll > (PlantChance + SaplingChance))
                    continue;

                int surfaceY = FindGrassSurfaceY(x, top, bottom);
                if (surfaceY <= 0)
                    continue;

                Tile above = Main.tile[x, surfaceY - 1];
                if (above != null && (above.HasTile || above.LiquidAmount > 0))
                    continue;

                if (roll <= SaplingChance)
                {
                    ForceGrowTree(x, surfaceY, 18);
                }
                else
                {
                    WorldGen.PlaceTile(x, surfaceY - 1, TileID.Plants, true);
                }
            }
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

        private static void ClearTile(int x, int y)
        {
            if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                return;

            Tile tile = Framing.GetTileSafely(x, y);

            tile.HasTile = false;
            tile.LiquidAmount = 0;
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
    }
}
