#nullable enable
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Luxcinder.Functions.Flow;

public sealed class FlowTargetsFile
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("npcs")]
    public List<FlowNpcTarget>? Npcs { get; set; }
}

public sealed class FlowNpcTarget
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("defaultPortrait")]
    public string? DefaultPortrait { get; set; }

    [JsonPropertyName("defaultPresenter")]
    public string? DefaultPresenter { get; set; }

    [JsonPropertyName("defaultProfile")]
    public string? DefaultProfile { get; set; }
}

