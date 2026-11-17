using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

/// <summary>19×12 的古罗马遗迹大门。</summary>
public sealed class AncientRomanGate : StoryRuinsTile
{
    public override string Texture => "Luxcinder/Content/Tiles/Building/StoryRuins/AncientRomanGate/AncientRomanGate";

    public const int TileWidth = 19;
    public const int TileHeight = 12;

    protected override int BuildingWidth => TileWidth;
    protected override int BuildingHeight => TileHeight;
    protected override Color MapColor => new(122, 112, 96);

    public override ushort GetMapOption(int i, int j)
        => RuinsRestorationWorldSystem.IsTileLocked(i, j, Type) ? (ushort)0 : (ushort)1;
}
