using Luxcinder.Content.Menu;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange
{
    internal sealed class OlympusRangeMusicSystem : ModSystem
    {
        private const string ValleyDayMusicPath = "Assets/Music/MountOlympus/Soundtrack - Large Magellanic Cloud";
        private const string ValleyNightMusicPath = "Assets/Music/MountOlympus/Soundtrack - M54";
        private const string TempleMusicPath = "Assets/Music/MountOlympus/Soundtrack - Ultramarine";
        private const string CaveMusicPath = "Assets/Music/MainStory/DeepVault";
        private const string SnowfieldDayMusicPath = "Assets/Music/MountOlympus/PinesInFallingSnow";
        private const float SnowfieldTransitionTiles = 8f;
        private const float SummitHeadroomTiles = 24f;
        private const float ValleyHeadroomTiles = 56f;
        private const float ValleyFloorToleranceTiles = 14f;

        private static int _valleyDaySlot = -1;
        private static int _valleyNightSlot = -1;
        private static int _templeSlot = -1;
        private static int _caveSlot = -1;
        private static int _snowfieldDaySlot = -1;
        private static int _snowfieldNightSlot = -1;
        private static bool _inSacredValley;
        private static bool _inSnowfield;

        internal static int GetCurrentMusicSlot()
        {
            Player player = Main.LocalPlayer;
            if (OlympusRangeCaveEcology.IsPlayerInCave(player))
                return _caveSlot;
            if (OlympusRangeSceneEffect.IsPlayerInTempleRange(player, includeApproach: false))
                return _templeSlot;
            if (_inSacredValley)
                return Main.dayTime ? _valleyDaySlot : _valleyNightSlot;
            if (_inSnowfield)
                return Main.dayTime ? _snowfieldDaySlot : _snowfieldNightSlot;

            return -1;
        }

        public override void OnModLoad()
        {
            if (Main.dedServ)
                return;

            _valleyDaySlot = MusicLoader.GetMusicSlot(Mod, ValleyDayMusicPath);
            _valleyNightSlot = MusicLoader.GetMusicSlot(Mod, ValleyNightMusicPath);
            _templeSlot = MusicLoader.GetMusicSlot(Mod, TempleMusicPath);
            _caveSlot = MusicLoader.GetMusicSlot(Mod, CaveMusicPath);
            _snowfieldDaySlot = MusicLoader.GetMusicSlot(Mod, SnowfieldDayMusicPath);
            _snowfieldNightSlot = MusicLoader.GetMusicSlot(Mod, LuxcinderModMenu.FirstMusicPath);
            On_LegacyAudioSystem.UpdateCommonTrackTowardStopping += StopMusicOutsideArea;
        }

        public override void OnModUnload()
        {
            if (!Main.dedServ)
                On_LegacyAudioSystem.UpdateCommonTrackTowardStopping -= StopMusicOutsideArea;

            _valleyDaySlot = -1;
            _valleyNightSlot = -1;
            _templeSlot = -1;
            _caveSlot = -1;
            _snowfieldDaySlot = -1;
            _snowfieldNightSlot = -1;
            OnWorldUnload();
        }

        public override void OnWorldUnload()
        {
            _inSacredValley = false;
            _inSnowfield = false;
        }

        public override void PostUpdateEverything()
        {
            bool wasInSnowfield = _inSnowfield;
            _inSacredValley = false;
            _inSnowfield = false;

            if (Main.dedServ || Main.gameMenu || Main.LocalPlayer is not { active: true, dead: false } player ||
                !OlympusRangeWorldSystem.TryGetRegion(out int left, out int right))
                return;

            float x = player.Center.X / 16f;
            if (x < left || x > right)
                return;

            float feetY = player.Bottom.Y / 16f;
            _inSacredValley = IsInSacredValley(x, feetY, right - left + 1);
            if (_inSacredValley || !OlympusRangeWorldSystem.TryGetVerticalBounds(out int peakY, out int rangeBaseY))
                return;

            float snowlineY = rangeBaseY - (rangeBaseY - peakY) * OlympusRangeWorldGen.GetSnowlineAt(x);
            float ceilingY = peakY - SummitHeadroomTiles + (wasInSnowfield ? 0f : SnowfieldTransitionTiles);
            _inSnowfield = feetY >= ceilingY && feetY <= snowlineY + (wasInSnowfield ? SnowfieldTransitionTiles : 0f);
        }

        internal static bool IsOutsideOlympusPortalValley(Player player, int portalCenterX)
        {
            if (!OlympusRangeWorldSystem.TryGetRegion(out int left, out int right) || portalCenterX < left || portalCenterX > right)
                return false;

            float x = player.Center.X / 16f;
            return x < left || x > right || !IsInSacredValley(x, player.Bottom.Y / 16f, right - left + 1);
        }

        private static bool IsInSacredValley(float x, float feetY, int rangeWidth) =>
            OlympusRangeWorldGen.TryGetSacredValleyCenter(out var valley) &&
            Math.Abs(x - valley.X) <= OlympusRangeWorldGen.GetSacredValleyHalfWidth(rangeWidth) &&
            feetY >= valley.Y - ValleyHeadroomTiles && feetY <= valley.Y + ValleyFloorToleranceTiles;

        private void StopMusicOutsideArea(On_LegacyAudioSystem.orig_UpdateCommonTrackTowardStopping orig,
            LegacyAudioSystem audio, int track, float volume, ref float fade, bool nextTrackAudible)
        {
            if ((!_inSacredValley && (track == _valleyDaySlot || track == _valleyNightSlot)) ||
                (!Main.gameMenu && !_inSnowfield && (track == _snowfieldDaySlot || track == _snowfieldNightSlot)) ||
                (track == _templeSlot && !OlympusRangeSceneEffect.IsPlayerInTempleRange(Main.LocalPlayer, includeApproach: false)))
                fade = 0f;

            orig(audio, track, volume, ref fade, nextTrackAudible);
        }
    }
}
