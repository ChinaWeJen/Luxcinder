#nullable enable
namespace Luxcinder.Systems.World;

/// <summary>
/// 世界标记的统一入口：避免散落字符串导致的错拼/文档不同步。
/// </summary>
public static class LuxWorldFlags
{
    public const string DeepLightTowerPlaced = "deepLightTowerPlaced";
    public const string DownedNightmareCore = "downedNightmareCore";
    public const string PortalRepaired = "portalRepaired";
    public const string StrangeStoneDefeated = "strangeStoneDefeated";

    public const string DownedFrostBitingWorm = "downedFrostBitingWorm";
    public const string DownedEndDemon = "downedEndDemon";
    public const string DownedFleshSacrificedFang = "downedFleshSacrificedFang";
    public const string DownedGoddessDimLight = "downedGoddessDimLight";
    public const string DownedLightEclipseEye = "downedLightEclipseEye";
    public const string DownedSolarChariot = "downedSolarChariot";

    public static bool TryGetValue(string flagName, out bool value)
    {
        value = false;
        if (string.IsNullOrWhiteSpace(flagName))
            return false;

        switch (flagName)
        {
            case DeepLightTowerPlaced:
                value = LuxcinderWorld.deepLightTowerPlaced;
                return true;
            case DownedNightmareCore:
                value = LuxcinderWorld.downedNightmareCore;
                return true;
            case PortalRepaired:
                value = LuxcinderWorld.portalRepaired;
                return true;
            case StrangeStoneDefeated:
                value = LuxcinderWorld.strangeStoneDefeated;
                return true;

            case DownedFrostBitingWorm:
                value = LuxcinderWorld.downedFrostBitingWorm;
                return true;
            case DownedEndDemon:
                value = LuxcinderWorld.downedEndDemon;
                return true;
            case DownedFleshSacrificedFang:
                value = LuxcinderWorld.downedFleshSacrificedFang;
                return true;
            case DownedGoddessDimLight:
                value = LuxcinderWorld.downedGoddessDimLight;
                return true;
            case DownedLightEclipseEye:
                value = LuxcinderWorld.downedLightEclipseEye;
                return true;
            case DownedSolarChariot:
                value = LuxcinderWorld.downedSolarChariot;
                return true;
        }

        return false;
    }
}
