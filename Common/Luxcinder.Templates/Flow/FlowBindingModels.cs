#nullable enable
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Luxcinder.Templates.Flow;

public sealed class FlowBindingFile
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("target")]
    public FlowBindingTarget? Target { get; set; }

    [JsonPropertyName("bindings")]
    public List<FlowBinding>? Bindings { get; set; }
}

public sealed class FlowBindingTarget
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;
}

public sealed class FlowBinding
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("trigger")]
    public FlowBindingTrigger? Trigger { get; set; }

    [JsonPropertyName("entry")]
    public FlowBindingEntry? Entry { get; set; }

    [JsonPropertyName("presenter")]
    public FlowBindingPresenter? Presenter { get; set; }

    [JsonPropertyName("priority")]
    public int Priority { get; set; } = 0;

    [JsonPropertyName("when")]
    public string? When { get; set; }
}

public sealed class FlowBindingTrigger
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;
}

public sealed class FlowBindingEntry
{
    [JsonPropertyName("script")]
    public string Script { get; set; } = string.Empty;

    [JsonPropertyName("label")]
    public string Label { get; set; } = "start";
}

public sealed class FlowBindingPresenter
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("profile")]
    public string? Profile { get; set; }

    [JsonPropertyName("defaultPortrait")]
    public string? DefaultPortrait { get; set; }
}

