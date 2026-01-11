using System.Collections.Generic;

namespace Luxcinder.Editor.Models;

public sealed record ContentKindItem(ContentKind Kind, string Label)
{
    public static IReadOnlyList<ContentKindItem> Defaults { get; } = new[]
    {
        new ContentKindItem(ContentKind.Npcs, "NPCs"),
        new ContentKindItem(ContentKind.Items, "Items"),
        new ContentKindItem(ContentKind.Buffs, "Buffs"),
        new ContentKindItem(ContentKind.Projectiles, "Projectiles"),
        new ContentKindItem(ContentKind.Tiles, "Tiles"),
        new ContentKindItem(ContentKind.World, "World"),
        new ContentKindItem(ContentKind.Flow, "Flow"),
    };
}

