using Microsoft.Xna.Framework;

namespace Luxcinder.Functions.UISystem.WorldInteraction;

public sealed class WorldAnchoredUITransition
{
    private const float VisibilityEpsilon = 0.002f;

    private Rectangle _anchorWorldBounds;
    private bool _openTarget;
    private float _progress;

    public float OpenSpeed { get; set; } = 10f;
    public float CloseSpeed { get; set; } = 13f;
    public float GapPixels { get; set; } = 18f;
    public float ScreenMarginPixels { get; set; } = 12f;
    public float SlidePixels { get; set; } = 28f;

    public bool IsOpenTarget => _openTarget;
    public bool IsVisible => _progress > VisibilityEpsilon || _openTarget;
    public bool IsClosed => !_openTarget && _progress <= VisibilityEpsilon;
    public float Progress => EaseOutCubic(_progress);
    public float Opacity => Progress;
    public float Scale => MathHelper.Lerp(0.96f, 1f, Progress);

    public void Open(Rectangle anchorWorldBounds)
    {
        _anchorWorldBounds = anchorWorldBounds;
        _openTarget = true;
    }

    public void Close() => _openTarget = false;

    public void Update(float elapsedSeconds)
    {
        float target = _openTarget ? 1f : 0f;
        float speed = _openTarget ? OpenSpeed : CloseSpeed;
        float t = 1f - MathF.Exp(-speed * Math.Clamp(elapsedSeconds, 0f, 0.08f));
        _progress = MathHelper.Lerp(_progress, target, t);

        if (MathF.Abs(_progress - target) <= VisibilityEpsilon)
            _progress = target;
    }

    public Vector2 GetPanelTopLeft(Vector2 panelSize, Vector2 screenSize)
    {
        Vector2 anchorTopLeft = new(_anchorWorldBounds.Left, _anchorWorldBounds.Top);
        anchorTopLeft -= Main.screenPosition;

        float desiredRightX = anchorTopLeft.X + _anchorWorldBounds.Width + GapPixels;
        float desiredLeftX = anchorTopLeft.X - GapPixels - panelSize.X;
        float targetX = desiredRightX + panelSize.X <= screenSize.X - ScreenMarginPixels
            ? desiredRightX
            : desiredLeftX;

        float targetY = anchorTopLeft.Y + (_anchorWorldBounds.Height - panelSize.Y) * 0.5f;
        targetX = MathHelper.Clamp(targetX, ScreenMarginPixels, MathF.Max(ScreenMarginPixels, screenSize.X - panelSize.X - ScreenMarginPixels));
        targetY = MathHelper.Clamp(targetY, ScreenMarginPixels, MathF.Max(ScreenMarginPixels, screenSize.Y - panelSize.Y - ScreenMarginPixels));

        return new Vector2(targetX + SlidePixels * (1f - Progress), targetY);
    }

    private static float EaseOutCubic(float value)
    {
        float inverse = 1f - MathHelper.Clamp(value, 0f, 1f);
        return 1f - inverse * inverse * inverse;
    }
}
