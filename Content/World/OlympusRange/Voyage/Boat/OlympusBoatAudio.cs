using Luxcinder.Content.Vehicles.Boats;
using Microsoft.Xna.Framework.Audio;
using ReLogic.Content;
using ReLogic.Utilities;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusBoatAudio : ModSystem
{
    private const string Path = "Luxcinder/Assets/Sounds/OlympusDarkSea/Boat/";
    private static readonly SoundStyle Crest = new(Path + "Crest", 2)
        { MaxInstances = 2, PitchVariance = .10f };
    private static readonly SoundStyle Spray = new(Path + "Spray", 2)
        { MaxInstances = 2, PitchVariance = .12f };
    private static readonly SoundStyle Landing = new(Path + "Landing")
        { MaxInstances = 1, PitchVariance = .10f };
    private static readonly SoundStyle LiftOff = new(Path + "LiftOff")
        { MaxInstances = 1, PitchVariance = .08f };
    private static readonly SoundStyle HullFlex = new(Path + "HullFlex")
        { MaxInstances = 1, PitchVariance = .16f };

    private readonly BoatLoop _wash = new("HullWash");
    private readonly BoatLoop _wind = new("WindRush");
    private float _lastRoll;
    private uint _lastFlex;
    private uint _lastImpact;
    private bool _hasFlex;
    private bool _hasImpact;
    private bool _wasAtHelm;

    public override void Load()
    {
        // Avoid synchronous Ogg decoding on the first sailing tick or wave impact.
        _wash.Preload();
        _wind.Preload();
        foreach (string clip in new[] { "Crest1", "Crest2", "Spray1", "Spray2", "Landing", "LiftOff", "HullFlex" })
            ModContent.Request<SoundEffect>(Path + clip, AssetRequestMode.AsyncLoad);
    }

    public override void PostUpdateEverything()
    {
        Player rider = Main.LocalPlayer;
        if (!CanPlay() || !rider.active || rider.dead)
        {
            Reset();
            return;
        }

        var voyage = rider.GetModPlayer<OlympusVoyagePlayer>();
        BoatDriver boat = rider.GetModPlayer<BoatDriver>();
        bool atHelm = voyage.AtHelm && !GetInstance<OlympusVoyage>().Leaving(rider);
        float speed = atHelm ? Math.Clamp(Math.Abs(rider.velocity.X) / BoatDriver.BoostSpeed, 0f, 1f) : 0f;
        float storm = atHelm ? OlympusDarkSeaWeather.StormAt(rider.Center.X) : 0f;
        Vector2 contact = voyage.WaterWake?.HullContact ?? Vector2.Zero;
        float wet = atHelm ? (contact.X + contact.Y) * .5f : 0f;
        float air = atHelm && voyage.BoatAirborne ? 1f - wet : 0f;
        float thrust = atHelm && !voyage.BoatAirborne ? boat.Thrust : 0f;
        _wash.Update(wet * speed * (.45f + speed * .29f + thrust * .22f),
            -.17f + .28f * speed, rider.direction * (42f + speed * 44f));
        _wind.Update(speed * speed * (.16f + storm * .20f + air * .44f),
            -.18f + .26f * speed + .11f * air, rider.direction * speed * 95f);

        float twist = Math.Abs(boat.Roll - _lastRoll);
        uint tick = Main.GameUpdateCount;
        if (atHelm && _wasAtHelm && wet > .65f && speed > .35f && twist > .010f && storm > .4f &&
            (!_hasFlex || unchecked(tick - _lastFlex) >= 74) &&
            (!_hasImpact || unchecked(tick - _lastImpact) >= 23))
        {
            _lastFlex = tick;
            _hasFlex = true;
            Play(HullFlex, rider.Bottom, MathHelper.Clamp(.14f + twist * 9f, .23f, .39f), -.08f);
        }
        _lastRoll = boat.Roll;
        _wasAtHelm = atHelm;
    }

    internal static void PlayLiftOff(Player rider, float speed)
    {
        if (!CanPlay()) return;
        float strength = Math.Clamp(speed / 6.6f, 0f, 1f);
        Play(LiftOff, rider.Bottom + new Vector2(-rider.direction * 63f, 20f), .23f + strength * .39f, .05f);
    }

    internal static void PlayImpact(Vector2 position, int heading, float strength, bool breaksCrest, float drift = 0f)
    {
        if (!CanPlay()) return;
        var system = GetInstance<OlympusBoatAudio>();
        uint tick = Main.GameUpdateCount;
        bool followsBreak = system._hasImpact && unchecked(tick - system._lastImpact) < 12;
        system._lastImpact = tick;
        system._hasImpact = true;

        float weight = MathHelper.Clamp(strength, 0f, 1f);
        float pitch = MathHelper.Lerp(.07f, -.13f, weight);
        if (breaksCrest)
            Play(Crest, position, .32f + weight * .55f, pitch);
        else
            Play(Landing, position, (.23f + weight * .58f) * (followsBreak ? .66f : 1f), pitch);

        if (!breaksCrest && (weight < .64f || followsBreak)) return;
        SoundEngine.PlaySound(Spray with { Volume = .18f + weight * .49f, Pitch = pitch * .45f },
            position, sound =>
            {
                // The close strike stays put while the spray carries along the bow's travel.
                float age = unchecked(Main.GameUpdateCount - tick);
                sound.Position = position + new Vector2(heading * drift * age / (1f + age * .028f), -age * .39f);
                return CanPlay();
            });
    }

    private static bool CanPlay() => !Main.dedServ && !Main.gameMenu &&
        (OlympusDarkSea.Local || OlympusMainWorld.Active && OlympusMainlandSea.IsNearEastOcean(Main.LocalPlayer));

    private static void Play(SoundStyle style, Vector2 at, float volume, float pitch) =>
        SoundEngine.PlaySound(style with { Volume = volume, Pitch = pitch }, at, _ => CanPlay());

    public override void OnWorldUnload() => Reset();
    public override void Unload() => Reset();

    private void Reset()
    {
        _wash.Stop();
        _wind.Stop();
        _hasFlex = _hasImpact = _wasAtHelm = false;
        _lastRoll = 0f;
    }

    private sealed class BoatLoop(string asset)
    {
        private readonly SoundStyle _style = new(Path + asset, SoundType.Ambient) { IsLooped = true, MaxInstances = 1 };
        private SlotId _slot = SlotId.Invalid;
        private float _gain;
        private float _pitch;
        private float _offset;

        internal void Preload() => ModContent.Request<SoundEffect>(Path + asset, AssetRequestMode.AsyncLoad);

        internal void Update(float gain, float pitch, float offset)
        {
            _gain = MathHelper.Lerp(_gain, gain, gain > _gain ? .18f : .11f);
            _pitch = MathHelper.Lerp(_pitch, pitch, .13f);
            _offset = MathHelper.Lerp(_offset, offset, .16f);
            if (Main.ambientVolume <= 0f || (_gain < .004f && gain < .004f))
            {
                Stop();
                return;
            }
            if (!SoundEngine.TryGetActiveSound(_slot, out _))
                _slot = SoundEngine.PlaySound(_style, null, FollowCamera);
        }

        private bool FollowCamera(ActiveSound sound)
        {
            sound.Position = Main.Camera.Center + new Vector2(_offset, 0f);
            sound.Pitch = _pitch;
            sound.Volume = _gain;
            return CanPlay();
        }

        internal void Stop()
        {
            if (SoundEngine.TryGetActiveSound(_slot, out ActiveSound sound))
                sound.Stop();
            _slot = SlotId.Invalid;
            _gain = _pitch = _offset = 0f;
        }
    }
}
