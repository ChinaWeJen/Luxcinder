using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public static class UIStaggerAnimation
{
    public static float GetItemProgress(float groupProgress, int itemIndex, int itemCount, float delayPerItem = 0.08f)
    {
        int count = Math.Max(1, itemCount);
        int index = Math.Clamp(itemIndex, 0, count - 1);
        float delay = MathHelper.Clamp(delayPerItem, 0f, 0.95f / count);
        float timelineLength = 1f + delay * (count - 1);
        float local = MathHelper.Clamp(groupProgress, 0f, 1f) * timelineLength - index * delay;
        return UIEasing.EaseOutCubic(MathHelper.Clamp(local, 0f, 1f));
    }
}
