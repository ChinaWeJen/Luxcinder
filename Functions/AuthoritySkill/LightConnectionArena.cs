using System;

namespace Luxcinder.Functions.AuthoritySkill;

/// <summary>A fixed world-space enclosure. Only outward motion is cancelled at its inner faces.</summary>
internal readonly record struct LightConnectionArena(float Left, float Top, float Width, float Height)
{
    internal float Right => Left + Width;
    internal float Bottom => Top + Height;
    internal float BossX => Left + Width * 0.5f;
    internal float BossY => Top + Height * 0.28f;
    internal bool IsValid => float.IsFinite(Left) && float.IsFinite(Top)
        && float.IsFinite(Width) && float.IsFinite(Height)
        && Math.Abs(Left) <= 1000000 && Math.Abs(Top) <= 1000000
        && Width >= 320 && Width <= 1000000 && Height >= 240 && Height <= 1000000;

    internal bool Constrain(ref float x, ref float y, float width, float height, ref float vx, ref float vy)
    {
        float oldX = x, oldY = y;
        float maxX = Math.Max(Left, Right - width), maxY = Math.Max(Top, Bottom - height);
        x = Math.Clamp(x, Left, maxX);
        y = Math.Clamp(y, Top, maxY);
        if (x <= Left && vx < 0f || x >= maxX && vx > 0f) vx = 0f;
        if (y <= Top && vy < 0f || y >= maxY && vy > 0f) vy = 0f;
        return x != oldX || y != oldY;
    }
}
