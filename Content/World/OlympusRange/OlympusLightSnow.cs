#nullable enable

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusLightSnow
{
    private const float Tick = 1f / 60f;
    private readonly SnowLayer[] _layers =
    {
        new(56, 144, .06f, .32f),
        new(35, 104, .38f, .73f),
        new(17, 29, .83f, 1f)
    };
    private readonly Random _random;
    private Vector2 _camera;
    private bool _active;
    private float _storm;

    internal float Opacity { get; private set; }

    internal OlympusLightSnow(Random? random = null) => _random = random ?? new Random();

    internal void Reset()
    {
        _active = false;
        Opacity = _storm = 0f;
    }

    internal void Update(float exposure, float wind, Vector2 camera, Vector2 viewport, float time, float storm = 0f)
    {
        Opacity = MathHelper.Lerp(Opacity, exposure, exposure > Opacity ? .017f : .038f);
        _storm = storm;
        if (Opacity < .004f || viewport.X <= 0 || viewport.Y <= 0)
        {
            _active = false;
            return;
        }

        Vector2 travel = (camera - _camera) / viewport;
        bool seed = !_active || travel.LengthSquared() > .36f;
        _camera = camera;
        _active = true;
        foreach (SnowLayer layer in _layers)
        {
            int count = layer.BaseCount + (int)MathF.Ceiling(layer.StormCount * storm);
            for (int i = 0; i < count; i++)
            {
                ref Flake flake = ref layer.Flakes[i];
                bool populate = seed || i >= layer.ActiveCount;
                if (populate || flake.Position.Y > 1.08f || flake.Position.X is < -.16f or > 1.16f ||
                    flake.Position.Y < -.30f)
                    flake = Spawn(layer, populate, wind);

                if (!seed)
                    flake.Position -= travel * MathHelper.Lerp(.34f, 1.13f, flake.Depth);
                flake.Phase += flake.Flutter * Tick;
                float sway = MathF.Sin(flake.Phase);
                float tumble = MathF.Cos(flake.Phase * 1.71f + flake.Shape);
                float eddy = MathF.Sin(flake.Position.Y * 5.1f + flake.Position.X * 2.7f - time * .37f);
                float drift = (wind * (.092f + storm * .092f) + eddy * (.013f + storm * .028f) + sway * flake.Sway) *
                    MathHelper.Lerp(.45f, 1.3f, flake.Depth);
                float falling = flake.Fall * (1f + tumble * .23f + storm * .52f);
                flake.Velocity = new Vector2(drift, falling);
                flake.Position += flake.Velocity * Tick;
            }
            layer.ActiveCount = count;
        }
    }

    internal void Draw(SpriteBatch batch, Effect effect, Texture2D pixel, bool distant, Color tint,
        Func<Vector2, float>? groundClearance = null)
    {
        if (!_active)
            return;

        Viewport viewport = batch.GraphicsDevice.Viewport;
        Vector2 size = new(viewport.Width, viewport.Height);
        float pixelScale = MathF.Sqrt(viewport.Height / 900f);
        int start = distant ? 0 : 1;
        int end = distant ? 1 : _layers.Length;
        effect.CurrentTechnique = effect.Techniques["OlympusLightSnow"];
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        try
        {
            for (int band = start; band < end; band++)
            {
                SnowLayer layer = _layers[band];
                for (int i = 0; i < layer.ActiveCount; i++)
                {
                    ref readonly Flake flake = ref layer.Flakes[i];
                    Vector2 position = flake.Position * size;
                    float turn = MathF.Sin(flake.Phase * 1.71f + flake.Shape);
                    float density = i < layer.BaseCount ? 1f :
                        MathHelper.SmoothStep(0f, 1f, (layer.BaseCount + layer.StormCount * _storm - i) / 13f);
                    float opacity = Opacity * flake.Opacity * density * (.85f + turn * .15f) *
                        (groundClearance?.Invoke(position) ?? 1f);
                    if (opacity < .005f)
                        continue;

                    Vector2 velocity = flake.Velocity * size;
                    float streak = _storm * Math.Min(18f * pixelScale, velocity.Length() * (.009f + flake.Depth * .021f));
                    int height = Math.Max(3, (int)MathF.Round(flake.Size * pixelScale));
                    int width = Math.Max(2, (int)MathF.Round(height * (.84f + turn * .19f) + streak));
                    float rotation = flake.Shape + flake.Phase * .39f;
                    if (_storm > 0f)
                        rotation = MathHelper.Lerp(rotation, rotation + MathHelper.WrapAngle(MathF.Atan2(velocity.Y, velocity.X) - rotation), _storm);
                    var destination = new Rectangle((int)position.X, (int)position.Y, width, height);
                    batch.Draw(pixel, destination, new Rectangle(0, 0, 1, 1), tint * opacity, rotation,
                        new Vector2(.5f), SpriteEffects.None, 0f);
                }
            }
        }
        finally
        {
            batch.End();
        }
    }

    private Flake Spawn(SnowLayer layer, bool populate, float wind)
    {
        float depth = Between(layer.MinDepth, layer.MaxDepth);
        float x = Between(-.08f, 1.08f);
        float y = populate ? Between(-.10f, 1.01f) : Between(-.24f, -.025f);
        if (!populate && _storm > .05f && _random.NextSingle() < _storm * .78f)
        {
            x = wind >= 0f ? -.045f : 1.045f;
            y = Between(-.10f, 1.02f);
        }

        return new Flake
        {
            Position = new Vector2(x, y),
            Depth = depth,
            Fall = MathHelper.Lerp(.032f, .185f, depth) * Between(.73f, 1.23f),
            Sway = Between(.018f, .045f),
            Flutter = Between(.85f, 3.6f),
            Phase = Between(0f, MathF.Tau),
            Shape = Between(0f, MathF.Tau),
            Size = MathHelper.Lerp(3.1f, 10.7f, depth * depth) * Between(.79f, 1.22f),
            Opacity = depth > .8f ? Between(.26f, .55f) : Between(.39f, .76f)
        };
    }

    private float Between(float min, float max) => MathHelper.Lerp(min, max, _random.NextSingle());

    private sealed class SnowLayer(int baseCount, int stormCount, float minDepth, float maxDepth)
    {
        internal readonly Flake[] Flakes = new Flake[baseCount + stormCount];
        internal readonly int BaseCount = baseCount;
        internal readonly int StormCount = stormCount;
        internal readonly float MinDepth = minDepth;
        internal readonly float MaxDepth = maxDepth;
        internal int ActiveCount;
    }

    private struct Flake
    {
        internal Vector2 Position;
        internal Vector2 Velocity;
        internal float Depth;
        internal float Fall;
        internal float Sway;
        internal float Flutter;
        internal float Phase;
        internal float Shape;
        internal float Size;
        internal float Opacity;
    }
}
