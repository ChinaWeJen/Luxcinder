using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange
{
    internal sealed class OlympusRangeMusicSystem : ModSystem
    {
        private const string DayMusicPath = "Assets/Music/MountOlympus/Soundtrack - Large Magellanic Cloud";
        private const string NightMusicPath = "Assets/Music/MountOlympus/Soundtrack - M54";
        private const string TempleMusicPath = "Assets/Music/MountOlympus/Soundtrack - Ultramarine";
        private const string CaveMusicPath = "Assets/Music/MainStory/DeepVault";
        private const float SummitHeightThreshold = 0.60f;

        private static int _daySlot = -1;
        private static int _nightSlot = -1;
        private static int _templeSlot = -1;
        private static int _caveSlot = -1;

        internal static int GetCurrentMusicSlot()
        {
            if (OlympusRangeCaveEcology.IsPlayerInCave(Main.LocalPlayer))
                return _caveSlot;
            if (IsPlayerInSummitRange())
                return _templeSlot;
            return Main.dayTime ? _daySlot : _nightSlot;
        }

        public override void OnModLoad()
        {
            if (Main.dedServ)
                return;

            _daySlot = MusicLoader.GetMusicSlot(Mod, DayMusicPath);
            _nightSlot = MusicLoader.GetMusicSlot(Mod, NightMusicPath);
            _templeSlot = MusicLoader.GetMusicSlot(Mod, TempleMusicPath);
            _caveSlot = MusicLoader.GetMusicSlot(Mod, CaveMusicPath);
        }

        public override void OnModUnload()
        {
            _daySlot = -1;
            _nightSlot = -1;
            _templeSlot = -1;
            _caveSlot = -1;
        }

        private static bool IsPlayerInSummitRange()
        {
            Player player = Main.LocalPlayer;
            if (player == null)
                return false;

            if (!OlympusRangeWorldSystem.TryGetVerticalBounds(out int peakY, out int rangeBaseY))
                return false;

            int leftBound;
            int rightBound;
            if (OlympusRangeWorldSystem.TryGetPeakSpan(out int peakLeft, out int peakRight))
            {
                leftBound = peakLeft;
                rightBound = peakRight;
            }
            else if (OlympusRangeWorldSystem.TryGetRegion(out int regionLeft, out int regionRight))
            {
                leftBound = regionLeft;
                rightBound = regionRight;
            }
            else
            {
                return false;
            }

            float playerX = player.Center.X / 16f;
            float playerY = player.Center.Y / 16f;
            if (playerX < leftBound || playerX > rightBound)
                return false;

            float height = Math.Max(1f, rangeBaseY - peakY);
            float heightT = (rangeBaseY - playerY) / height;
            heightT = MathHelper.Clamp(heightT, 0f, 1f);
            return heightT >= SummitHeightThreshold;
        }
    }
}
