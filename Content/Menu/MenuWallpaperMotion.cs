using System;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.ModLoader;

namespace Luxcinder.Content.Menu;

internal sealed class MenuWallpaperMotion : IDisposable
{
    private const string ArtPath = "Content/Menu/WallpaperMotion/";
    private const float Period = 16f;
    private const float MountainMistPeriod = 72f;
    private const int FirstMapSlot = 2;
    private const int LastMapSlot = 11;
    private static readonly string[] MountainMaps =
    [
        "RiverBed", "RiverCoordinates1", "RiverCoordinates2", "RiverCoordinates3",
        "RiverWeights", "RiverStrokes", "Fissure", "MountainStarMotion", "MountainLayerMask", "MountainLightMotion"
    ];
    private static readonly string[] RuinsMaps =
    [
        "FleckBackplate", "Stems", "CoralBed", "CoralBranches", "CoralMask",
        "RippleBed", "RippleStrokes", "RippleMask", "Gem"
    ];

    private readonly RenderTarget2D[] _surfaces = new RenderTarget2D[2];
    private readonly Texture[] _savedMaps = new Texture[LastMapSlot - FirstMapSlot + 1];
    private readonly SamplerState[] _savedSamplers = new SamplerState[LastMapSlot - FirstMapSlot + 1];
    private Effect _effect;
    private bool _mountainLoaded;
    private bool _ruinsLoaded;
    private Texture2D _rainAtlas;
    private readonly MenuLakeRain _rain = new(Period);
    private float _time;
    private float _mountainMistTime;

    public (Texture2D Current, Texture2D Incoming) Prepare(SpriteBatch batch, int currentIndex,
        Texture2D current, int incomingIndex, Texture2D incoming, float elapsed, bool hasIncoming)
    {
        GraphicsDevice device = batch.GraphicsDevice;
        Viewport viewport = device.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0)
            return (current, incoming);

        // Switching away from a bound discard target would erase the caller's frame.
        foreach (RenderTargetBinding binding in device.GetRenderTargets())
            if (binding.RenderTarget is RenderTarget2D target && target.RenderTargetUsage == RenderTargetUsage.DiscardContents)
                return (current, incoming);

        float step = MathHelper.Clamp(elapsed, 0f, 0.05f);
        _time = (_time + step) % Period;
        _mountainMistTime = (_mountainMistTime + step) % MountainMistPeriod;
        int desiredHeight = Math.Max(viewport.Height, (int)Math.Ceiling(viewport.Width * 9d / 16d));
        int height = desiredHeight <= 540 ? 540 : desiredHeight <= 720 ? 720 : desiredHeight <= 1080 ? 1080 : 1440;

        using var state = new VfxDeviceState(device, targets: true);
        try
        {
            for (int i = 0; i < _savedMaps.Length; i++)
            {
                _savedMaps[i] = device.Textures[i + FirstMapSlot];
                _savedSamplers[i] = device.SamplerStates[i + FirstMapSlot];
            }

            _effect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/MenuWallpaperMotion", AssetRequestMode.ImmediateLoad).Value;
            Texture2D composed = Compose(batch, currentIndex, current, height);
            Texture2D next = !hasIncoming || incomingIndex == currentIndex
                ? composed
                : Compose(batch, incomingIndex, incoming, height);
            return (composed, next);
        }
        finally
        {
            for (int i = 0; i < _savedMaps.Length; i++)
            {
                Texture saved = _savedMaps[i];
                device.Textures[i + FirstMapSlot] = saved?.IsDisposed == false ? saved : null;
                device.SamplerStates[i + FirstMapSlot] = _savedSamplers[i];
                _savedMaps[i] = null;
            }
        }
    }

    private Texture2D Compose(SpriteBatch batch, int index, Texture2D background, int height)
    {
        GraphicsDevice device = batch.GraphicsDevice;
        // Either texture may have been sampled by the glass pass on the previous frame.
        device.Textures[0] = null;
        device.Textures[1] = null;
        RenderTarget2D target = _surfaces[index];
        if (target == null || target.IsDisposed || target.Height != height || target.GraphicsDevice != device)
        {
            target?.Dispose();
            target = new RenderTarget2D(device, height * 16 / 9, height, false, SurfaceFormat.Color,
                DepthFormat.None, 0, RenderTargetUsage.DiscardContents);
            _surfaces[index] = target;
        }

        bool ruins = index == 1;
        _effect.CurrentTechnique = _effect.Techniques[ruins ? "Ruins" : "Mountain"];
        _effect.Parameters["uTime"].SetValue(_time);
        float gemPulse = 0f;
        if (ruins)
        {
            if (!_ruinsLoaded)
            {
                BindMaps(RuinsMaps);
                _ruinsLoaded = true;
            }
            gemPulse = Pulse(_time, 0.96f, 0.39f, 0.93f);
            _effect.Parameters["uPulse"].SetValue(new Vector2(gemPulse, Pulse(_time, 1.1f, 0.40f, 1.11f)));
            _rainAtlas ??= ModContent.Request<Texture2D>("Luxcinder/" + ArtPath + "LakeRain",
                AssetRequestMode.ImmediateLoad).Value;
        }
        else
        {
            if (!_mountainLoaded)
            {
                BindMaps(MountainMaps);
                _effect.Parameters["uMountainMistNoise"].SetValue(ModContent.Request<Texture2D>(
                    "Luxcinder/Assets/Textures/SoftNoise", AssetRequestMode.ImmediateLoad).Value);
                _mountainLoaded = true;
            }
            _effect.Parameters["uMountainMistPhase"].SetValue(_mountainMistTime / MountainMistPeriod);
        }

        device.SetRenderTarget(target);
        batch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, _effect);
        try
        {
            batch.Draw(background, new Rectangle(0, 0, target.Width, target.Height), Color.White);
        }
        finally
        {
            batch.End();
        }

        if (ruins)
            _rain.Draw(batch, _rainAtlas, _time, height / 540f);

        return target;
    }

    private void BindMaps(string[] names)
    {
        foreach (string name in names)
        {
            Texture2D texture = ModContent.Request<Texture2D>("Luxcinder/" + ArtPath + name, AssetRequestMode.ImmediateLoad).Value;
            _effect.Parameters["u" + name].SetValue(texture);
        }
    }

    private static float Pulse(float time, float center, float rise, float fall)
    {
        float distance = Wrap(time - center + 2f, 4f) - 2f;
        float q = distance / (distance < 0 ? rise : fall);
        return MathF.Exp(-0.5f * q * q);
    }

    private static float Wrap(float value, float period) => value - period * MathF.Floor(value / period);

    public void Dispose()
    {
        foreach (RenderTarget2D surface in _surfaces)
            surface?.Dispose();
        Array.Clear(_surfaces);
    }
}
