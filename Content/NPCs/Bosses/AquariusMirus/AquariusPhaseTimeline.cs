using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

internal static class AquariusPhaseTimeline
{
    internal const int Arrival = 90;
    internal const int FlameEnd = 180;
    internal const int TridentLaunch = 216;
    internal const int ReturnStart = TridentLaunch + GloomSeaTridentTimeline.DeployEnd + 12;
    internal const int End = ReturnStart + 90;
    internal static float Smooth(float value) => GloomSeaTridentTimeline.Smooth(value);
    internal static float FlameOpacity(float tick) => Smooth((tick - Arrival) / 18f) * (1f - Smooth((tick - FlameEnd + 12) / 12f));
    internal static float ConeHalfWidth(float progress, float buildingWidth) => MathHelper.Lerp(7f, buildingWidth * .5f, Math.Clamp(progress, 0f, 1f));
    internal static float CameraWeight(float tick) => Smooth(tick / 36f) * (1f - Smooth((tick - ReturnStart) / (End - ReturnStart)));
    internal static Vector2 RuinHover(Vector2 origin, float height) => origin - new Vector2(0f, Math.Max(420f, height + 160f));
}
