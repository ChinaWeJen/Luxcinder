using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics.Vfx;

/// <summary>Local emission bloom only. Scene capture and refraction belong to the engine filter chain.</summary>
internal sealed class VfxPostProcessor : IDisposable
{
    private RenderTarget2D _horizontal, _vertical;
    private Effect _effect;
    private MaterialBinding _binding;
    private bool _ready;
    internal int Allocations { get; private set; }
    internal void Prepare(GraphicsDevice device, SpriteBatch batch, Texture2D source, Effect effect, VfxSettings settings)
    {
        _ready = false;
        if (effect == null || effect.IsDisposed || settings.Quality == VfxQuality.Low || settings.Bloom <= 0 || settings.Glow <= 0) return;
        if (_effect != effect)
        {
            _effect = effect;
            _binding = new MaterialBinding(effect,new[]{"uStep","uExtract","uBloom","uStrength"},new[]{"Blur","Composite"});
        }
        if (!_binding.Valid) return;
        int width = Math.Max(1,source.Width/2), height = Math.Max(1,source.Height/2);
        if (_horizontal == null || _horizontal.IsDisposed || _horizontal.Width != width || _horizontal.Height != height
            || _horizontal.GraphicsDevice != device)
        {
            _horizontal?.Dispose(); _vertical?.Dispose();
            _horizontal = new RenderTarget2D(device,width,height,false,SurfaceFormat.Color,DepthFormat.None,0,RenderTargetUsage.PreserveContents);
            _vertical = new RenderTarget2D(device,width,height,false,SurfaceFormat.Color,DepthFormat.None,0,RenderTargetUsage.PreserveContents);
            Allocations += 2;
        }
        using var state = new VfxDeviceState(device,true);
        for (int pass = 0; pass < 2; pass++)
        {
            device.SetRenderTarget(pass == 0 ? _horizontal : _vertical); device.Clear(Color.Transparent);
            effect.CurrentTechnique = _binding.Techniques[0];
            _binding[0].SetValue(pass == 0 ? new Vector2(2f/source.Width,0) : new Vector2(0,2f/source.Height));
            _binding[1].SetValue(pass == 0 ? 1f : 0f);
            batch.Begin(SpriteSortMode.Immediate,BlendState.Opaque,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,effect);
            try { batch.Draw(pass == 0 ? source : _horizontal,new Rectangle(0,0,width,height),Color.White); }
            finally { batch.End(); }
        }
        _ready = true;
    }
    internal Effect ConfigureComposite(VfxSettings settings)
    {
        if (!_ready || _effect?.IsDisposed != false || _vertical?.IsDisposed != false) return null;
        _effect.CurrentTechnique = _binding.Techniques[1];
        _binding[2].SetValue(_vertical);
        _binding[3].SetValue(settings.Bloom*settings.Glow*settings.FlashGain*(settings.ArtStyle==VfxArtStyle.Pixel?.3f:1f));
        return _effect;
    }
    public void Dispose()
    {
        _ready = false; _horizontal?.Dispose(); _vertical?.Dispose();
        _horizontal = _vertical = null; _effect = null; _binding = null;
    }
}
