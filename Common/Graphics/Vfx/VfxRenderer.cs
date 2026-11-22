using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics.Vfx;

internal readonly record struct VfxFrame(Vector2 Camera, Matrix View, Vector2 Size, float Zoom, float Time);

/// <summary>Prepares a reusable surface before world drawing; composites after tiles without changing their target.</summary>
internal sealed class VfxRenderer : IDisposable
{
    private Effect _boundEffect;
    private ProceduralVfxMaterial _material;
    private RenderTarget2D _surface;
    private bool _prepared;
    private Vector2 _camera, _screenSize;
    private Matrix _view;
    private float _resolution;
    private int _recoveryFrames;
    private VfxQuality? _quality;
    private readonly VfxPostProcessor _post = new();
    private VfxSettings _settings;
    internal int VisibleCount { get; private set; }
    internal int SurfaceAllocations { get; private set; }
    internal Point SurfaceSize => _surface == null ? Point.Zero : new Point(_surface.Width, _surface.Height);
    internal float ResolutionScale => _resolution;
    internal string SkipReason { get; private set; }
    internal Texture2D SurfaceTexture => _prepared && _surface?.IsDisposed == false ? _surface : null;
    internal int AuxiliaryAllocations => _post.Allocations;
    internal Matrix MaskTransform(VfxFrame current) => Matrix.Invert(current.View)
        * Matrix.CreateTranslation(new Vector3(current.Camera-_camera,0)) * _view
        * Matrix.CreateScale(1f/_screenSize.X,1f/_screenSize.Y,1);

    internal void Prepare(GraphicsDevice device, SpriteBatch batch, Texture2D pixel, Effect effect,
        VfxFrame frame, VfxPool pool, VfxSettings settings, VfxLayer layer = VfxLayer.AfterTiles,
        Effect postEffect = null, bool distortionMask = false)
    {
        _prepared = false; VisibleCount = 0; SkipReason = null;
        if (pool.Count == 0 || settings.Intensity <= 0f || frame.Size.X < 1 || frame.Size.Y < 1
            || effect == null || effect.IsDisposed) return;
        if (!ValidFrame(frame)) { SkipReason = "invalid camera"; return; }
        // Rebinding a discard target destroys the caller's pixels. Never attempt to restore it.
        foreach (RenderTargetBinding target in device.GetRenderTargets())
            if (target.RenderTarget is RenderTarget2D rt && rt.RenderTargetUsage == RenderTargetUsage.DiscardContents)
            { SkipReason = "active discard target"; return; }
        if (!ReferenceEquals(effect, _boundEffect))
        {
            _material = new ProceduralVfxMaterial(effect);
            _boundEffect = effect;
        }
        _camera = frame.Camera; _view = frame.View;
        _settings = settings;
        bool resized = _screenSize != frame.Size;
        _screenSize = frame.Size;
        // Cap the shared surface even on unusually large displays.
        float resolution = Math.Min(settings.Profile.ResolutionScale, Math.Min(4096f / _screenSize.X, 4096f / _screenSize.Y));
        double coverage = 0;
        foreach (ref readonly VfxInstance raw in pool.Items)
        {
            VfxInstance item=raw.Sample();
            if (!Included(item,layer,distortionMask)) continue;
            Rectangle bounds = VfxGeometry.Bounds(item,frame,1);
            float clippedWidth = Math.Max(0, Math.Min(frame.Size.X,bounds.Right)-Math.Max(0,bounds.Left));
            float clippedHeight = Math.Max(0, Math.Min(frame.Size.Y,bounds.Bottom)-Math.Max(0,bounds.Top));
            coverage += clippedWidth * (double)clippedHeight * VfxGeometry.ShadingCost(item.Preset.Kind,settings.Profile.DetailLayers);
        }
        if (coverage <= 0) return;
        resolution = Math.Min(resolution, (float)Math.Sqrt(settings.Profile.PixelBudget / coverage));
        // Fixed tiers avoid reallocating the surface for every small camera movement.
        float tier = 0.125f;
        foreach (float candidate in ResolutionTiers) if (candidate <= resolution + 0.00001f) { tier = candidate; break; }
        if (_resolution <= 0 || tier < _resolution || resized || _quality != settings.Quality) { _resolution = tier; _recoveryFrames = 0; }
        else if (tier > _resolution && ++_recoveryFrames >= 120) { _resolution = tier; _recoveryFrames = 0; }
        else if (tier == _resolution) _recoveryFrames = 0;
        _resolution = Math.Min(_resolution, Math.Min(4096f / _screenSize.X, 4096f / _screenSize.Y));
        resolution = _resolution;
        _quality = settings.Quality;
        int width = Math.Clamp((int)MathF.Ceiling(_screenSize.X * resolution), 1, 4096);
        int height = Math.Clamp((int)MathF.Ceiling(_screenSize.Y * resolution), 1, 4096);
        if (_surface == null || _surface.IsDisposed || !ReferenceEquals(_surface.GraphicsDevice, device)
            || _surface.Width != width || _surface.Height != height)
        {
            _surface?.Dispose();
            _surface = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color,
                DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            SurfaceAllocations++;
        }
        using var state = new VfxDeviceState(device, targets: true);
        device.SetRenderTarget(_surface); device.Clear(Color.Transparent);
        Matrix projection = Matrix.CreateOrthographicOffCenter(0, width, height, 0, 0, 1);
        batch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
        try
        {
            foreach (ref readonly VfxInstance raw in pool.Items)
            {
                VfxInstance item=raw.Sample();
                if (!Included(item,layer,distortionMask)) continue;
                Vector2 origin = Vector2.Transform(item.Position - _camera, _view) * resolution;
                float scale = Math.Max(0.01f, frame.Zoom) * resolution;
                Rectangle bounds = VfxGeometry.Bounds(item,frame,resolution);
                if (!bounds.Intersects(new Rectangle(0,0,width,height))) continue;
                VfxInstance drawn = item;
                if (distortionMask) drawn.Options = item.Options with { Intensity = item.Options.Intensity*item.Options.ScreenDistortion };
                _material.Configure(drawn, origin, scale, projection, frame.Time, settings);
                batch.Draw(pixel, bounds, Color.White);
                VisibleCount++;
            }
        }
        finally { batch.End(); }
        _post.Prepare(device,batch,_surface,postEffect,settings);
        _prepared = VisibleCount > 0;
    }

    internal void Draw(GraphicsDevice device, SpriteBatch batch, VfxFrame frame, Vector2 targetOffset)
    {
        if (!_prepared || _surface == null || _surface.IsDisposed) return;
        _prepared = false;
        if (!ValidFrame(frame) || !VfxMath.Finite(targetOffset)) return;
        using var state = new VfxDeviceState(device, targets: false);
        // Reconcile camera/zoom changes that occurred after OnPreDraw.
        Matrix transform = Matrix.Invert(_view)
            * Matrix.CreateTranslation(new Vector3(_camera - frame.Camera, 0)) * frame.View
            * Matrix.CreateTranslation(new Vector3(targetOffset, 0));
        Effect composite = _post.ConfigureComposite(_settings);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, _settings.ArtStyle==VfxArtStyle.Pixel?SamplerState.PointClamp:SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, composite, transform);
        try { batch.Draw(_surface, new Rectangle(0, 0, (int)_screenSize.X, (int)_screenSize.Y), Color.White); }
        finally { batch.End(); }
    }
    public void Dispose()
    {
        _prepared = false; _surface?.Dispose(); _surface = null;
        _material = null; _boundEffect = null;
        _post.Dispose();
        _resolution = 0; _recoveryFrames = 0; _quality = null;
    }
    private static readonly float[] ResolutionTiers = { 1f, 0.75f, 0.5f, 0.375f, 0.25f, 0.1875f, 0.125f };
    private static bool Included(in VfxInstance item,VfxLayer layer,bool mask) => item.Opacity > 0 && item.Options.Intensity>0 && item.Options.Scale>0
        && (mask ? item.Options.ScreenDistortion > 0 : item.Options.Layer == layer)
        && (item.Preset.Kind is not (VfxKind.Dissolve or VfxKind.Reassemble) || item.Options.Sprite?.IsDisposed == false);
    private static bool ValidFrame(VfxFrame frame) => VfxMath.Finite(frame.Camera) && VfxMath.Finite(frame.Size)
        && float.IsFinite(frame.Zoom) && frame.Zoom > 0 && float.IsFinite(frame.Time)
        && float.IsFinite(frame.View.Determinant()) && Math.Abs(frame.View.Determinant()) > 0.000001f;
}

internal readonly struct VfxDeviceState : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly RenderTargetBinding[] _targets;
    private readonly Viewport _viewport;
    private readonly Rectangle _scissor;
    private readonly BlendState _blend;
    private readonly DepthStencilState _depth;
    private readonly RasterizerState _rasterizer;
    private readonly SamplerState _sampler;
    private readonly Texture _texture;
    private readonly VertexBufferBinding[] _vertices;
    private readonly IndexBuffer _indices;
    private readonly Texture _texture1;
    private readonly SamplerState _sampler1;
    internal VfxDeviceState(GraphicsDevice device, bool targets)
    {
        _device = device; _targets = targets ? device.GetRenderTargets() : null;
        _viewport = device.Viewport; _scissor = device.ScissorRectangle;
        _blend = device.BlendState; _depth = device.DepthStencilState; _rasterizer = device.RasterizerState;
        _sampler = device.SamplerStates[0]; _texture = device.Textures[0];
        _vertices = device.GetVertexBuffers(); _indices = device.Indices;
        _texture1 = device.Textures[1]; _sampler1 = device.SamplerStates[1];
    }
    public void Dispose()
    {
        if (_targets != null) _device.SetRenderTargets(_targets);
        _device.Viewport = _viewport; _device.ScissorRectangle = _scissor;
        _device.BlendState = _blend; _device.DepthStencilState = _depth; _device.RasterizerState = _rasterizer;
        _device.SamplerStates[0] = _sampler;
        _device.Textures[0] = _texture?.IsDisposed == false ? _texture : null;
        _device.SetVertexBuffers(_vertices);
        _device.Indices = _indices?.IsDisposed == false ? _indices : null;
        _device.Textures[1] = _texture1?.IsDisposed == false ? _texture1 : null;
        _device.SamplerStates[1] = _sampler1;
    }
}
