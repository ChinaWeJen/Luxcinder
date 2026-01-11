#nullable enable
using System;
using System.Collections.Generic;

namespace Luxcinder.Functions.Flow.Scripting;

public sealed record LuxFlowV2ValidationProfile(
    IReadOnlyCollection<string> AllowedActions,
    IReadOnlyDictionary<string, string> ActionAliases,
    IReadOnlyCollection<string> AllowedRichTextFunctions
)
{
    public static LuxFlowV2ValidationProfile Empty { get; } =
        new(Array.Empty<string>(), new Dictionary<string, string>(), Array.Empty<string>());

    public static LuxFlowV2ValidationProfile From(
        IEnumerable<string>? allowedActions,
        IReadOnlyDictionary<string, string>? actionAliases,
        IEnumerable<string>? allowedRichTextFunctions
    )
    {
        var actions = new List<string>();
        if (allowedActions != null)
        {
            foreach (string s in allowedActions)
            {
                if (!string.IsNullOrWhiteSpace(s))
                    actions.Add(s.Trim());
            }
        }

        var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (actionAliases != null)
        {
            foreach ((string k, string v) in actionAliases)
            {
                if (!string.IsNullOrWhiteSpace(k) && !string.IsNullOrWhiteSpace(v))
                    aliases[k.Trim()] = v.Trim();
            }
        }

        var funcs = new List<string>();
        if (allowedRichTextFunctions != null)
        {
            foreach (string s in allowedRichTextFunctions)
            {
                if (!string.IsNullOrWhiteSpace(s))
                    funcs.Add(s.Trim());
            }
        }

        return new LuxFlowV2ValidationProfile(actions, aliases, funcs);
    }
}
