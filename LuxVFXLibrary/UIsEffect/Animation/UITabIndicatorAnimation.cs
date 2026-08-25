using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public sealed class UITabIndicatorAnimation
{
    private float _x;
    private float _width;
    private float _xVelocity;
    private float _widthVelocity;
    private bool _initialized;

    public float SpringStrength { get; set; } = 210f;
    public float SpringDamping { get; set; } = 24f;

    public void Update(Rectangle target, float elapsedSeconds)
    {
        if (!_initialized)
        {
            _initialized = true;
            _x = target.X;
            _width = target.Width;
            return;
        }

        UISpringAnimation.Update(ref _x, ref _xVelocity, target.X, elapsedSeconds, SpringStrength, SpringDamping);
        UISpringAnimation.Update(ref _width, ref _widthVelocity, target.Width, elapsedSeconds, SpringStrength, SpringDamping);
    }

    public Rectangle GetRectangle(int y, int height)
        => new((int)MathF.Round(_x), y, Math.Max(0, (int)MathF.Round(_width)), Math.Max(0, height));

    public void Reset()
    {
        _initialized = false;
        _xVelocity = 0f;
        _widthVelocity = 0f;
    }
}
