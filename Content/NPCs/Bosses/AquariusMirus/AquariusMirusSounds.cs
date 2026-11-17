using Terraria.Audio;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

internal static class AquariusMirusSounds
{
    private const string Root = "Luxcinder/Assets/Sounds/Boss/AquariusMirus/";

    internal static readonly SoundStyle LaserLoop = new(Root + "ContinuousLaser")
    {
        Volume = 0.60f,
        IsLooped = true,
        MaxInstances = 1,
        SoundLimitBehavior = SoundLimitBehavior.IgnoreNew,
        PauseBehavior = PauseBehavior.PauseWithGame
    };

    internal static readonly SoundStyle Shockwave = new(Root + "Shockwave")
    {
        Volume = 1.0f,
        IsLooped = false,
        MaxInstances = 1,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest,
        PauseBehavior = PauseBehavior.PauseWithGame
    };
}
