#nullable enable
using System;
using System.Collections.Generic;

namespace Luxcinder.Functions.Features.MemoryExchange;

public static class MemoryExchangeRegistry
{
    private static readonly Dictionary<string, MemoryExchangeDefinition> Definitions = new(StringComparer.Ordinal);

    public static IEnumerable<MemoryExchangeDefinition> All => Definitions.Values;

    public static void Register(MemoryExchangeDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (string.IsNullOrWhiteSpace(definition.Id))
            throw new ArgumentException("Memory exchange id cannot be empty.", nameof(definition));
        if (!Definitions.TryAdd(definition.Id, definition))
            throw new InvalidOperationException($"Memory exchange '{definition.Id}' is already registered.");
    }

    public static bool TryGet(string id, out MemoryExchangeDefinition definition)
        => Definitions.TryGetValue(id, out definition!);

    internal static void Clear() => Definitions.Clear();
}
