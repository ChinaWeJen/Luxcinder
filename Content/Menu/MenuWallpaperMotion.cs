using System;
using System.IO;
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
    private const int FirstMapSlot = 2;
    private static readonly string[] MountainMaps =
    [
        "RiverBed", "RiverCoordinates1", "RiverCoordinates2", "RiverCoordinates3",
        "RiverWeights", "RiverStrokes", "Fissure", "Stars"
    ];
    private static readonly string[] RuinsMaps =
    [
        "FleckBackplate", "Stems", "CoralBed", "CoralBranches", "CoralMask",
        "RippleBed", "RippleStrokes", "RippleMask", "Gem"
    ];

    private readonly Mod _mod;
    private readonly RenderTarget2D[] _surfaces = new RenderTarget2D[2];
    private readonly Texture[] _savedMaps = new Texture[8];
    private readonly SamplerState[] _savedSamplers = new SamplerState[8];
    private Effect _effect;
    private bool _mountainLoaded;
    private bool _ruinsLoaded;
    private Texture2D _fleckAtlas;
    private Fleck[] _flecks;
    private float _time;

    public MenuWallpaperMotion(Mod mod) => _mod = mod;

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

        _time = (_time + MathHelper.Clamp(elapsed, 0f, 0.05f)) % Period;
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
            LoadFlecks();
        }
        else if (!_mountainLoaded)
        {
            BindMaps(MountainMaps);
            _mountainLoaded = true;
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
            DrawFlecks(batch, height / 540f, gemPulse);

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

    private void LoadFlecks()
    {
        if (_flecks != null)
            return;

        _fleckAtlas = ModContent.Request<Texture2D>("Luxcinder/" + ArtPath + "Flecks", AssetRequestMode.ImmediateLoad).Value;
        using var reader = new BinaryReader(new MemoryStream(_mod.GetFileBytes(ArtPath + "Flecks.dat")));
        int count = reader.ReadInt32();
        if (count <= 0 || count > 64 || reader.BaseStream.Length != 4 + 40 * count)
            throw new InvalidDataException("Invalid menu fleck atlas metadata.");

        // Rectangles are followed by the original brightness and seven fixed motion seeds.
        var flecks = new Fleck[count];
        for (int i = 0; i < flecks.Length; i++)
        {
            var source = new Rectangle(reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16());
            flecks[i] = new Fleck(source, reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
                reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }
        _flecks = flecks;
    }

    private void DrawFlecks(SpriteBatch batch, float pixelScale, float pulse)
    {
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        try
        {
            float groupLength = Period / MathF.Ceiling(_flecks.Length / 3f);
            for (int i = 0; i < _flecks.Length; i++)
            {
                Fleck f = _flecks[i];
                float launch = 0.91f + i / 3 * groupLength + i % 3 * 0.145f + 0.08f * f.Seed;
                float age = Wrap(_time - launch, Period);
                float life = 8f + 2.25f * f.Lift;
                if (age > life)
                    continue;

                float q = age / life;
                float s = q + 0.13f * q * (1 - q);
                float x = 478f + (f.Seed - 0.5f) * 7f + 280f * MathF.Pow(s, 1.065f)
                    + (f.Wind - 0.5f) * (6f + 46f * s) + MathF.Sin(age * 0.86f + f.Attitude * MathHelper.TwoPi) * (2f + 5f * s);
                float y = 438f + (f.Soft - 0.5f) * 10f - 410f * s
                    + MathF.Sin(age * 0.73f + f.Spin * MathHelper.TwoPi) * 3f * s;
                float turn = MathF.Cos(age * (1.6f + 0.9f * f.Spin) + f.Attitude * MathHelper.TwoPi);
                float face = MathF.Abs(turn);
                float fade = Smooth(-0.04f, 0.27f, age) * (1 - Smooth(0.87f, 1, q));
                float opacity = Math.Min(1f, fade * (0.84f + 0.18f * face) * (1 + 0.23f * pulse * (1 - q)));
                float scale = (0.70f + 0.36f * Smooth(0.12f, 0.63f, f.Energy))
                    * (0.79f + 0.34f * MathF.Sin(MathHelper.Pi * q)) * (0.86f + 0.24f * f.Size)
                    * pixelScale * (960f / 2560f);
                float rotation = -MathHelper.ToRadians(24f * turn + 16f * MathF.Sin(age * 0.57f + f.Wind * MathHelper.TwoPi));

                // The rectangle sets the apparent size. The source origin pins rotation to the fragment's center.
                var destination = new Rectangle((int)MathF.Round(x * pixelScale), (int)MathF.Round(y * pixelScale),
                    Math.Max(2, (int)MathF.Round(f.Source.Width * scale * (0.61f + 0.39f * face))),
                    Math.Max(2, (int)MathF.Round(f.Source.Height * scale)));
                var origin = new Vector2(f.Source.Width * 0.5f, f.Source.Height * 0.5f);
                batch.Draw(_fleckAtlas, destination, f.Source, Color.White * opacity, rotation, origin, SpriteEffects.None, 0f);
            }
        }
        finally
        {
            batch.End();
        }
    }

    private static float Pulse(float time, float center, float rise, float fall)
    {
        float distance = Wrap(time - center + 2f, 4f) - 2f;
        float q = distance / (distance < 0 ? rise : fall);
        return MathF.Exp(-0.5f * q * q);
    }

    private static float Wrap(float value, float period) => value - period * MathF.Floor(value / period);

    private static float Smooth(float low, float high, float value) =>
        MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((value - low) / (high - low), 0f, 1f));

    public void Dispose()
    {
        foreach (RenderTarget2D surface in _surfaces)
            surface?.Dispose();
        Array.Clear(_surfaces);
    }

    private readonly record struct Fleck(Rectangle Source, float Energy, float Seed, float Wind,
        float Lift, float Size, float Attitude, float Spin, float Soft);
}
