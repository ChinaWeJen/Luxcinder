using System;
using System.Collections.Generic;

namespace Luxcinder.Functions.Features.Blueprints;

public static class BlueprintRegistry
{
    private static readonly Dictionary<string, BlueprintDefinition> Definitions =
        new(StringComparer.Ordinal);

    public static IEnumerable<BlueprintDefinition> All => Definitions.Values;
    public static int Revision { get; private set; }

    public static void Register(BlueprintDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (string.IsNullOrWhiteSpace(definition.Id))
            throw new ArgumentException("Blueprint id cannot be empty.", nameof(definition));
        if (definition.TileType <= 0)
            throw new ArgumentException($"Blueprint '{definition.Id}' has an invalid tile type.", nameof(definition));
        if (definition.WidthTiles <= 0 || definition.HeightTiles <= 0)
            throw new ArgumentException($"Blueprint '{definition.Id}' has invalid dimensions.", nameof(definition));

        if (!Definitions.TryAdd(definition.Id, definition))
            throw new InvalidOperationException($"Blueprint '{definition.Id}' is already registered.");

        Revision++;
    }

    public static bool TryGet(string id, out BlueprintDefinition definition)
    {
        definition = null;
        return !string.IsNullOrWhiteSpace(id) && Definitions.TryGetValue(id, out definition);
    }

    internal static void Clear()
    {
        Definitions.Clear();
        Revision++;
    }
}
