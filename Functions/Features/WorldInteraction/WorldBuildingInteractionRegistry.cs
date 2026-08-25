using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Functions.Features.WorldInteraction;

public sealed class WorldBuildingInteractionDefinition
{
    public required int TileType { get; init; }
    public required int WidthTiles { get; init; }
    public required int HeightTiles { get; init; }
    public required Func<int, int, Point?> ResolveTopLeft { get; init; }
    public float HoverDelaySeconds { get; init; } = 2f;
    public float InteractionRangePixels { get; init; } = 720f;
    public float HighlightStrength { get; init; } = 0.22f;

    public Rectangle GetWorldBounds(Point topLeft)
        => new(topLeft.X * 16, topLeft.Y * 16, WidthTiles * 16, HeightTiles * 16);
}

public static class WorldBuildingInteractionRegistry
{
    private static readonly Dictionary<int, WorldBuildingInteractionDefinition> Definitions = new();

    public static void Register(WorldBuildingInteractionDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Definitions[definition.TileType] = definition;
    }

    internal static bool TryGet(int tileType, out WorldBuildingInteractionDefinition definition)
        => Definitions.TryGetValue(tileType, out definition!);

    internal static void Clear() => Definitions.Clear();
}
