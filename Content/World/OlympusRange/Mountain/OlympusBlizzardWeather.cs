using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusBlizzardWeather
{
    private const float Tick = 1f / 60f;
    private float _front;
    private float _direction = 1f;

    internal float Strength { get; private set; }
    internal float Wind { get; private set; }
    internal float Travel { get; private set; }

    internal void Update(float precipitation, float prevailingWind, float outdoor)
    {
        float wind = Math.Min(1f, Math.Abs(prevailingWind));
        float heavySnow = MathHelper.SmoothStep(0f, 1f, (precipitation - .36f) / .37f);
        float target = heavySnow * MathHelper.Lerp(.78f, 1f, MathHelper.SmoothStep(0f, 1f, wind / .57f));
        float increment = Tick / (target > _front ? 6.2f : 8.4f);
        _front += Math.Clamp(target - _front, -increment, increment);
        Strength = MathHelper.SmoothStep(0f, 1f, _front) * Math.Clamp(outdoor, 0f, 1f);

        if (wind > .08f)
            _direction = Math.Sign(prevailingWind);
        float speed = _direction * MathHelper.Lerp(1.24f, 2.25f, wind);
        Wind = MathHelper.Lerp(Wind, speed, .026f);
        Travel += Wind * Tick * _front;
    }

    internal void Reset()
    {
        Strength = Wind = Travel = _front = 0f;
        _direction = 1f;
    }
}
