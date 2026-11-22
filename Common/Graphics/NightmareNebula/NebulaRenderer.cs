using System;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics.NightmareNebula;

/// <summary>One reusable, camera-independent arena surface, prepared outside the world's sprite batch.</summary>
internal sealed class NebulaRenderer : IDisposable
{
    private Texture2D _fieldTexture, _noiseTexture;
    private RenderTarget2D _surface;
    private Color[] _upload;
    private int _revision = -1;
    private NebulaFlowField _uploadedField;
    internal int SurfaceAllocations { get; private set; }
    internal Point SurfaceSize => _surface == null ? Point.Zero : new(_surface.Width, _surface.Height);
    internal Texture2D Surface => _surface;
    internal bool Ready { get; private set; }

    internal void Prepare(GraphicsDevice device, SpriteBatch batch, Effect shader,
        NebulaFlowField field, VfxQuality quality, Vector2 eye, float attackVisibility, float floorOpacity = 0)
    {
        Ready = false;
        // Never rebind a discard target: restoring it would destroy the caller's pixels.
        foreach (RenderTargetBinding binding in device.GetRenderTargets())
            if (binding.RenderTarget is RenderTarget2D target && target.RenderTargetUsage == RenderTargetUsage.DiscardContents)
                return;
        using var state = new VfxDeviceState(device, targets: true);
        if (_fieldTexture == null || _fieldTexture.IsDisposed || _fieldTexture.Width != field.Width || _fieldTexture.Height != field.Height)
        {
            _fieldTexture?.Dispose();
            _fieldTexture = new Texture2D(device, field.Width, field.Height);
            _upload = new Color[field.Width * field.Height];
            _revision = -1;
        }
        if (_revision != field.Revision || !ReferenceEquals(field, _uploadedField))
        {
            for (int y = 0; y < field.Height; y++)
                for (int x = 0; x < field.Width; x++)
                    _upload[y * field.Width + x] = new Color(
                        Math.Clamp(field.DensityAt(x, y) * .5f, 0f, 1f), field.IsOpen(x, y) ? 1f : 0f,
                        field.VisibilityAt(x, y), 1f);
            // Unbind a previously sampled texture before upload on every FNA backend.
            device.Textures[0] = null;
            _fieldTexture.SetData(_upload);
            _revision = field.Revision;
            _uploadedField = field;
        }
        if (_noiseTexture == null || _noiseTexture.IsDisposed)
            _noiseTexture = CreateNoise(device);
        int width = quality switch { VfxQuality.Low => 480, VfxQuality.Balanced => 800, VfxQuality.Cinematic => 1600, _ => 1200 };
        int height = (int)(width * NebulaFlowField.ArenaHeight / NebulaFlowField.ArenaWidth);
        if (_surface == null || _surface.IsDisposed || _surface.Width != width || _surface.Height != height)
        {
            _surface?.Dispose();
            _surface = new RenderTarget2D(device, width, height, false,
                SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            SurfaceAllocations++;
        }
        device.SetRenderTarget(_surface);
        device.Clear(Color.Transparent);
        shader.Parameters["MatrixTransform"].SetValue(Matrix.CreateOrthographicOffCenter(0, width, height, 0, 0, 1));
        shader.Parameters["uTime"].SetValue(field.Time);
        shader.Parameters["uEye"].SetValue(eye);
        shader.Parameters["uDetail"].SetValue(quality == VfxQuality.Low ? 1f : quality == VfxQuality.Balanced ? 2f : 3f);
        shader.Parameters["uAttackVisibility"].SetValue(attackVisibility);
        shader.Parameters["uFloorOpacity"].SetValue(floorOpacity);
        device.Textures[1] = _noiseTexture;
        device.SamplerStates[1] = SamplerState.LinearWrap;
        batch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader, Matrix.Identity);
        try
        { batch.Draw(_fieldTexture, new Rectangle(0, 0, width, height), Color.White); }
        finally { batch.End(); }
        Ready = true;
    }

    internal void Draw(SpriteBatch batch, Vector2 arenaOrigin, Vector2 camera, float opacity)
    {
        if (!Ready || _surface?.IsDisposed != false || opacity <= 0)
            return;
        // The caller owns an existing AlphaBlend world batch, including zoom/capture transforms.
        batch.Draw(_surface, arenaOrigin - camera, null, Color.White * Math.Clamp(opacity, 0f, 1f), 0f,
            Vector2.Zero, new Vector2(3200f / _surface.Width, 1664f / _surface.Height), SpriteEffects.None, 0f);
    }

    private static Texture2D CreateNoise(GraphicsDevice device)
    {
        const int size = 256;
        var data = new Color[size * size];
        uint seed = 718239u;
        float[][] grids = new float[4][];
        for (int octave = 0; octave < 4; octave++)
        {
            int n = 8 << octave;
            grids[octave] = new float[n * n];
            for (int i = 0; i < grids[octave].Length; i++)
            { seed = seed * 1664525u + 1013904223u; grids[octave][i] = (seed >> 8) / 16777215f; }
        }
        float Noise(int octave, float x, float y)
        {
            int n = 8 << octave;
            x = (x - MathF.Floor(x)) * n;
            y = (y - MathF.Floor(y)) * n;
            int ix = (int)x, iy = (int)y;
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float[] g = grids[octave];
            return MathHelper.Lerp(MathHelper.Lerp(g[iy * n + ix], g[iy * n + (ix + 1) % n], fx),
                MathHelper.Lerp(g[(iy + 1) % n * n + ix], g[(iy + 1) % n * n + (ix + 1) % n], fx), fy);
        }
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float a = Noise(0, u, v) * .55f + Noise(1, u, v) * .3f + Noise(2, u, v) * .15f;
                float b = Noise(0, u + .37f, v + .21f) * .5f + Noise(1, u + .13f, v + .31f) * .32f + Noise(3, u, v) * .18f;
                data[y * size + x] = new Color(a, b, Noise(2, u + .17f, v + .61f), 1f);
            }
        var texture = new Texture2D(device, size, size);
        texture.SetData(data);
        return texture;
    }

    public void Dispose()
    {
        _surface?.Dispose();
        _fieldTexture?.Dispose();
        _noiseTexture?.Dispose();
        _surface = null;
        _fieldTexture = _noiseTexture = null;
        _upload = null;
        _uploadedField = null;
        _revision = -1;
        Ready = false;
    }
}