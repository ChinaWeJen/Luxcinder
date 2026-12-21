using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace Luxcinder.Configs;

public sealed class LuxcinderWorldGenConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ServerSide;

    public static LuxcinderWorldGenConfig Instance => ModContent.GetInstance<LuxcinderWorldGenConfig>();

    [Header("WorldGen")]
    [DefaultValue(true)]
    public bool EnableOlympusRange { get; set; } = true;

    [DefaultValue(1f)]
    [Range(0.6f, 1.6f)]
    [Increment(0.05f)]
    [DrawTicks]
    public float OlympusRangeScale { get; set; } = 1f;

    [Header("CrossingEncounters")]
    [DefaultValue(false)]
    public bool UseConnectedOlympusWithLegacySaves { get; set; }

    [DefaultValue(35)]
    [Range(0, 100)]
    public int CrossingEncounterChance { get; set; } = 35;

    [DefaultValue(4)]
    [Range(0, 60)]
    public int CrossingEncounterCooldownMinutes { get; set; } = 4;
}

