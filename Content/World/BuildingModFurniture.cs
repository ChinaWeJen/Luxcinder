using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Content.World;

internal static class BuildingModFurniture
{
    internal static int Resolve(string name) => -ModContent.Find<ModTile>(name).Type;

    internal static bool Place(int id, Point floor, int facing, int direction = 1)
    {
        int type = -id;
        var data = TileObjectData.GetTileData(type, 0);
        if (data is null) return false;
        int left = direction < 0 ? floor.X - data.Width + 1 : floor.X;
        return WorldGen.PlaceObject(left + data.Origin.X, floor.Y - data.Height + data.Origin.Y,
            type, mute: true, style: 0, random: 0, direction: facing * direction);
    }
}
