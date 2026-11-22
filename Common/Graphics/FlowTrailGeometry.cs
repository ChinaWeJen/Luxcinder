using System;
using System.Collections.Generic;
using Luxcinder.Core.Primitives.Trail;
using Microsoft.Xna.Framework;

namespace Luxcinder.Common.Graphics;

internal static class FlowTrailGeometry
{
    // History runs from newest to oldest. Stop at a discontinuity rather than
    // drawing a ribbon across a teleport or reconnecting disjoint history.
    internal static TrailDrawDate[] Build(Vector2 center, Vector2[] history, Vector2 centerOffset,
        Color color, float halfWidth, float lateralOffset, float maxGap, int sampleStride = 1)
    {
        if (history == null || history.Length < 2 || !Finite(center) || !Finite(centerOffset) ||
            !float.IsFinite(halfWidth) || halfWidth <= 0f ||
            !float.IsFinite(maxGap) || maxGap <= 0f || !float.IsFinite(lateralOffset))
            return Array.Empty<TrailDrawDate>();

        var points = new List<Vector2>(history.Length + 1) { center };
        var distances = new List<float>(history.Length + 1) { 0f };
        float total = 0f;
        foreach (Vector2 oldPosition in history)
        {
            if (oldPosition == Vector2.Zero || !Finite(oldPosition)) break;
            Vector2 point = oldPosition + centerOffset;
            float distance = Vector2.Distance(points[^1], point);
            if (!float.IsFinite(distance) || distance > maxGap) break;
            if (distance < 0.5f) continue;
            total += distance;
            points.Add(point);
            distances.Add(total);
        }
        if (points.Count < 3 || total <= 0f) return Array.Empty<TrailDrawDate>();

        sampleStride = Math.Clamp(sampleStride, 1, points.Count - 2);
        var result = new TrailDrawDate[(points.Count - 2) / sampleStride + 2];
        for (int sample = 0; sample < result.Length; sample++)
        {
            int i = Math.Min(sample * sampleStride, points.Count - 1);
            Vector2 tangent = i == 0 ? points[1] - points[0]
                : i == points.Count - 1 ? points[i] - points[i - 1]
                : points[i + 1] - points[i - 1];
            if (tangent.LengthSquared() < 0.0001f) tangent = points[i] - points[i - 1];
            tangent.Normalize();
            Vector2 normal = new(-tangent.Y, tangent.X);
            float progress = distances[i] / total;
            float taper = 1f - progress * progress * (3f - 2f * progress);
            result[sample] = new TrailDrawDate(points[i] + normal * lateralOffset * taper, color,
                new Vector2(0f, halfWidth * taper), MathF.Atan2(tangent.Y, tangent.X));
        }
        return result;
    }

    private static bool Finite(Vector2 value) => float.IsFinite(value.X) && float.IsFinite(value.Y);
}
