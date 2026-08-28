using Terraria.Audio;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

internal static class NightmaresNucleusSounds
{
    private const string Root = "Luxcinder/Assets/Sounds/Boss/NightmaresNucleus/";

    internal static readonly SoundStyle Ambience = new(Root + "NightmareAmbience")
    {
        Volume = 0.38f,
        IsLooped = true,
        MaxInstances = 1,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    internal static readonly SoundStyle LaserFire = new(Root + "LaserFire")
    {
        Volume = 0.90f,
        PitchVariance = 0.04f,
        MaxInstances = 2,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    internal static readonly SoundStyle LaserLoop = new(Root + "LaserLoop")
    {
        Volume = 0.62f,
        IsLooped = true,
        MaxInstances = 1,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    internal static readonly SoundStyle Roar = new(Root + "NucleusRoar")
    {
        Volume = 1f,
        MaxInstances = 1,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    internal static readonly SoundStyle Shriek = new(Root + "NucleusRoar")
    {
        Volume = 0.9f,
        Pitch = 0.45f,
        MaxInstances = 1,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    internal static readonly SoundStyle LidStrain = new("Luxcinder/Assets/Sounds/LightEclipseEyeSounds/Rumble")
    {
        Volume = 0.45f,
        PitchVariance = 0.1f,
        MaxInstances = 2,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    internal static readonly SoundStyle Hit = new(Root + "NucleusHit")
    {
        Volume = 0.72f,
        PitchVariance = 0.08f,
        MaxInstances = 4,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    internal static readonly SoundStyle Death = new(Root + "NightmareCoreDie");
}
