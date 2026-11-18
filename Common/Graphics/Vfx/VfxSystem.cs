using Luxcinder.Configs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using System.Diagnostics;
using System.Linq;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;

namespace Luxcinder.Common.Graphics.Vfx;

public sealed class VfxSystem : ModSystem
{
    internal static VfxSystem Instance { get; private set; }
    internal static VfxSettings Settings => PreviewOverride ?? (Instance == null ? VfxSettings.Default : LuxcinderVfxConfig.Read());
    internal static VfxSettings? PreviewOverride { get; set; }
    internal string Statistics => $"{Pool.Count} active, {(_renderer?.VisibleCount ?? 0)+(_foreground?.VisibleCount ?? 0)} visible, tiles {_renderer?.SurfaceSize}, foreground {_foreground?.SurfaceSize}, mask {_mask?.SurfaceSize}, budget {Settings.Budget}, resolution {_renderer?.ResolutionScale:P0}, CPU p95 {CpuP95:F3} ms ({_sampleCount} samples), skip {_renderer?.SkipReason ?? _foreground?.SkipReason ?? "none"}";
    internal VfxPool Pool { get; } = new();
    private VfxRenderer _renderer;
    private VfxRenderer _foreground, _mask;
    private Asset<Effect> _effect;
    private Asset<Effect> _postEffect;
    private const string RefractionKey = "Luxcinder:VfxLibraryRefraction";
    private bool _filterRegistered;
    private bool _reportedRenderFailure;
    private readonly double[] _cpuSamples = new double[240];
    private int _sampleCount, _sampleIndex;
    private double _prepareMs;
    private double CpuP95 => _sampleCount == 0 ? 0 : _cpuSamples.Take(_sampleCount).OrderBy(x => x).ElementAt((int)((_sampleCount - 1) * 0.95));
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;
    public override void Load()
    {
        Instance = this;
        _renderer = new VfxRenderer();
        _foreground = new VfxRenderer(); _mask = new VfxRenderer();
        Main.OnPreDraw += Prepare;
        On_Main.DrawDust += DrawForeground;
    }
    public override void PostSetupContent()
    {
        Filters.Scene[RefractionKey] = new Filter(new LibraryRefractionData(),EffectPriority.High);
        _filterRegistered = true;
    }
    public override void PostUpdateEverything()
    {
        if (!Main.gameMenu && !Main.gamePaused) Pool.Update(Settings.Budget);
        bool refract = false;
        if (!Main.gameMenu && Settings.Refraction && Settings.Distortion > 0 && Settings.Intensity > 0)
            foreach (ref readonly VfxInstance raw in Pool.Items)
            { VfxInstance item=raw.Sample(); if (item.Opacity>0 && item.Options.Intensity>0 && item.Options.Scale>0 && item.Options.ScreenDistortion>0) { refract=true; break; } }
        if (_filterRegistered)
        {
            if (refract)
            {
                if (!Filters.Scene[RefractionKey].IsActive()) Filters.Scene.Activate(RefractionKey,Main.LocalPlayer.Center);
                Filters.Scene[RefractionKey].GetShader().UseIntensity(Settings.Distortion*Settings.FlashGain);
            }
            else if (Filters.Scene[RefractionKey].IsActive())
            {
                Filters.Scene[RefractionKey].GetShader().UseIntensity(0);
                Filters.Scene.Deactivate(RefractionKey);
            }
        }
    }
    private void Prepare(GameTime time)
    {
        if (Main.gameMenu || Main.instance?.GraphicsDevice == null) return;
        long start = Stopwatch.GetTimestamp();
        try
        {
            if (Pool.Count > 0) _effect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/LuxVfxProcedural", AssetRequestMode.ImmediateLoad);
            if (Pool.Count > 0 && Settings.Bloom > 0 && Settings.Quality != VfxQuality.Low)
                _postEffect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/LuxVfxComposite",AssetRequestMode.ImmediateLoad);
            _renderer.Prepare(Main.instance.GraphicsDevice, Main.spriteBatch, TextureAssets.MagicPixel.Value,
                _effect?.Value, Frame(), Pool, Settings,VfxLayer.AfterTiles,_postEffect?.Value);
            _foreground.Prepare(Main.instance.GraphicsDevice, Main.spriteBatch, TextureAssets.MagicPixel.Value,
                _effect?.Value, Frame(), Pool, Settings,VfxLayer.OverWorld,_postEffect?.Value);
            _mask.Prepare(Main.instance.GraphicsDevice, Main.spriteBatch, TextureAssets.MagicPixel.Value,
                _effect?.Value, Frame(), Pool, Settings with { Quality = VfxQuality.Low, Bloom = 0,
                    Intensity = Settings.Refraction && Settings.Distortion > 0 ? Settings.Intensity : 0 }, distortionMask:true);
        }
        catch (System.Exception ex)
        {
            ReportFailure("prepare", ex);
        }
        finally { _prepareMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds; }
    }
    private void DrawForeground(On_Main.orig_DrawDust orig,Main self)
    {
        orig(self);
        // DrawDust closes its own batch, after players and before scene filters/UI, including when the HUD is hidden.
        if (Main.gameMenu || _foreground?.SurfaceTexture == null) return;
        long start=Stopwatch.GetTimestamp();
        try { _foreground.Draw(Main.instance.GraphicsDevice,Main.spriteBatch,Frame(),TargetPadding(Main.instance.GraphicsDevice)); }
        catch (System.Exception ex) { ReportFailure("compose foreground",ex); }
        finally { if (_sampleCount>0) _cpuSamples[(_sampleIndex+_cpuSamples.Length-1)%_cpuSamples.Length] += Stopwatch.GetElapsedTime(start).TotalMilliseconds; }
    }
    private sealed class LibraryRefractionData : ScreenShaderData
    {
        internal LibraryRefractionData() : base(ModContent.Request<Effect>("Luxcinder/Assets/Shaders/LuxVfxRefraction"),"VfxRefractionPass") { }
        public override void Apply()
        {
            Texture2D mask = Instance?._mask?.SurfaceTexture;
            // ScreenShaderData auxiliary image zero maps to device texture slot one.
            UseImage(mask ?? TextureAssets.MagicPixel.Value,0,SamplerState.LinearClamp);
            Shader.Parameters["uMaskTransform"].SetValue(mask != null ? Instance._mask.MaskTransform(Frame()) : Matrix.Identity);
            Shader.Parameters["uScreenSize"].SetValue(new Vector2(Main.screenWidth,Main.screenHeight));
            Shader.Parameters["uMaskTexel"].SetValue(mask != null ? new Vector2(1f/mask.Width,1f/mask.Height) : Vector2.One);
            if (mask == null) UseIntensity(0);
            base.Apply();
        }
    }
    public override void PostDrawTiles()
    {
        if (Main.gameMenu || Main.instance?.GraphicsDevice == null) return;
        GraphicsDevice device = Main.instance.GraphicsDevice;
        Vector2 padding = TargetPadding(device);
        long start = Stopwatch.GetTimestamp();
        try { _renderer.Draw(device, Main.spriteBatch, Frame(), padding); }
        catch (System.Exception ex) { ReportFailure("compose", ex); }
        finally
        {
            if (Pool.Count > 0)
            {
                _cpuSamples[_sampleIndex] = _prepareMs + Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                _sampleIndex = (_sampleIndex + 1) % _cpuSamples.Length;
                _sampleCount = System.Math.Min(_sampleCount + 1, _cpuSamples.Length);
            }
        }
    }
    private static Vector2 TargetPadding(GraphicsDevice device)
    {
        Vector2 padding=Vector2.Zero;
        if (!Main.drawToScreen && Main.offScreenRange > 0)
        {
            if (System.Math.Abs(device.Viewport.Width - Main.screenWidth - Main.offScreenRange * 2) <= 2) padding.X = Main.offScreenRange;
            if (System.Math.Abs(device.Viewport.Height - Main.screenHeight - Main.offScreenRange * 2) <= 2) padding.Y = Main.offScreenRange;
        }
        return padding;
    }
    private void ReportFailure(string stage, System.Exception ex)
    {
        if (!_reportedRenderFailure) Mod.Logger.Error($"[LuxVfx] Could not {stage} local effects.", ex);
        _reportedRenderFailure = true;
    }
    private static VfxFrame Frame() => new(Main.screenPosition, Main.GameViewMatrix.TransformationMatrix,
        new Vector2(Main.screenWidth, Main.screenHeight), Main.GameViewMatrix.Zoom.X, Main.GlobalTimeWrappedHourly);
    public override void OnWorldUnload() => Reset();
    public override void ClearWorld() => Reset();
    private void Reset()
    {
        Pool.Clear(); PreviewOverride = null; _reportedRenderFailure = false;
        _sampleCount = 0; _sampleIndex = 0;
        VfxRenderer old = _renderer; _renderer = new VfxRenderer();
        VfxRenderer oldFront = _foreground, oldMask = _mask;
        _foreground = new VfxRenderer(); _mask = new VfxRenderer();
        if (_filterRegistered) { Filters.Scene[RefractionKey].GetShader().UseIntensity(0); Filters.Scene.Deactivate(RefractionKey); }
        Main.QueueMainThreadAction(() => { old?.Dispose(); oldFront?.Dispose(); oldMask?.Dispose(); });
    }
    public override void Unload()
    {
        Main.OnPreDraw -= Prepare;
        On_Main.DrawDust -= DrawForeground;
        Pool.Clear();
        VfxRenderer old = _renderer; _renderer = null;
        VfxRenderer oldFront = _foreground, oldMask = _mask;
        _foreground = _mask = null;
        if (_filterRegistered) { Filters.Scene.Deactivate(RefractionKey); Filters.Scene[RefractionKey].GetShader().UseIntensity(0); }
        _filterRegistered = false;
        Main.QueueMainThreadAction(() => { old?.Dispose(); oldFront?.Dispose(); oldMask?.Dispose(); });
        Instance = null;
        PreviewOverride = null;
        _effect = null;
        _postEffect = null;
    }
}
