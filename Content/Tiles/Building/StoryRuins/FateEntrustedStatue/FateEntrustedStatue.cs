using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

/// <summary>19×9 的命运托付者雕像。</summary>
public sealed class FateEntrustedStatue : StoryRuinsTile
{
    public override string Texture => "Luxcinder/Content/Tiles/Building/StoryRuins/FateEntrustedStatue/FateEntrustedStatue";

    public const int TileWidth = 19;
    public const int TileHeight = 9;

    protected override int BuildingWidth => TileWidth;
    protected override int BuildingHeight => TileHeight;
    protected override Color MapColor => new(132, 124, 116);

    public override ushort GetMapOption(int i, int j)
        => RuinsRestorationWorldSystem.IsTileLocked(i, j, Type) ? (ushort)0 : (ushort)1;
}
