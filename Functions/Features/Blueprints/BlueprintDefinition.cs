using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Blueprints;

public sealed class BlueprintDefinition
{
    public required string Id { get; init; }
    public required int TileType { get; init; }
    public required int WidthTiles { get; init; }
    public required int HeightTiles { get; init; }
    public Color ThemeColor { get; init; } = new Color(169, 140, 255);
    public int TileFrameStridePixels { get; init; } = 18;
    public int AnimationFrameHeightPixels { get; init; }
    public int FrameStartXPixels { get; init; }
    public int FrameStartYPixels { get; init; }
    public int PreviewFrameIndex { get; init; }
    public string DisplayNameKey { get; init; } = string.Empty;
    public string DescriptionKey { get; init; } = string.Empty;
    public IBlueprintBuildAction BuildAction { get; init; } = FoundationBlueprintBuildAction.Instance;
    public Func<Player, bool> BuildCondition { get; init; }
    public Action<Point> OnBuilt { get; init; }

    public bool CanBuild(Player player) => BuildCondition?.Invoke(player) ?? true;

    public void NotifyBuilt(Point origin) => OnBuilt?.Invoke(origin);

    public BlueprintBuildEvaluation EvaluateBuild(Player player)
        => BuildAction.Evaluate(this, player);

    public string GetDisplayName()
    {
        if (!string.IsNullOrWhiteSpace(DisplayNameKey))
        {
            string value = Language.GetTextValue(DisplayNameKey);
            if (!string.IsNullOrWhiteSpace(value) &&
                !string.Equals(value, DisplayNameKey, StringComparison.Ordinal))
            {
                return value;
            }
        }

        if (TileType > 0)
        {
            ModTile tile = ModContent.GetModTile(TileType);
            if (tile != null && !string.IsNullOrWhiteSpace(tile.Name))
                return tile.Name;
        }

        return Id;
    }

    public string GetDescription()
    {
        if (!string.IsNullOrWhiteSpace(DescriptionKey))
        {
            string value = Language.GetTextValue(DescriptionKey);
            if (!string.IsNullOrWhiteSpace(value) &&
                !string.Equals(value, DescriptionKey, StringComparison.Ordinal))
            {
                return value;
            }
        }

        return GetDisplayName();
    }

    public int GetFrameStridePixels() => TileFrameStridePixels > 0 ? TileFrameStridePixels : 16;

    public int GetFrameHeightPixels()
    {
        int stride = GetFrameStridePixels();
        return AnimationFrameHeightPixels > 0 ? AnimationFrameHeightPixels : HeightTiles * stride;
    }
}
