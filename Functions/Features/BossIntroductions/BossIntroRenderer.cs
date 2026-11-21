using System;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Functions.Features.BossIntroductions;

internal readonly record struct BossIntroFrame(Vector2 Size, Vector4 TitleBox, float PlateWidth,
    float TitleShift, float Time, float Seed, bool ReducedFlashes = false, bool LowQuality = false,
    Vector4 PlayerSafe = default, Vector4 BossSafe = default);

/// <summary>Prepares coverage before the scene is drawn; interface composition never rebinds a render target.</summary>
internal sealed class BossIntroRenderer : IDisposable
{
    private readonly BossIntroGeometry _geometry = new();
    private readonly BlendState _materialUnion = new()
    {
        ColorBlendFunction = BlendFunction.Max, AlphaBlendFunction = BlendFunction.Max,
        ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One
    };
    private RenderTarget2D _map;
    private VertexBuffer _vertices;
    private int _meshRevision;
    private Effect _effect;
    private Texture2D _flowNoise;
    private bool _prepared;
    private BossIntroFrame _frame;
    internal int Allocations { get; private set; }
    internal Texture2D Surface => _prepared ? _map : null;
    internal void Invalidate() => _prepared = false;
    internal int MeshUploads { get; private set; }

    internal void Prepare(GraphicsDevice device, Effect effect, BossIntroFrame frame, Texture2D flowNoise)
    {
        _prepared = false;
        if (effect == null || effect.IsDisposed || flowNoise == null || flowNoise.IsDisposed || !float.IsFinite(frame.Time) || frame.Time < 0
            || frame.Time >= BossIntroTimeline.Duration || frame.Size.X < 1 || frame.Size.Y < 1)
            return;
        foreach (RenderTargetBinding binding in device.GetRenderTargets())
            if (binding.RenderTarget is RenderTarget2D target && target.RenderTargetUsage == RenderTargetUsage.DiscardContents)
                return;

        _frame = frame; _effect = effect; _flowNoise = flowNoise;
        float scale = Math.Min(frame.LowQuality ? .5f : 1f, Math.Min(2560f / frame.Size.X, 2560f / frame.Size.Y));
        int width = Math.Max(1, (int)MathF.Ceiling(frame.Size.X * scale));
        int height = Math.Max(1, (int)MathF.Ceiling(frame.Size.Y * scale));
        using var state = new VfxDeviceState(device, true);
        using var noiseState = new NoiseSlotState(device);
        if (_map == null || _map.IsDisposed || _map.GraphicsDevice != device || _map.Width != width || _map.Height != height)
        {
            device.Textures[0] = null; device.Textures[1] = null;
            _map?.Dispose();
            _map = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            Allocations++;
        }
        _geometry.Configure(frame.Size, frame.PlateWidth, frame.TitleShift);
        if (_vertices == null || _vertices.IsDisposed || _vertices.GraphicsDevice != device || _meshRevision != _geometry.Revision)
        {
            _vertices?.Dispose();
            _vertices = new VertexBuffer(device, BossIntroVertex.Declaration, _geometry.Count, BufferUsage.WriteOnly);
            _vertices.SetData(_geometry.Vertices, 0, _geometry.Count);
            MeshUploads++;
            _meshRevision = _geometry.Revision;
        }
        device.SetRenderTarget(_map); device.Clear(Color.Transparent);
        device.BlendState = _materialUnion; device.DepthStencilState = DepthStencilState.None;
        device.RasterizerState = RasterizerState.CullNone;
        effect.CurrentTechnique = effect.Techniques["VeilMap"];
        effect.Parameters["MatrixTransform"].SetValue(Matrix.CreateOrthographicOffCenter(0, 1, 1, 0, 0, 1));
        effect.Parameters["uSize"].SetValue(frame.Size);
        effect.Parameters["uTime"].SetValue(frame.Time);
        effect.Parameters["uSeed"].SetValue(frame.Seed);
        effect.Parameters["uMotion"].SetValue(frame.ReducedFlashes ? .3f : .75f);
        effect.Parameters["uReduced"].SetValue(frame.ReducedFlashes ? 1f : 0f);
        effect.Parameters["uPresence"].SetValue(BossIntroTimeline.Presence(frame.Time, frame.ReducedFlashes));
        effect.Parameters["uTitleBox"].SetValue(frame.TitleBox);
        effect.Parameters["uClear"].SetValue(BossIntroTimeline.ClearProgress(frame.Time));
        effect.Parameters["uDetail"].SetValue(frame.LowQuality ? 0f : 1f);
        effect.Parameters["uFacets"].SetValue(.8f);
        effect.Parameters["uPlayerSafe"].SetValue(frame.PlayerSafe);
        effect.Parameters["uBossSafe"].SetValue(frame.BossSafe);
        effect.Parameters["uFlowNoise"].SetValue(flowNoise);
        effect.Parameters["uRightHeads"].SetValue(BossIntroTimeline.Heads(frame.Time, false));
        effect.Parameters["uLeftHeads"].SetValue(BossIntroTimeline.Heads(frame.Time, true));
        effect.Parameters["uCoverageHeads"].SetValue(new Vector2(BossIntroTimeline.PathHead(frame.Time - .045f, false),
            BossIntroTimeline.PathHead(frame.Time - .045f, true)));
        device.SetVertexBuffer(_vertices);
        foreach (EffectPass pass in effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            device.DrawPrimitives(PrimitiveType.TriangleList, 0, _geometry.Count / 3);
        }
        _prepared = true;
    }

    /// <summary>Caller owns the SpriteBatch. Returns with no batch open and restores device state.</summary>
    internal void Draw(GraphicsDevice device, SpriteBatch batch, Texture2D nameMask)
    {
        if (!_prepared || _map == null || _map.IsDisposed || nameMask == null || nameMask.IsDisposed)
            return;
        using var state = new VfxDeviceState(device, false);
        using var noiseState = new NoiseSlotState(device);
        BossIntroFrame frame = _frame;
        Effect effect = _effect;
        BossIntroTextState text = BossIntroTimeline.TextState(frame.Time, frame.ReducedFlashes);
        effect.CurrentTechnique = effect.Techniques["Composite"];
        effect.Parameters["MatrixTransform"].SetValue(Matrix.CreateOrthographicOffCenter(0, frame.Size.X, frame.Size.Y, 0, 0, 1));
        effect.Parameters["uSize"].SetValue(frame.Size);
        effect.Parameters["uMapStep"].SetValue(new Vector2(1f / _map.Width, 1f / _map.Height));
        effect.Parameters["uTitleBox"].SetValue(frame.TitleBox);
        effect.Parameters["uTextState"].SetValue(new Vector4(text.Formation, text.Highlight, text.Erase, text.Mist));
        effect.Parameters["uPresence"].SetValue(BossIntroTimeline.Presence(frame.Time, frame.ReducedFlashes));
        effect.Parameters["uTime"].SetValue(frame.Time);
        effect.Parameters["uClear"].SetValue(BossIntroTimeline.ClearProgress(frame.Time));
        effect.Parameters["uMotion"].SetValue(frame.ReducedFlashes ? .3f : .75f);
        effect.Parameters["uFacets"].SetValue(.65f);
        effect.Parameters["uReduced"].SetValue(frame.ReducedFlashes ? 1f : 0f);
        effect.Parameters["uDetail"].SetValue(frame.LowQuality ? 0f : 1f);
        effect.Parameters["uSeed"].SetValue(frame.Seed);
        effect.Parameters["uName"].SetValue(nameMask);
        effect.Parameters["uFlowNoise"].SetValue(_flowNoise);
        effect.Parameters["uPlayerSafe"].SetValue(frame.PlayerSafe);
        effect.Parameters["uBossSafe"].SetValue(frame.BossSafe);
        batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
        try { batch.Draw(_map, new Rectangle(0, 0, (int)frame.Size.X, (int)frame.Size.Y), Color.White); }
        finally { batch.End(); }
    }

    public void Dispose()
    {
        _prepared = false; _map?.Dispose(); _vertices?.Dispose(); _materialUnion.Dispose(); _map = null; _vertices = null; _effect = null;
    }

    private readonly struct NoiseSlotState : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly Texture _texture;
        private readonly SamplerState _sampler;
        internal NoiseSlotState(GraphicsDevice device)
        { _device = device; _texture = device.Textures[2]; _sampler = device.SamplerStates[2]; }
        public void Dispose()
        {
            _device.Textures[2] = _texture?.IsDisposed == false ? _texture : null;
            _device.SamplerStates[2] = _sampler;
        }
    }
}
