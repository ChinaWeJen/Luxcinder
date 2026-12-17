using Microsoft.Xna.Framework;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusCrossingAmbience : ModSystem
{
    private const string Path = "Luxcinder/Assets/Sounds/OlympusCrossing/";
    private const int PassDurationSeconds = 26;
    private const float PassCenterSeconds = 13f;
    private const float PassSpeed = 76f;
    private const float PassParallax = .24f;
    private const float PassDepth = 245f;
    private const float PassTriggerDepth = 275f;
    private const float LoopSilence = .002f;
    private static readonly SoundStyle Current = new(Path + "OceanImmersion", SoundType.Ambient)
        { IsLooped = true, MaxInstances = 1, Volume = .5f };
    private static readonly SoundStyle Strain = new(Path + "Strain", SoundType.Ambient)
        { PitchVariance = .26f, MaxInstances = 1, Volume = .56f };
    private static readonly SoundStyle Below = new(Path + "Below", SoundType.Ambient)
        { MaxInstances = 1, Volume = .53f };

    private SlotId _current = SlotId.Invalid;
    private SlotId _strain = SlotId.Invalid;
    private SlotId _below = SlotId.Invalid;
    private float _currentGain;
    private float _immersion;
    private float _belowGain;
    private int _strainDelay = 240;
    private int _passDelay = 120;
    private int _passTicks;
    private int _side;
    private int _strainOffset;
    private float _passOriginX;
    internal bool DeepMusic { get; private set; }
    internal float PassSeconds => _passTicks / 60f;
    internal int Side => _side;

    internal static float PassDepthFade(float depth) =>
        MathHelper.SmoothStep(0f, 1f, (depth - PassDepth) / 60f);

    internal float PassOffset(float viewerX) =>
        (_passOriginX - viewerX) * PassParallax + _side * (PassCenterSeconds - PassSeconds) * PassSpeed;

    internal float PassVisibility(float depth)
    {
        float seconds = PassSeconds;
        float entry = MathHelper.SmoothStep(0f, 1f, (seconds - 3f) / 8f);
        float exit = MathHelper.SmoothStep(1f, 0f, (seconds - 16f) / (PassDurationSeconds - 16f));
        return entry * exit * PassDepthFade(depth);
    }

    public override void PostUpdateEverything()
    {
        if (!OlympusCrossing.Active || Main.gameMenu || !Main.LocalPlayer.active || Main.LocalPlayer.dead)
        {
            if (_currentGain > 0f || _immersion > 0f || DeepMusic)
                Reset();
            return;
        }

        Player player = Main.LocalPlayer;
        bool inSea = OlympusCrossingHazards.InSea(player);
        float depth = inSea ? player.Center.Y / 16f - OlympusCrossing.WaterY : 0f;
        UpdateOceanLoop(player, inSea);

        DeepMusic = depth > (DeepMusic ? 76f : 96f);
        float target = MathHelper.SmoothStep(0f, 1f, (depth - 5f) / 115f);
        if (target == 0f && _immersion == 0f)
            return;

        _immersion += Math.Clamp(target - _immersion, -.025f, .016f);
        if (_immersion <= 0f)
        {
            ResetDeepEvents();
            return;
        }
        _belowGain = _immersion * PassDepthFade(depth);

        if (depth > 85f && --_strainDelay <= 0)
        {
            _strainDelay = Main.rand.Next(11, 26) * 60;
            if (_passTicks == 0)
            {
                _strainOffset = Main.rand.Next(-600, 601);
                _strain = SoundEngine.PlaySound(Strain, player.Center);
            }
        }

        // Keep the call and silhouette on the same path as the camera moves.
        if (_passTicks > 0)
        {
            if (++_passTicks >= PassDurationSeconds * 60)
                _passTicks = 0;
        }
        else if (depth >= PassTriggerDepth && --_passDelay <= 0)
        {
            _side = Main.rand.NextBool() ? 1 : -1;
            _passOriginX = player.Center.X;
            _passTicks = 1;
            _passDelay = Main.rand.Next(36, 74) * 60;
            _below = SoundEngine.PlaySound(Below, BelowPosition(player), UpdateBelow);
        }

        if (SoundEngine.TryGetActiveSound(_strain, out var strain))
        {
            strain.Volume = _immersion;
            strain.Position = player.Center + new Vector2(_strainOffset, 150f);
        }
        if (SoundEngine.TryGetActiveSound(_below, out var below))
            below.Position = BelowPosition(player);
    }

    private bool UpdateBelow(ActiveSound sound)
    {
        sound.Volume = _belowGain;
        return _passTicks > 0;
    }

    private Vector2 BelowPosition(Player player) =>
        player.Center + new Vector2(PassOffset(player.Center.X), 240f);

    public override void OnWorldUnload() => Reset();
    public override void Unload() => Reset();

    private void UpdateOceanLoop(Player player, bool inSea)
    {
        float headDepth = (player.Top.Y + 6f - OlympusCrossingWaterDepth.SurfaceWorldY) / 16f;
        float surfaceFade = MathHelper.SmoothStep(0f, 1f, (headDepth - .5f) / 5.5f);
        float depthGain = MathHelper.SmoothStep(.24f, 1f, (headDepth - 6f) / 84f);
        float gain = surfaceFade * depthGain;
        float target = inSea ? gain : 0f;
        float smoothedGain = _currentGain + Math.Clamp(target - _currentGain, -.07f, .025f);
        _currentGain = Math.Min(smoothedGain, gain);

        if (_currentGain <= LoopSilence || Main.ambientVolume <= 0f)
        {
            Stop(ref _current);
            return;
        }

        if (!SoundEngine.TryGetActiveSound(_current, out _))
            _current = SoundEngine.PlaySound(Current, null, UpdateCurrent);
    }

    private bool UpdateCurrent(ActiveSound sound)
    {
        sound.Volume = _currentGain;
        return _currentGain > LoopSilence && OlympusCrossing.Active && !Main.gameMenu;
    }

    private void Reset()
    {
        Stop(ref _current);
        _currentGain = 0f;
        ResetDeepEvents();
    }

    private void ResetDeepEvents()
    {
        Stop(ref _below);
        Stop(ref _strain);
        _immersion = 0f;
        _belowGain = 0f;
        _strainDelay = 240;
        _passDelay = 120;
        _passTicks = 0;
        DeepMusic = false;
    }

    private static void Stop(ref SlotId slot)
    {
        if (SoundEngine.TryGetActiveSound(slot, out var sound))
            sound.Stop();
        slot = SlotId.Invalid;
    }
}
