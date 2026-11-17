using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

/// <summary>34×15 的无言之海遗迹。</summary>
public sealed class SpeechlessSeaRuins : StoryRuinsTile
{
    public override string Texture => "Luxcinder/Content/Tiles/Building/StoryRuins/SpeechlessSeaRuins/SpeechlessSeaRuins";

    public const int TileWidth = 34;
    public const int TileHeight = 15;

    protected override int BuildingWidth => TileWidth;
    protected override int BuildingHeight => TileHeight;
    protected override Color MapColor => new(112, 100, 132);
    public override ushort GetMapOption(int i, int j)
        => RuinsRestorationWorldSystem.IsTileLocked(i, j, Type) ? (ushort)0 : (ushort)1;
}
