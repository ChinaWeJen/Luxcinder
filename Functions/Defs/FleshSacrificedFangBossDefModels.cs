#nullable enable
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Luxcinder.Functions.Defs;

public sealed class FleshSacrificedFangBossDefFile
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("id")]
    public string Id { get; set; } = "FleshSacrificedFang";

    [JsonPropertyName("phase2HpPct")]
    public float Phase2HpPct { get; set; } = 0.70f;

    [JsonPropertyName("enragedHpPct")]
    public float EnragedHpPct { get; set; } = 0.35f;

    [JsonPropertyName("chaseSpeedFactors")]
    public Dictionary<string, float> ChaseSpeedFactors { get; set; } = new()
    {
        ["normal"] = 1.00f,
        ["fast"] = 1.45f,
        ["slow"] = 0.75f,
    };

    [JsonPropertyName("sprayDefaultIntervalTicks")]
    public int SprayDefaultIntervalTicks { get; set; } = 4;
}

