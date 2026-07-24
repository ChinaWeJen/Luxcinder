#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal sealed class AncientDeepLightPortalMusicSystem : ModSystem
{
    internal const string MusicPath = "Assets/Music/MainStory/WishAgainReunion";
    internal const float EnterRangeTiles = 180f;
    internal const float ExitRangeTiles = 200f;
    internal const int FadeInTicks = 10 * 60;
    internal const int FadeOutTicks = 6 * 60;

    private static int _musicSlot = -1;
    private static float _volumeEnvelope;

    internal static int MusicSlot => _musicSlot;

    public override void OnModLoad()
    {
        if (!Main.dedServ)
            _musicSlot = MusicLoader.GetMusicSlot(Mod, MusicPath);
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu || _musicSlot <= 0 || _musicSlot >= Main.musicFade.Length)
            return;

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
        => _volumeEnvelope = 0f;

    public override void OnWorldUnload()
        => _volumeEnvelope = 0f;

    public override void OnModUnload()
    {
        _musicSlot = -1;
        _volumeEnvelope = 0f;
    }

    private static float SmootherStep(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * value * (value * (value * 6f - 15f) + 10f);
    }
}
