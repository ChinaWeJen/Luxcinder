#nullable enable
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Luxcinder.Functions.Flow;

public sealed class FlowProfileFile
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("presenter")]
    public FlowProfilePresenter? Presenter { get; set; }

    [JsonPropertyName("localeAliases")]
    public Dictionary<string, string>? LocaleAliases { get; set; }

    [JsonPropertyName("richText")]
    public FlowProfileRichText? RichText { get; set; }

    [JsonPropertyName("actions")]
    public FlowProfileActions? Actions { get; set; }
}

public sealed class FlowProfilePresenter
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("sinks")]
    public List<string>? Sinks { get; set; }

    [JsonPropertyName("continueFrom")]
    public string? ContinueFrom { get; set; }
}

public sealed class FlowProfileRichText
{
    [JsonPropertyName("functions")]
    public List<string>? Functions { get; set; }

    [JsonPropertyName("itemAliases")]
    public Dictionary<string, string>? ItemAliases { get; set; }
}

public sealed class FlowProfileActions
{
    [JsonPropertyName("allow")]
    public List<string>? Allow { get; set; }

    [JsonPropertyName("aliases")]
    public Dictionary<string, string>? Aliases { get; set; }
}

