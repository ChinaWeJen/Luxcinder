using Terraria;

namespace Luxcinder.Content.World.FangCrimson;

/// <summary>A value snapshot; a default Tile is a handle to world tile zero, not independent storage.</summary>
internal readonly struct FangArenaTileSnapshot
{
    private readonly TileTypeData type;
    private readonly WallTypeData wall;
    private readonly TileWallWireStateData state;
    private readonly LiquidData liquid;
    private readonly TileWallBrightnessInvisibilityData coating;
    internal bool HasTile => state.HasTile;
    internal ushort TileType => type.Type;

    internal FangArenaTileSnapshot(Tile tile)
    {
        type = tile.Get<TileTypeData>();
        wall = tile.Get<WallTypeData>();
        state = tile.Get<TileWallWireStateData>();
        liquid = tile.Get<LiquidData>();
        coating = tile.Get<TileWallBrightnessInvisibilityData>();
    }

    internal void Restore(Tile tile)
    {
        tile.Get<TileTypeData>() = type;
        tile.Get<WallTypeData>() = wall;
        tile.Get<TileWallWireStateData>() = state;
        tile.Get<LiquidData>() = liquid;
        tile.Get<TileWallBrightnessInvisibilityData>() = coating;
    }

    internal static void ClearNativeData(Tile tile)
    {
        // Temporary reservation must leave other mods' ITileData untouched for rollback.
        tile.Get<TileTypeData>() = default;
        tile.Get<WallTypeData>() = default;
        tile.Get<TileWallWireStateData>() = default;
        tile.Get<LiquidData>() = default;
        tile.Get<TileWallBrightnessInvisibilityData>() = default;
    }
}
