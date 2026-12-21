using Microsoft.Xna.Framework.Audio;
using ReLogic.Content;
using ReLogic.Utilities;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaRainAudio : ModSystem
{
    private readonly RainLoop _surface = new("RainSurface");
    private readonly RainLoop _gale = new("RainGale");
    private readonly RainLoop _submerged = new("RainSubmerged");

    public override void Load()
    {
        _surface.Preload();
        _gale.Preload();
        _submerged.Preload();
    }

    public override void PostUpdateEverything()
    {
        if (!OlympusDarkSea.Local || Main.gameMenu || !Main.LocalPlayer.active)
        {
            StopRain();
            return;
        }

        Player player = Main.LocalPlayer;
        float x = player.Center.X;
        float storm = OlympusDarkSeaWeather.StormAt(x);
        var weather = player.GetModPlayer<OlympusDarkSeaWeather>().GetRainEvent();
        float downpour = OlympusDarkSeaWeather.DownpourAt(x, weather.Gust);

        float depth = OlympusDarkSeaHazards.InSea(player) ? (player.Top.Y + 6f) / 16f - OlympusDarkSea.WaterY : 0f;
        float immersion = MathHelper.SmoothStep(0f, 1f, depth / 1.25f);
        float aboveWater = 1f - immersion;
        float gale = MathHelper.SmoothStep(0f, 1f, (storm - .32f) / .68f);
        float throughWater = MathHelper.SmoothStep(.55f, 0f, depth / 42f);

        _surface.Update(MathF.Pow(storm, .8f) * (.62f + .1f * downpour) * aboveWater);
        _gale.Update(gale * (.64f + .34f * downpour) * aboveWater);
        _submerged.Update(storm * (.7f + .3f * downpour) * immersion * throughWater);
    }

    public override void OnWorldUnload() => StopRain();
    public override void Unload() => StopRain();

    private void StopRain()
    {
        _surface.Stop();
        _gale.Stop();
        _submerged.Stop();
    }

    private sealed class RainLoop(string asset)
    {
        private const float Silence = .002f;
        private readonly SoundStyle _style = new("Luxcinder/Assets/Sounds/OlympusDarkSea/" + asset, SoundType.Ambient)
        {
            IsLooped = true,
            MaxInstances = 1,
            Volume = 1f,
        };

        private SlotId _slot = SlotId.Invalid;
        private float _gain;

        internal void Preload() => ModContent.Request<SoundEffect>(_style.SoundPath, AssetRequestMode.AsyncLoad);

        internal void Update(float target)
        {
            _gain = MathHelper.Lerp(_gain, target, .085f);
            if (target <= Silence && _gain <= Silence)
            {
                Stop();
                return;
            }

            if (_gain > Silence && Main.ambientVolume > 0f && !SoundEngine.TryGetActiveSound(_slot, out _))
                _slot = SoundEngine.PlaySound(_style, null, ApplyGain);
        }

        private bool ApplyGain(ActiveSound sound)
        {
            sound.Volume = _gain;
            return OlympusDarkSea.Local && !Main.gameMenu;
        }

        internal void Stop()
        {
            if (SoundEngine.TryGetActiveSound(_slot, out var sound))
                sound.Stop();
            _slot = SlotId.Invalid;
            _gain = 0f;
        }
    }
}
