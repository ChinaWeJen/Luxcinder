#nullable enable
using System.Text.Json.Serialization;

namespace Luxcinder.Functions.Defs;

public sealed class NpcDefFile
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("script")]
    public string? Script { get; set; }

    [JsonPropertyName("defaultPortrait")]
    public string? DefaultPortrait { get; set; }

    [JsonPropertyName("alsoToTerraChat")]
    public bool AlsoToTerraChat { get; set; } = false;
}

