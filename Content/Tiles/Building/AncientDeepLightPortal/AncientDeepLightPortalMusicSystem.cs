#nullable enable
using Luxcinder.Content.World.OlympusRange;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal sealed class AncientDeepLightPortalMusicSystem : ModSystem
{
    internal const string MusicPath = "Assets/Music/MainStory/WishAgainReunion";
    internal const float EnterRangeTiles = 180f;
    internal const float ExitRangeTiles = 200f;
    internal const int PlaybackDurationTicks = 25 * 60;
    internal const int FadeInTicks = 10 * 60;
    internal const int FadeOutTicks = 6 * 60;

    private static int _musicSlot = -1;
    private static float _volumeEnvelope;
    private static int _playbackTicksRemaining;
    private static bool _activationStateInitialized;
    private static bool _wasPortalActivated;

    internal static int MusicSlot => _musicSlot;
    internal static bool IsPlaybackWindowActive => _playbackTicksRemaining > 0;

    public override void OnModLoad()
    {
        if (!Main.dedServ)
            _musicSlot = MusicLoader.GetMusicSlot(Mod, MusicPath);
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        UpdatePlaybackWindow();

        if (_musicSlot <= 0 || _musicSlot >= Main.musicFade.Length)
            return;

        if (Main.LocalPlayer is { active: true } player &&
            LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int portalX, out _) &&
            OlympusRangeMusicSystem.IsOutsideOlympusPortalValley(player, portalX + AncientDeepLightPortalShared.OriginX))
        {
            _volumeEnvelope = 0f;
            Main.musicFade[_musicSlot] = 0f;
            return;
        }

        bool selectedByMusicEngine = Main.newMusic == _musicSlot;
        float step = selectedByMusicEngine
            ? 1f / FadeInTicks
            : 1f / FadeOutTicks;
        _volumeEnvelope = MathHelper.Clamp(
            _volumeEnvelope + (selectedByMusicEngine ? step : -step),
            0f,
            1f);

        float easedEnvelope = SmootherStep(_volumeEnvelope);
        if (Main.musicFade[_musicSlot] > easedEnvelope)
            Main.musicFade[_musicSlot] = easedEnvelope;
    }

    public override void OnWorldLoad()
        => ResetPlaybackState();

    public override void OnWorldUnload()
        => ResetPlaybackState();

    public override void OnModUnload()
    {
        _musicSlot = -1;
        ResetPlaybackState();
    }

    private static void UpdatePlaybackWindow()
    {
        bool isActivated = LuxcinderWorld.ancientDeepLightPortalActivated;
        if (!_activationStateInitialized)
        {
            _activationStateInitialized = true;
            _wasPortalActivated = isActivated;
            return;
        }

        if (_playbackTicksRemaining > 0)
            _playbackTicksRemaining--;

        if (isActivated && !_wasPortalActivated)
            _playbackTicksRemaining = PlaybackDurationTicks;

        _wasPortalActivated = isActivated;
    }

    private static void ResetPlaybackState()
    {
        _volumeEnvelope = 0f;
        _playbackTicksRemaining = 0;
        _activationStateInitialized = false;
        _wasPortalActivated = false;
    }

    private static float SmootherStep(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * value * (value * (value * 6f - 15f) + 10f);
    }
}
