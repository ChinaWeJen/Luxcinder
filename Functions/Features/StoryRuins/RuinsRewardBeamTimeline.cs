namespace Luxcinder.Content.Tiles.Building.StoryRuins;

internal static class RuinsRewardBeamTimeline
{
    internal const int StartTick = 120;
    internal const int ImpactTick = 156;
    internal const int FadeStartTick = 200;
    internal const int EndTick = 248;
    internal const int RewardTick = 260;

    internal static float Descent(int tick)
        => System.Math.Clamp((tick - StartTick) / (float)(ImpactTick - StartTick), 0, 1);

    internal static float Glow(int tick)
    {
        if (tick <= StartTick || tick >= EndTick) return 0;
        float fadeIn = System.Math.Clamp((tick - StartTick) / 8f, 0, 1);
        float fadeOut = System.Math.Clamp((EndTick - tick) / (float)(EndTick - FadeStartTick), 0, 1);
        return fadeIn * fadeOut;
    }
}
