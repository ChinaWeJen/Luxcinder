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
        private const float FadeInSpeed = 0.04f;
        private const float FadeOutSpeed = 0.024f;
        private const float SummitHeightThreshold = 0.60f;

        private static int _daySlot = -1;
        private static int _nightSlot = -1;
        private static int _templeSlot = -1;
        private static float _dayBlend;
        private static float _nightBlend;
        private static float _templeBlend;

        internal static int GetCurrentMusicSlot()
        {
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
            _dayBlend = 0f;
            _nightBlend = 0f;
            _templeBlend = 0f;
        }

        public override void OnModUnload()
        {
            _daySlot = -1;
            _nightSlot = -1;
            _templeSlot = -1;
            _dayBlend = 0f;
            _nightBlend = 0f;
            _templeBlend = 0f;
        }

        public override void PostUpdateEverything()
        {
            if (Main.dedServ || Main.gameMenu)
                return;
            if (_daySlot < 0 && _nightSlot < 0 && _templeSlot < 0)
                return;

            bool isDay = Main.dayTime;
            bool summitRange = IsPlayerInSummitRange();
            float regionBlend = MathHelper.Clamp(OlympusRangeSceneEffect.BackgroundBlend, 0f, 1f);

            float targetTemple = summitRange ? 1f : 0f;
            float targetDay = (!summitRange && isDay) ? regionBlend : 0f;
            float targetNight = (!summitRange && !isDay) ? regionBlend : 0f;

            UpdateSlotFade(_daySlot, ref _dayBlend, targetDay);
            UpdateSlotFade(_nightSlot, ref _nightBlend, targetNight);
            UpdateSlotFade(_templeSlot, ref _templeBlend, targetTemple);
        }

        private static void UpdateSlotFade(int slot, ref float blend, float target)
        {
            if (slot < 0 || slot >= Main.musicFade.Length)
                return;

            float speed = target >= blend ? FadeInSpeed : FadeOutSpeed;
            blend = MathHelper.Lerp(blend, target, speed);
            if (Math.Abs(blend - target) < 0.001f)
                blend = target;

            if (Main.curMusic == slot || Main.newMusic == slot)
            {
                float current = Main.musicFade[slot];
                Main.musicFade[slot] = MathHelper.Clamp(MathHelper.Lerp(current, blend, 0.30f), 0f, 1f);
            }
        }

        private static bool IsPlayerInSummitRange()
        {
            Player player = Main.LocalPlayer;
            if (player == null)
                return false;

            if (!OlympusRangeWorldSystem.TryGetVerticalBounds(out int peakY, out int pitMouthTopY))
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

            float height = Math.Max(1f, pitMouthTopY - peakY);
            float heightT = (pitMouthTopY - playerY) / height;
            heightT = MathHelper.Clamp(heightT, 0f, 1f);
            return heightT >= SummitHeightThreshold;
        }
    }
}
