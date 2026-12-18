using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusWindWeather
{
    private const float Tick = 1f / 60f;
    private const float FadeInSeconds = 3.2f;
    private const float FadeOutSeconds = 3.8f;
    private readonly Random _random;
    private bool _blowing;
    private float _remaining;
    private float _blend;

    internal OlympusWindWeather(Random random)
    {
        _random = random;
        Reset();
    }

    internal void Reset()
    {
        _blowing = false;
        _blend = 0f;
        _remaining = Between(2.5f, 9f);
    }

    internal float Update(bool night)
    {
        _remaining -= Tick;
        if (_remaining <= 0f)
        {
            _blowing = !_blowing;
            if (_blowing)
                _remaining = night ? Between(30f, 53f) : Between(20f, 38f);
            else
                _remaining = night ? Between(6f, 14f) : Between(10f, 22f);
        }

        _blend = _blowing ? Math.Min(1f, _blend + Tick / FadeInSeconds) : Math.Max(0f, _blend - Tick / FadeOutSeconds);
        return MathHelper.SmoothStep(0f, 1f, _blend);
    }

    private float Between(float min, float max) => MathHelper.Lerp(min, max, _random.NextSingle());
}
