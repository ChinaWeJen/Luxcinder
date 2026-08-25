using System;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.Menu;

public static class TearTransition
{
    public const float DefaultDurationSeconds = 2f;

    private static readonly UITextureTearRevealSettings RevealSettings = new();
    private static bool _active;
    private static bool _pending;
    private static float _ageSeconds;
    private static float _durationSeconds = DefaultDurationSeconds;
    private static TimeSpan _lastDrawTotalTime;
    private static float _effectTimeSeconds;

    public static bool IsActive => _active;

    public static float Progress
    {
        get
        {
            if (!_active)
                return 1f;

            float progress = _durationSeconds > 0f
                ? MathHelper.Clamp(_ageSeconds / _durationSeconds, 0f, 1f)
                : 1f;
            return UIEasing.EaseOutCubic(progress);
        }
    }

    public static void Request(float? durationSeconds = null, bool restartIfActive = false)
    {
        if (durationSeconds.HasValue && durationSeconds.Value > 0f)
            _durationSeconds = durationSeconds.Value;
        else if (_durationSeconds <= 0f)
            _durationSeconds = DefaultDurationSeconds;

        if (!_active || restartIfActive)
            _pending = true;
    }

    public static void Reset()
    {
        _active = false;
        _pending = false;
        _ageSeconds = 0f;
        _durationSeconds = DefaultDurationSeconds;
        _lastDrawTotalTime = default;
        _effectTimeSeconds = 0f;
    }

    public static void Update(GameTime gameTime)
    {
        float deltaSeconds = _lastDrawTotalTime == default
            ? (float)gameTime.ElapsedGameTime.TotalSeconds
            : (float)(gameTime.TotalGameTime - _lastDrawTotalTime).TotalSeconds;
        _lastDrawTotalTime = gameTime.TotalGameTime;
        deltaSeconds = MathHelper.Clamp(deltaSeconds, 0f, 0.2f);
        _effectTimeSeconds += deltaSeconds;

        if (_pending)
        {
            _pending = false;
            _active = true;
            _ageSeconds = 0f;
        }

        if (!_active)
            return;

        _ageSeconds += deltaSeconds;
        if (_ageSeconds >= _durationSeconds)
        {
            _ageSeconds = _durationSeconds;
            _active = false;
        }
    }

    public static void DrawTextureReveal(SpriteBatch spriteBatch, Texture2D texture, Rectangle destination, Rectangle screen, Color color)
        => UITextureTearRevealEffect.DrawInside(spriteBatch, texture, destination, screen, color, Progress, _effectTimeSeconds, RevealSettings);

    public static void DrawTextureOutsideReveal(SpriteBatch spriteBatch, Texture2D texture, Rectangle destination, Rectangle screen, Color color)
        => UITextureTearRevealEffect.DrawOutside(spriteBatch, texture, destination, screen, color, Progress, _effectTimeSeconds, RevealSettings);

    public static void DrawRevealMask(SpriteBatch spriteBatch, Rectangle screen, Color color)
        => UITextureTearRevealEffect.DrawOutsideMask(spriteBatch, screen, color, Progress, _effectTimeSeconds, RevealSettings);
}
