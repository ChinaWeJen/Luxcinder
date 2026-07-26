#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class AncientDeepLightPortalSounds
{
    private const string RepairSoundPath =
        "Luxcinder/Assets/Sounds/Building/AncientDeepLightPortal/PortalRepairSoundEffect";
    private const string ActivationSoundPath =
        "Luxcinder/Assets/Sounds/Building/AncientDeepLightPortal/PortalActivationSoundEffect";
    private const string MaskStartSoundPath =
        "Luxcinder/Assets/Sounds/Building/AncientDeepLightPortal/MaskStartSound";
    private const string AmbientSoundPath =
        "Luxcinder/Assets/Sounds/Building/AncientDeepLightPortal/PortalAmbient";

    private static readonly SoundStyle RepairSound = new(RepairSoundPath);
    private static readonly SoundStyle ActivationSound = new(ActivationSoundPath);
    private static readonly SoundStyle MaskStartSound = new(MaskStartSoundPath);
    internal static readonly SoundStyle AmbientSound = new(AmbientSoundPath)
    {
        Volume = 0.62f,
        IsLooped = true,
        MaxInstances = 1,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    public static void PlayRepair(Point topLeft)
    {
        Play(RepairSound, topLeft);
    }

    public static void PlayActivation(Point topLeft)
    {
        Play(ActivationSound, topLeft);
    }

    public static void PlayMaskStart(Point topLeft)
    {
        Play(MaskStartSound, topLeft);
    }

    private static void Play(SoundStyle sound, Point topLeft)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        Vector2 soundPosition = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
        SoundEngine.PlaySound(sound, soundPosition);
    }
}
