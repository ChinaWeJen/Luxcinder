using System;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics.NightmareNebula;

/// <summary>Prepares a lit, contour-masked background; final composition uses the caller's existing world batch.</summary>
internal sealed class NightmareEnvironmentRenderer : IDisposable
{
    private RenderTarget2D _art, _lit;
    private Texture2D _light, _mask;
    internal Texture2D Surface => _lit;
    internal bool Ready { get; private set; }

    internal void Prepare(GraphicsDevice device, SpriteBatch batch, Effect shader,
        ReadOnlySpan<NightmareBackdropSprite> sprites, Texture2D fog, NightmareEnvironmentMap map,
        float wallFade, float fogFade, float time, bool mirrored, float intensity, bool reducedFlashes)
    {
        foreach (RenderTargetBinding binding in device.GetRenderTargets())
            if (binding.RenderTarget is RenderTarget2D target && target.RenderTargetUsage == RenderTargetUsage.DiscardContents)
                return;
        Texture texture2 = device.Textures[2];
        SamplerState sampler2 = device.SamplerStates[2];
        Texture texture3 = device.Textures[3];
        SamplerState sampler3 = device.SamplerStates[3];
        using var state = new VfxDeviceState(device, targets: true);
        try
        {
            _light ??= new Texture2D(device, 200, 104);
            _mask ??= new Texture2D(device, 200, 104);
            device.Textures[1] = null;
            device.Textures[2] = null;
            device.Textures[3] = null;
            _light.SetData(map.Light);
            _mask.SetData(map.Mask);
            bool drawFog = fog?.IsDisposed == false && fogFade > 0f;
            int width = drawFog ? fog.Width : 1200, height = (int)(width * 104f / 200f);
            if (_art == null || _art.IsDisposed || _art.Width != width || _art.Height != height)
            {
                _art?.Dispose();
                _lit?.Dispose();
                _art = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
                _lit = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            }
            device.SetRenderTarget(_art);
            device.Clear(Color.Transparent);
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.CreateScale(width / 3200f));
            try
            {
                NightmareLivingWall.Draw(batch, sprites, Vector2.Zero, Vector2.Zero, wallFade, time, mirrored, intensity, reducedFlashes);
            }
            finally { batch.End(); }
            device.SetRenderTarget(_lit);
            device.Clear(Color.Transparent);
            shader.Parameters["MatrixTransform"].SetValue(Matrix.CreateOrthographicOffCenter(0, width, height, 0, 0, 1));
            shader.Parameters["uFogOpacity"].SetValue(drawFog ? Math.Clamp(fogFade, 0f, 1f) : 0f);
            shader.Parameters["uBeamGain"].SetValue(reducedFlashes ? .55f : 1f);
            device.Textures[1] = _light;
            device.SamplerStates[1] = SamplerState.LinearClamp;
            device.Textures[2] = _mask;
            device.SamplerStates[2] = SamplerState.LinearClamp;
            device.Textures[3] = drawFog ? fog : _art;
            device.SamplerStates[3] = SamplerState.LinearClamp;
            batch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, shader, Matrix.Identity);
            try
            { batch.Draw(_art, new Rectangle(0, 0, width, height), Color.White); }
            finally { batch.End(); }
            Ready = true;
        }
        finally
        {
            device.Textures[2] = texture2?.IsDisposed == false ? texture2 : null;
            device.SamplerStates[2] = sampler2;
            device.Textures[3] = texture3?.IsDisposed == false ? texture3 : null;
            device.SamplerStates[3] = sampler3;
        }
    }

    internal void Draw(SpriteBatch batch, Vector2 origin, Vector2 camera)
    {
        if (!Ready || _lit?.IsDisposed != false)
            return;
        batch.Draw(_lit, origin - camera, null, Color.White, 0, Vector2.Zero,
            new Vector2(3200f / _lit.Width, 1664f / _lit.Height), SpriteEffects.None, 0);
    }

    public void Dispose()
    {
        _art?.Dispose();
        _lit?.Dispose();
        _light?.Dispose();
        _mask?.Dispose();
        _art = _lit = null;
        _light = _mask = null;
        Ready = false;
    }
}
