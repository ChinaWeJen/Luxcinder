using System;
using System.Collections.Generic;
using Luxcinder;
using Luxcinder.Configs;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.Utilities;
using Terraria.WorldBuilding;
namespace Luxcinder.Content.World.OlympusRange
{
    public static partial class OlympusRangeWorldGen
    {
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
    }
}
