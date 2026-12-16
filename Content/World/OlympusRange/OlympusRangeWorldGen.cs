using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;
using Terraria.WorldBuilding;
using Terraria.Localization;
using Terraria.ModLoader;
using Luxcinder.Configs;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Luxcinder;
namespace Luxcinder.Content.World.OlympusRange
{
    public static partial class OlympusRangeWorldGen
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

        private const int PortalFoundationRiseTiles = 7;
        internal const int IslandMountainEdgeBuffer = 13;
        private static OlympusRangeContext _context;
        private static readonly HashSet<Point> RootCaveCells = new();

        public static void Reset()
        {
            OlympusRangeActive = false;
            _context = null;
            pendingAudit = null;
            RootCaveCells.Clear();
            _currentProgressText = MountainsProgressText;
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

        private sealed class OlympusRangeContext
        {
            public readonly OlympusRangeRegion Region;
            public readonly OlympusRangeSettings Settings;
            public readonly int[] SurfaceCache;
            public readonly int[] SurfaceAirTop, IslandAirTop;
            public readonly bool[] NativeToe, NativeGrass;
            public int[] FoundationCeilings;
            public int LeftPeak, RightPeak;
            public int? LeftSummitY, RightSummitY;
            public int LeftToe, RightToe, CaveTop, CaveBottom;
            public readonly int BaseSurfaceY;
            public readonly int[] MountainSurfaceTargets;
            public TempleProfile TempleProfile;
            public SacredValleyProfile ValleyProfile;

            public OlympusRangeContext(OlympusRangeRegion region, OlympusRangeSettings settings, int[] surfaceCache, int baseSurfaceY)
            {
                Region = region;
                Settings = settings;
                SurfaceCache = surfaceCache;
                SurfaceAirTop = new int[region.Width];
                IslandAirTop = new int[region.Width];
                NativeToe = new bool[region.Width];
                NativeGrass = new bool[region.Width];
                BaseSurfaceY = baseSurfaceY;
                MountainSurfaceTargets = new int[region.Width];
                for (int i = 0; i < MountainSurfaceTargets.Length; i++)
                    MountainSurfaceTargets[i] = -1;
                TempleProfile = default;
                ValleyProfile = default;
            }

        }

        private readonly struct OlympusRangeSettings
        {
            public readonly int RegionWidth;
            public readonly bool JungleRange;
            public readonly bool IslandRange;
            public readonly int CoreWidth;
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

            public OlympusRangeSettings(float scale, int? fittedWidth = null, int lowerSummits = 0,
                bool jungleRange = false, bool islandRange = false, int? coreWidth = null)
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
                JungleRange = jungleRange;
                IslandRange = islandRange;
                int configuredWidth = ClampInt(
                    (int)Math.Round(worldWidth * 0.16f * scale * HorizontalScale),
                    minRegionWidth,
                    maxRegionWidth);

                RegionWidth = fittedWidth ?? configuredWidth;
                CoreWidth = JungleRange ? Math.Min(configuredWidth, RegionWidth) : coreWidth ?? RegionWidth;
                CentralGapHalfWidth = IslandRange ? IslandValleyHalfWidth : ClampInt((int)Math.Round(CoreWidth * 0.11f), 50, CoreWidth / 4);
                CentralGapExtraWidth = ClampInt((int)Math.Round(CoreWidth * 0.025f), 4, 28);
                MountainEdgeBuffer = IslandRange ? IslandMountainEdgeBuffer : ClampInt((int)Math.Round(CoreWidth * 0.01f), 4, 13);

                PeakTargetY = Math.Max(40, (int)(Main.worldSurface * 0.35f * (1f - PeakHeightBoost) * 0.8f)) + lowerSummits;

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

            public OlympusRangeRegion(int startX, int endX, int saddleOffset = 0)
            {
                StartX = startX;
                EndX = endX;
                Width = endX - startX + 1;
                CenterX = startX + Width / 2 + saddleOffset;
            }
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

        private static void PlanMountainSlopes(
            OlympusRangeRegion region,
            int[] surfaceCache,
            int baseSurfaceY,
            OlympusRangeSettings settings,
            int[] mountainSurfaceTargets, int mountainNoiseSeed, int leftPeakX, int rightPeakX,
            int? leftSummitY, int? rightSummitY)
        {
            int edgeBuffer = settings.MountainEdgeBuffer;
            int leftStart = region.StartX;
            int leftEnd = region.CenterX - settings.CentralGapHalfWidth - edgeBuffer;
            int rightStart = region.CenterX + settings.CentralGapHalfWidth + edgeBuffer;
            int rightEnd = region.EndX;
            int saddleY = ComputeSacredSaddleY(baseSurfaceY, settings);
            int fullPeakY = Math.Min(settings.PeakTargetY, baseSurfaceY - 30);
            int mountainHeight = Math.Max(30, baseSurfaceY - fullPeakY);
            int rightPeakY = fullPeakY + (int)Math.Round(mountainHeight * (1f - settings.RightPeakHeightFactor));
            if (settings.IslandRange)
            {
                PlanIslandRidge(region, surfaceCache, mountainSurfaceTargets, leftEnd, leftPeakX, leftStart,
                    leftSummitY ?? fullPeakY, saddleY, mountainNoiseSeed, west: true);
                PlanIslandRidge(region, surfaceCache, mountainSurfaceTargets, rightStart, rightPeakX, rightEnd,
                    rightSummitY ?? rightPeakY, saddleY, mountainNoiseSeed + 137, west: false);
                return;
            }

            if (leftEnd > leftStart)
            {
                PlanAsymmetricMountain(
                    region,
                    surfaceCache,
                    leftStart,
                    leftEnd,
                    leftPeakX,
                    leftSummitY ?? fullPeakY,
                    saddleY,
                    innerEdgeOnRight: true,
                    noiseAmplitude: 2.2f,
                    settings: settings,
                    mountainSurfaceTargets: mountainSurfaceTargets,
                    noiseSeed: mountainNoiseSeed);
            }

            if (rightEnd > rightStart)
            {
                PlanAsymmetricMountain(
                    region,
                    surfaceCache,
                    rightStart,
                    rightEnd,
                    rightPeakX,
                    rightSummitY ?? rightPeakY,
                    saddleY,
                    innerEdgeOnRight: false,
                    noiseAmplitude: 3.4f,
                    settings: settings,
                    mountainSurfaceTargets: mountainSurfaceTargets,
                    noiseSeed: mountainNoiseSeed);
            }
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

        private static void ComputePeakSpan(OlympusRangeRegion region, OlympusRangeSettings settings, Point offset, out int leftPeakX, out int rightPeakX)
        {
            int edgeBuffer = settings.MountainEdgeBuffer;
            int leftStart = region.StartX;
            int leftEnd = region.CenterX - settings.CentralGapHalfWidth - edgeBuffer;
            int rightStart = region.CenterX + settings.CentralGapHalfWidth + edgeBuffer;
            int rightEnd = region.EndX;

            leftPeakX = leftEnd > leftStart ? LerpInt(leftStart, leftEnd, 0.58f + offset.X * 0.115f) : region.StartX;
            rightPeakX = rightEnd > rightStart ? LerpInt(rightStart, rightEnd, 0.42f + offset.Y * 0.115f) : region.EndX;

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

        private static void PlanAsymmetricMountain(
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

                if (!innerEdgeOnRight && x < peakX)
                {
                    float ascent = (x - startX) / (float)Math.Max(1, peakX - startX);
                    float shoulder = GetEastRidgeShoulder(ascent);
                    targetYFloat = MathHelper.Lerp(targetYFloat, MathHelper.Lerp(saddleY, peakY, shoulder), 0.68f);
                    wobble *= 0.43f;
                    detail *= 0.38f;
                }
                else if (innerEdgeOnRight && x < peakX)
                {
                    float ascent = (x - startX) / (float)Math.Max(1, peakX - startX);
                    detail += MathF.Sin(ascent * MathHelper.Pi) * (1f - Math.Abs(2f * ridgeN - 1f)) * 4f;
                }

                int outerDistance = innerEdgeOnRight ? x - startX : endX - x;
                float foothillBlend = SmoothStep(outerDistance / Math.Max(18f, width * 0.16f));
                targetYFloat = MathHelper.Lerp(columnBaseY - 1, targetYFloat, foothillBlend);
                detail *= foothillBlend;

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

            float foldedX = 0.27f * x + 18f * MathF.Sin(x * 0.021f);
            float fracturedBed = y + foldedX + 7f * MathF.Sin(x * 0.055f);
            float materialNoise = MathF.Sin(fracturedBed * 0.16f) * 0.82f +
                MathF.Sin(fracturedBed * 0.061f + x * 0.027f) * 0.58f +
                MathF.Sin(x * 0.093f + y * 0.077f) * 0.25f;
            float clayNoise = MathF.Sin(fracturedBed * 0.11f + 1.7f) *
                (0.58f + 0.40f * MathF.Sin(x * 0.084f + y * 0.028f)) +
                0.43f * MathF.Sin(fracturedBed * 0.25f);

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
            public readonly int IslandHalfWidth;
            public readonly int IslandHeight;
            public readonly int PlateauTopY;
            public readonly IslandBounds Bounds;

            public TempleProfile(int centerX, int islandHalfWidth, int islandHeight, int plateauTopY, IslandBounds bounds)
            {
                CenterX = centerX;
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

        private static TempleProfile ComputeTempleProfile(OlympusRangeContext context)
        {
            int centerX = context.Region.CenterX;
            OlympusRangeSettings settings = context.Settings;
            int centralHalfWidth = settings.CentralGapHalfWidth + settings.CentralGapExtraWidth;
            int gap = ClampInt((int)(centralHalfWidth * 0.18f), 10, 18);
            int islandHalfWidth = Math.Max(14, centralHalfWidth - gap);
            int baseHeight = ClampInt((int)Math.Round(islandHalfWidth * 0.55f), 20, 60);
            int islandHeight = ClampInt((int)Math.Round(baseHeight * 0.30f), 8, 28);
            int plateauOffset = (int)Math.Round(islandHeight * 0.85f);
            int centerDrop = (int)Math.Round(islandHeight * 0.30f);
            const int IslandCourtyardBelowSummit = 24;
            int topY = Math.Max(20, settings.IslandRange
                ? context.MountainSurfaceTargets.Min() + IslandCourtyardBelowSummit + centerDrop + plateauOffset - islandHeight
                : settings.PeakTargetY - 8);
            int centerY = ClampInt(topY + islandHeight, 30, Main.maxTilesY - 200);
            centerY = ClampInt(centerY - centerDrop, 30, Main.maxTilesY - 200);

            int left = ClampInt(centerX - islandHalfWidth, 10, Main.maxTilesX - 10);
            int right = ClampInt(centerX + islandHalfWidth, 10, Main.maxTilesX - 10);
            int top = ClampInt(centerY - islandHeight, 10, Main.maxTilesY - 10);
            int bottom = ClampInt(centerY + islandHeight, 10, Main.maxTilesY - 10);

            IslandBounds bounds = new IslandBounds(left, right, top, bottom);
            int plateauTopY = ClampInt(centerY - plateauOffset, top, centerY);
            return new TempleProfile(centerX, islandHalfWidth, islandHeight, plateauTopY, bounds);
        }

        private static void BuildTempleSanctuaryIsland(TempleProfile profile)
        {
            IslandBounds bounds = profile.Bounds;
            int centerX = profile.CenterX;
            int left = bounds.Left;
            int right = bounds.Right;

            for (int x = left; x <= right; x++)
            {
                GetSanctuaryIslandColumn(profile, x, out int colTop, out int colBottom);
                for (int y = colTop; y <= colBottom; y++)
                    SetTile(x, y, GetSanctuaryIslandTile(profile, x, y, colTop, colBottom));
            }

            DecorateTempleSanctuaryIsland(profile);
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

            ClearTilesAndWallsInRect(left - 1, right + 1, top - 2, baseY - 1);

            BuildPortalFoundation(foundation);

            int placeY = baseY - 1;
            int tileType = AncientDeepLightPortalShared.BrokenTileType;
            bool placed = WorldGen.PlaceObject(centerX, placeY, tileType);
            if (!placed)
                return;

            BuildAositing(foundation);
            BuildingStudioIntegrations.Apply("Aositing",
                new(centerX - AositingHalfWidth, baseY - 42, 2 * AositingHalfWidth + 3, foundation.Height + 44),
                // The imported terrace was authored against a different saddle grade.
                preserveBlock: p => p.Y >= _context.MountainSurfaceTargets[p.X - _context.Region.StartX]);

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

            ScatterCommonOresInRange(region, context.MountainSurfaceTargets, region.StartX, region.EndX, maxY);
            TryScatterRareGoldVein(region, context.MountainSurfaceTargets, leftStart, leftEnd, maxY);
            TryScatterRareGoldVein(region, context.MountainSurfaceTargets, rightStart, rightEnd, maxY);
            ScatterGemsInRange(region, context.MountainSurfaceTargets, leftStart, leftEnd, maxY);
            ScatterGemsInRange(region, context.MountainSurfaceTargets, rightStart, rightEnd, maxY);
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
                PlaceMountainOre(x, y, strength, steps, oreType);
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
                PlaceMountainOre(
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
                PlaceMountainOre(x, y, strength, steps, gem);
            }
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

        private static void FillRootCaveChest(Chest chest)
        {
            OlympusRootCaveDepthBand depthBand = OlympusRangeCaveEcology.ClassifyDepth(chest.y,
                _context.CaveTop, _context.CaveBottom);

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

        private static bool TryPlaceSpeechlessSeaRuins(TempleProfile profile)
        {
            const RuinsSiteId SiteId = RuinsSiteId.SpeechlessSeaRuins;
            const int Width = SpeechlessSeaRuins.TileWidth;
            const int Height = SpeechlessSeaRuins.TileHeight;
            int left = profile.CenterX - Width / 2;
            int right = left + Width - 1;
            int floorY = profile.PlateauTopY;
            int top = floorY - Height;
            if (left - 2 < profile.Bounds.Left || right + 2 > profile.Bounds.Right ||
                !WorldGen.InWorld(left - 2, top - 2, 12) ||
                !WorldGen.InWorld(right + 2, floorY + 2, 12))
                return false;

            for (int x = left; x <= right; x++)
            {
                Tile floor = Main.tile[x, floorY];
                if (!floor.HasTile || !Main.tileSolid[floor.TileType])
                    return false;

                for (int y = top; y <= floorY; y++)
                {
                    Tile tile = Main.tile[x, y];
                    if (tile.HasTile && (Main.tileFrameImportant[tile.TileType] || IsDungeonTile(tile.TileType)))
                        return false;
                }
            }

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y < floorY; y++)
                {
                    ClearTile(x, y);
                    Main.tile[x, y].LiquidAmount = 0;
                }
                SetTile(x, floorY, TileID.StoneSlab);
            }

            Point topLeft = new(left, top);
            if (!RuinsBuildingPlacement.TryPlacePreparedSite(SiteId, topLeft, register: false))
            {
                for (int x = left; x <= right; x++)
                    SetTile(x, floorY, TileID.Grass);
                return false;
            }

            ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Info(
                $"[OlympusRange] Island ruin {SiteId}: topLeft=({left},{top}), size={Width}x{Height}, floorY={floorY}.");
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

        private static void DecorateTempleSanctuaryIsland(TempleProfile profile)
        {
            const float PlantChance = 0.10f;
            const float SaplingChance = 0.08f;
            IslandBounds bounds = profile.Bounds;
            int ruinLeft = profile.CenterX - SpeechlessSeaRuins.TileWidth / 2;
            int ruinRight = ruinLeft + SpeechlessSeaRuins.TileWidth - 1;

            for (int x = bounds.Left + 2; x <= bounds.Right - 2; x++)
            {
                float roll = WorldGen.genRand.NextFloat();
                if (roll > (PlantChance + SaplingChance) || x >= ruinLeft - 2 && x <= ruinRight + 2)
                    continue;

                GetSanctuaryIslandColumn(profile, x, out int surfaceY, out _);
                if (Main.tile[x, surfaceY].TileType != TileID.Grass)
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
            int leftStart = ClampInt(region.StartX + _context.LeftToe + 14, 10, Main.maxTilesX - 10);
            int leftEnd = ClampInt(region.CenterX - noTreeHalfWidth, 10, Main.maxTilesX - 10);
            int rightStart = ClampInt(region.CenterX + noTreeHalfWidth, 10, Main.maxTilesX - 10);
            int rightEnd = ClampInt(region.EndX - _context.RightToe - 14, 10, Main.maxTilesX - 10);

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
            DecorateMountainGroundCover(startX, endX, baseSurfaceY, settings);
            DecorateMountainTrees(startX, endX, baseSurfaceY, settings);
        }

        private static void DecorateMountainGroundCover(
            int startX,
            int endX,
            int baseSurfaceY,
            OlympusRangeSettings settings)
        {
            for (int x = startX; x <= endX; x++)
            {
                if (_context.NativeToe[x - _context.Region.StartX] || !TryFindSurfaceY(x, out int surfaceY))
                    continue;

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
                else if (settings.JungleRange && surface.TileType == TileID.JungleGrass && roll < plantChance)
                {
                    ushort plantType = WorldGen.genRand.NextBool(3) ? TileID.JunglePlants2 : TileID.JunglePlants;
                    WorldGen.PlaceTile(x, surfaceY - 1, plantType, mute: true);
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
            int lastTreeX = int.MinValue / 2;
            for (int x = startX; x <= endX; x++)
            {
                if (_context.NativeToe[x - _context.Region.StartX] || !TryFindSurfaceY(x, out int surfaceY))
                    continue;

                float heightT = GetMountainHeightT(surfaceY, baseSurfaceY, settings);
                MountainEcologyBand band = GetMountainEcologyBand(heightT);
                ushort surface = Main.tile[x, surfaceY].TileType;
                bool snowTree = settings.JungleRange && surface == TileID.SnowBlock;
                if (settings.JungleRange && !snowTree && surface != TileID.JungleGrass)
                    continue;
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

            if (tile.TileType is TileID.Grass or TileID.JungleGrass)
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

            if (!TreeFits(x, surfaceY, clearance) || !TryPrepareTreeSoil(x, surfaceY, snowTree))
                return false;

            int top = Math.Max(5, surfaceY - Math.Max(6, clearance));
            const int TrunkClearanceHalfWidth = 2;
            for (int clearX = x - TrunkClearanceHalfWidth; clearX <= x + TrunkClearanceHalfWidth; clearX++)
            {
                for (int y = surfaceY - 1; y >= top; y--)
                    if (!Main.tile[clearX, y].HasTile || IsVanillaEcologyDecoration(Main.tile[clearX, y].TileType) &&
                        !TileID.Sets.IsATreeTrunk[Main.tile[clearX, y].TileType])
                        Main.tile[clearX, y].ClearTile();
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

                float sakuraChance = x < profile.CenterX ? 0.84f : 0.34f;
                SacredValleyTreeKind treeKind = WorldGen.genRand.NextFloat() < sakuraChance
                    ? SacredValleyTreeKind.Sakura
                    : SacredValleyTreeKind.YellowWillow;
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
            if (!TreeFits(x, surfaceY, 28) || !TryPrepareTreeSoil(x, surfaceY, snowTree: false))
                return false;

            int top = Math.Max(5, surfaceY - 28);
            for (int clearX = x - 2; clearX <= x + 2; clearX++)
            {
                for (int y = surfaceY - 1; y >= top; y--)
                    if (!Main.tile[clearX, y].HasTile || IsVanillaEcologyDecoration(Main.tile[clearX, y].TileType) &&
                        !TileID.Sets.IsATreeTrunk[Main.tile[clearX, y].TileType])
                        Main.tile[clearX, y].ClearTile();
            }

            WorldGen.RangeFrame(x - 3, top - 1, x + 3, surfaceY);
            return GrowVanityTree(x, surfaceY, treeKind == SacredValleyTreeKind.YellowWillow);
        }

        internal static bool GrowVanityTree(int x, int surfaceY, bool willow = false)
        {
            return WorldGen.TryGrowingTreeByType(
                willow ? TileID.VanityTreeYellowWillow : TileID.VanityTreeSakura, x, surfaceY);
        }

        private static void GetPortalReservedBounds(SacredValleyProfile profile, out int left, out int right, out int top, out int bottom)
        {
            PortalFoundationProfile foundation = ComputePortalFoundationProfile(profile);
            int topLeftY = foundation.TopY - AncientDeepLightPortalShared.OriginY;

            left = profile.CenterX - AositingHalfWidth - 2;
            right = profile.CenterX + AositingHalfWidth + 2;
            top = topLeftY - 3;
            bottom = foundation.BottomY + 2;
        }

        private static PortalFoundationProfile ComputePortalFoundationProfile(SacredValleyProfile profile)
        {
            int minimumTopHalfWidth = AncientDeepLightPortalShared.Width / 2 + 4;
            int desiredTopHalfWidth = AncientDeepLightPortalShared.Width / 2 + 7;
            int availableBottomHalfWidth = Math.Max(
                AncientDeepLightPortalShared.Width / 2 + 4,
                profile.PlainHalfWidth - 4);
            int topHalfWidth = Math.Min(
                desiredTopHalfWidth,
                Math.Max(minimumTopHalfWidth, availableBottomHalfWidth * 2 / 3));
            int bottomHalfWidth = Math.Min(
                availableBottomHalfWidth,
                topHalfWidth + 12);
            bottomHalfWidth = Math.Max(topHalfWidth, bottomHalfWidth);

            int height = PortalFoundationRiseTiles + 1;
            return new PortalFoundationProfile(
                profile.CenterX,
                profile.TopY - PortalFoundationRiseTiles,
                topHalfWidth,
                bottomHalfWidth,
                height);
        }

        private static void SetTile(int x, int y, ushort tileType)
        {
            if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                return;

            Tile tile = Framing.GetTileSafely(x, y);

            if (tile.HasTile && IsDungeonTile(tile.TileType))
                return;

            if (tile.HasTile && tile.TileType != tileType && IsFrameImportant(tile.TileType))
                tile.ClearTile();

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
                float expansionProgress = depth < 2 ? 0f : depth < 5 ? 0.5f : 1f;
                int halfWidth = (int)Math.Round(MathHelper.Lerp(
                    foundation.TopHalfWidth,
                    foundation.BottomHalfWidth,
                    expansionProgress));
                int left = foundation.CenterX - halfWidth;
                int right = foundation.CenterX + halfWidth;

                for (int x = left; x <= right; x++)
                {
                    bool coping = depth is 0 or 2 or 5;
                    SetTile(x, y, coping ? TileID.StoneSlab : TileID.GrayBrick);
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

            Tile tile = Framing.GetTileSafely(x, y);

            tile.ClearTile();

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
            int i = x - _context.Region.StartX;
            surfaceY = (uint)i < _context.Region.Width ? _context.MountainSurfaceTargets[i] : -1;
            return surfaceY > 0;
        }
    }
}
