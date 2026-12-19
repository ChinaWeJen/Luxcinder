using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

/// <summary>
/// Selects which real body segments of the Frost Orbit volley fire at the player. The angular gap
/// plan (20..72 degrees normally, one 90..120 degree dodge window 20% of the time, never above 120)
/// is mapped onto the segments' actual angles around the player, so every icicle still leaves a
/// genuine body segment while the dodge-gap rule stays intact.
/// </summary>
internal static class FrostWormVolleyPattern
{
    public const int MinSpikeCount = 6;
    public const int MaxSpikeCount = 8;
    public const float MinGapDegrees = 20f;
    public const float MaxNormalGapDegrees = 72f;
    public const float BigDodgeAngleDegrees = 90f;
    public const float MaxDodgeAngleDegrees = 120f;
    public const int BigGapChanceDenominator = 5;
    // Leave room for nearest-segment rounding so the measured gap stays inside 90..120 degrees.
    private const float MinGeneratedBigGapDegrees = 96f;
    private const float MaxGeneratedBigGapDegrees = 112f;

    private const float DegreesToRadians = MathF.PI / 180f;
    private const float RadiansToDegrees = 180f / MathF.PI;

    public static int[] SelectBodySegments(IReadOnlyList<Vector2> segmentPositions, Vector2 targetCenter,
        Func<int, int, int> nextInt, Func<float, float, float> nextFloat)
    {
        int segmentCount = segmentPositions.Count;
        if (segmentCount == 0)
            return Array.Empty<int>();
        int count = Math.Min(nextInt(MinSpikeCount, MaxSpikeCount + 1), segmentCount);
        if (segmentCount == 1)
            return new[] { 0 };

        var progress = new float[segmentCount];
        float firstAngle = AngleOf(segmentPositions[0] - targetCenter);
        float previousAngle = firstAngle;
        float unwrapped = firstAngle;
        for (int i = 1; i < segmentCount; i++)
        {
            float angle = AngleOf(segmentPositions[i] - targetCenter);
            unwrapped += WrapAngle(angle - previousAngle);
            previousAngle = angle;
            progress[i] = unwrapped - firstAngle;
        }
        float totalSigned = progress[segmentCount - 1];
        if (MathF.Abs(totalSigned) < 0.0001f)
            return EvenFallback(segmentCount, count);
        if (totalSigned < 0f)
        {
            for (int i = 0; i < segmentCount; i++)
                progress[i] = -progress[i];
        }
        float span = MathF.Abs(totalSigned);
        float fullCircle = MathF.PI * 2f;
        bool bigGap = nextInt(0, BigGapChanceDenominator) == 0;
        var picks = new int[count];

        if (span >= fullCircle - 0.01f)
        {
            // The body already wraps the full circle: plan all gaps around 360 degrees along the body.
            float[] gaps = BuildGapsDegrees(count, bigGap, nextInt, nextFloat);
            picks[0] = 0;
            float cumulative = 0f;
            for (int i = 1; i < count; i++)
            {
                cumulative += gaps[i - 1] * DegreesToRadians;
                int maxIndex = segmentCount - (count - i);
                picks[i] = FindNearestProgress(progress, cumulative, picks[i - 1] + 1, maxIndex);
            }
        }
        else
        {
            // The body covers a contiguous arc: fire from both ends and split the arc into count-1 gaps.
            picks[0] = 0;
            picks[count - 1] = segmentCount - 1;
            if (count > 2)
            {
                float spanDegrees = span * RadiansToDegrees;
                float[] gaps = BuildArcGapsDegrees(spanDegrees, count - 1, bigGap, nextInt, nextFloat);
                float cumulative = 0f;
                for (int i = 1; i < count - 1; i++)
                {
                    cumulative += gaps[i - 1] * DegreesToRadians;
                    int maxIndex = segmentCount - (count - i);
                    picks[i] = FindNearestProgress(progress, cumulative, picks[i - 1] + 1, maxIndex);
                }
            }
        }
        return picks;
    }

    private static int[] EvenFallback(int segmentCount, int count)
    {
        var picks = new int[count];
        for (int i = 0; i < count; i++)
            picks[i] = Math.Min(segmentCount - 1, (int)MathF.Round(i * (segmentCount - 1) / (float)Math.Max(1, count - 1)));
        return picks;
    }

    private static int FindNearestProgress(float[] progress, float target, int minIndex, int maxIndex)
    {
        int best = minIndex;
        float bestDistance = float.MaxValue;
        for (int i = minIndex; i <= maxIndex; i++)
        {
            float distance = MathF.Abs(progress[i] - target);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }
        return best;
    }

    private static float[] BuildGapsDegrees(int count, bool bigGap,
        Func<int, int, int> nextInt, Func<float, float, float> nextFloat)
    {
        if (!bigGap)
            return BuildNormalGaps(360f, count, nextInt, nextFloat);

        int others = count - 1;
        float low = MathF.Max(MinGeneratedBigGapDegrees, 360f - MaxNormalGapDegrees * others);
        float high = MathF.Min(MaxGeneratedBigGapDegrees, 360f - MinGapDegrees * others);
        float big = high > low ? nextFloat(low, high) : Math.Clamp(low, MinGeneratedBigGapDegrees, MaxGeneratedBigGapDegrees);
        float[] normal = BuildNormalGaps(360f - big, others, nextInt, nextFloat);
        return InsertBigGap(normal, big, nextInt(0, count));
    }

    private static float[] BuildArcGapsDegrees(float totalDegrees, int gapCount, bool bigGap,
        Func<int, int, int> nextInt, Func<float, float, float> nextFloat)
    {
        if (!bigGap || gapCount < 2)
            return BuildNormalGaps(totalDegrees, gapCount, nextInt, nextFloat);

        int others = gapCount - 1;
        float low = MathF.Max(MinGeneratedBigGapDegrees, totalDegrees - MaxNormalGapDegrees * others);
        float high = MathF.Min(MaxGeneratedBigGapDegrees, totalDegrees - MinGapDegrees * others);
        if (high < MinGeneratedBigGapDegrees || low > MaxGeneratedBigGapDegrees)
            return BuildNormalGaps(totalDegrees, gapCount, nextInt, nextFloat);
        float big = high > low ? nextFloat(low, high) : low;
        float[] normal = BuildNormalGaps(totalDegrees - big, others, nextInt, nextFloat);
        return InsertBigGap(normal, big, nextInt(0, gapCount));
    }

    private static float[] InsertBigGap(float[] normal, float big, int bigIndex)
    {
        var gaps = new float[normal.Length + 1];
        int source = 0;
        for (int i = 0; i < gaps.Length; i++)
            gaps[i] = i == bigIndex ? big : normal[source++];
        return gaps;
    }

    private static float[] BuildNormalGaps(float totalDegrees, int count,
        Func<int, int, int> nextInt, Func<float, float, float> nextFloat)
    {
        var gaps = new float[count];
        float remaining = totalDegrees;
        for (int i = 0; i < count; i++)
        {
            int slotsAfter = count - i - 1;
            float low = MathF.Max(MinGapDegrees, remaining - MaxNormalGapDegrees * slotsAfter);
            float high = MathF.Min(MaxNormalGapDegrees, remaining - MinGapDegrees * slotsAfter);
            float gap = slotsAfter == 0 ? remaining : (high > low ? nextFloat(low, high) : low);
            gaps[i] = gap;
            remaining -= gap;
        }
        return gaps;
    }

    private static float AngleOf(Vector2 offset) => MathF.Atan2(offset.Y, offset.X);

    private static float WrapAngle(float angle)
    {
        while (angle > MathF.PI) angle -= MathF.PI * 2f;
        while (angle < -MathF.PI) angle += MathF.PI * 2f;
        return angle;
    }
}
