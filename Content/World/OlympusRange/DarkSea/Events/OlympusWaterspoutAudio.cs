using Microsoft.Xna.Framework.Audio;
using ReLogic.Content;
using ReLogic.Utilities;
using Terraria.Audio;
using Terraria.ModLoader;
using static Luxcinder.Content.World.OlympusRange.OlympusDarkSeaIncidents;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusWaterspoutAudio : ModSystem
{
    private const string Path = "Luxcinder/Assets/Sounds/OlympusDarkSea/";
    private const float Silence = .002f;
    private static readonly SoundStyle LargeWind = new(Path + "LargeWaterspoutWind", SoundType.Ambient)
        { IsLooped = true, MaxInstances = 1, Volume = .92f };
    private static readonly SoundStyle SmallWind = new(Path + "SmallWaterspoutWind", SoundType.Ambient)
        { IsLooped = true, MaxInstances = 1, Volume = .85f };
    private static readonly SoundStyle StormBed = new(Path + "WaterspoutStormBed", SoundType.Ambient)
        { IsLooped = true, MaxInstances = 1, Volume = .78f };

    private SlotId _wind = SlotId.Invalid;
    private SlotId _stormBed = SlotId.Invalid;
    private Incident _kind;
    private float _windGain;
    private float _bedGain;
    private float _windPitch;
    private float _bedPitch;
    private float _horizontalOffset;

    public override void Load()
    {
        ModContent.Request<SoundEffect>(LargeWind.SoundPath, AssetRequestMode.AsyncLoad);
        ModContent.Request<SoundEffect>(SmallWind.SoundPath, AssetRequestMode.AsyncLoad);
        ModContent.Request<SoundEffect>(StormBed.SoundPath, AssetRequestMode.AsyncLoad);
    }

    public override void PostUpdateEverything()
    {
        Player player = Main.LocalPlayer;
        var state = Current;
        if (!OlympusDarkSea.Local || Main.gameMenu || !player.active || player.dead || Main.ambientVolume <= 0f ||
            state.Kind is not (Incident.LargeSpout or Incident.SmallSpout))
        {
            StopAudio();
            return;
        }

        if (_kind != state.Kind)
        {
            StopAudio();
            _kind = state.Kind;
        }

        bool large = state.IsLargeSpout;
        var spout = state.SpoutPosition;
        var view = OlympusWaterspoutFog.Project(spout, player.Center.X);
        float distance = Math.Abs(spout.X - player.Center.X);
        float growth = state.SpoutGrowth;
        float breakup = state.SpoutBreakup;
        float headDepth = player.Top.Y + 6f - OlympusDarkSeaWaterDepth.SurfaceWorldY;
        float underwater = Fade(5f, large ? 245f : 155f, headDepth);

        float windRange = 1f - Fade(large ? 390f : 195f, large ? 3650f : 2380f, distance);
        float offshore = MathHelper.Lerp(1f, large ? .36f : .27f, view.Depth);
        float windForming = Fade(0f, large ? 2.8f : 1.8f, state.Seconds) * MathHelper.Lerp(.20f, 1f, growth);
        float windTarget = windRange * offshore * windForming * (1f - breakup) * (1f - underwater);
        _windGain = MathHelper.Lerp(_windGain, windTarget, .08f);
        _windPitch = -.34f * Math.Max(view.Depth * .55f, underwater);
        // Use the visual direction for stereo pan and the actual distance for the audible range.
        _horizontalOffset = Math.Clamp((view.Foot.X - player.Center.X) * .5f, -560f, 560f);

        float bedRange = 1f - Fade(large ? 1100f : 700f, large ? 5150f : 3370f, distance);
        float bedForming = Fade(0f, large ? 2.05f : 1.35f, state.Seconds) * MathHelper.Lerp(.69f, 1f, growth);
        float bedDecay = 1f - Fade(.26f, 1f, breakup);
        float bedTarget = bedRange * bedForming * bedDecay * (1f - underwater) * (large ? 1f : .69f);
        _bedGain = MathHelper.Lerp(_bedGain, bedTarget, .04f);
        _bedPitch = (large ? -.13f : .13f) - .32f * underwater;

        if (_windGain <= Silence)
            Stop(ref _wind);
        else if (!SoundEngine.TryGetActiveSound(_wind, out _))
            _wind = SoundEngine.PlaySound(large ? LargeWind : SmallWind, null, UpdateWind);

        if (_bedGain <= Silence)
            Stop(ref _stormBed);
        else if (!SoundEngine.TryGetActiveSound(_stormBed, out _))
            _stormBed = SoundEngine.PlaySound(StormBed, null, UpdateStormBed);
    }

    private bool UpdateWind(ActiveSound sound)
    {
        sound.Position = Main.Camera.Center + new Vector2(_horizontalOffset, 0f);
        sound.Volume = _windGain;
        sound.Pitch = _windPitch;
        return OlympusDarkSea.Local && !Main.gameMenu;
    }

    private bool UpdateStormBed(ActiveSound sound)
    {
        sound.Volume = _bedGain;
        sound.Pitch = _bedPitch;
        return OlympusDarkSea.Local && !Main.gameMenu;
    }

    public override void OnWorldUnload() => StopAudio();
    public override void Unload() => StopAudio();

    private void StopAudio()
    {
        Stop(ref _wind);
        Stop(ref _stormBed);
        _windGain = 0f;
        _bedGain = 0f;
        _kind = Incident.None;
    }

    private static void Stop(ref SlotId slot)
    {
        if (SoundEngine.TryGetActiveSound(slot, out var sound))
            sound.Stop();
        slot = SlotId.Invalid;
    }
}
