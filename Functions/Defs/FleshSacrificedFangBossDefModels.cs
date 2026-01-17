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
    public float Phase2HpPct { get; set; } = 0.50f;

    [JsonPropertyName("chaseSpeedFactors")]
    public Dictionary<string, float> ChaseSpeedFactors { get; set; } = new()
    {
        ["normal"] = 1.00f,
        ["fast"] = 1.45f,
        ["slow"] = 0.75f,
    };

    [JsonPropertyName("sprayDefaultIntervalTicks")]
    public int SprayDefaultIntervalTicks { get; set; } = 4;

    [JsonPropertyName("bubbles")]
    public FleshSacrificedFangBubblesDef Bubbles { get; set; } = new();

    [JsonPropertyName("skills")]
    public Dictionary<string, FleshSacrificedFangSkillDef> Skills { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class FleshSacrificedFangBubblesDef
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("cooldownTicks")]
    public int CooldownTicks { get; set; } = 60 * 10;

    [JsonPropertyName("maxAt100Pct")]
    public int MaxAt100Pct { get; set; } = 1;

    [JsonPropertyName("maxAt50Pct")]
    public int MaxAt50Pct { get; set; } = 2;

    [JsonPropertyName("maxAt25Pct")]
    public int MaxAt25Pct { get; set; } = 3;

    [JsonPropertyName("explosionRadiusTiles")]
    public float ExplosionRadiusTiles { get; set; } = 6f;

    [JsonPropertyName("explosionDamage")]
    public int ExplosionDamage { get; set; } = 45;

    [JsonPropertyName("ichorBuffSeconds")]
    public int IchorBuffSeconds { get; set; } = 6;

    [JsonPropertyName("speedFactor")]
    public float SpeedFactor { get; set; } = 0.012f;

    [JsonPropertyName("minSpeed")]
    public float MinSpeed { get; set; } = 1.2f;

    [JsonPropertyName("maxSpeed")]
    public float MaxSpeed { get; set; } = 10.0f;
}
