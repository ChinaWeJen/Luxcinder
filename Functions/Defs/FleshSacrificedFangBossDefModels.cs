#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Luxcinder.Functions.Defs;

public sealed class FleshSacrificedFangSkillDef
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; } = new();
}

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

    [JsonPropertyName("skills")]
    public Dictionary<string, FleshSacrificedFangSkillDef> Skills { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
