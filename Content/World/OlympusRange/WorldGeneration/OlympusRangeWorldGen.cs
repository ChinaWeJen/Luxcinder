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
            public OlympusMinorRuins.Site[] MinorRuins = [];
            public Dictionary<int, RiverColumn> GlacialRiver = [];

            internal bool NearMinorRuin(int x) => MinorRuins.Any(site =>
                x >= site.Floor.X - 6 && x < site.Floor.X + site.Ground.Length + 6);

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
                CentralGapHalfWidth = IslandRange ? IslandValleyHalfWidth : GetMainlandCentralGapHalfWidth(CoreWidth);
                CentralGapExtraWidth = ClampInt((int)Math.Round(CoreWidth * 0.025f), 4, 28);
                MountainEdgeBuffer = IslandRange ? IslandMountainEdgeBuffer : GetMainlandMountainEdgeBuffer(CoreWidth);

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
    }
}
