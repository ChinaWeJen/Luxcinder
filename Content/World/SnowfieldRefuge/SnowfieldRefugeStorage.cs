using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;

namespace Luxcinder.Content.World.SnowfieldRefuge;

public sealed class SnowfieldRefugeStorage : ModSystem
{
    private readonly HashSet<Point16> positions = [];

    internal void Register(Chest chest) => positions.Add(new Point16(chest.x, chest.y));
    internal bool Contains(Point16 topLeft) => positions.Contains(topLeft);

    public override void ClearWorld() => positions.Clear();

    public override void SaveWorldData(TagCompound tag)
    {
        if (positions.Count > 0)
            tag["Containers"] = positions.ToList();
    }

    public override void LoadWorldData(TagCompound tag) => positions.UnionWith(tag.GetList<Point16>("Containers"));

    public override void PostWorldLoad()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || positions.Count != 0)
            return;
        foreach (Chest chest in Main.chest)
            if (chest != null && IsOriginalFitting(chest.x, chest.y))
                Register(chest);
    }

    // Older worlds have no placement records. Identify their four alcoves by their original
    // masonry and adjacent fittings, even if the chest has been renamed, emptied or translated.
    private static bool IsOriginalFitting(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 30))
            return false;
        Tile foundation = Main.tile[x, y + 2];
        if (foundation.WallType != WallID.IceBrick || foundation.WallColor != PaintID.GrayPaint)
            return false;
        if (IsFurniture(x, y, ItemID.FrozenDresser))
            return IsFurniture(x - 16, y, ItemID.FrozenTable)
                || IsFurniture(x - 26, y + 1, ItemID.FrozenWorkBench)
                || IsFurniture(x + 5, y, ItemID.FrozenBed);
        if (!IsFurniture(x, y, ItemID.IceChest))
            return false;
        // The chest may sit up to four tiles to either side of the original three diagonal notches.
        for (int dx = -4; dx <= 4; dx++)
            if (IsNotch(x + dx + 3, y) && IsNotch(x + dx + 5, y - 1) && IsNotch(x + dx + 7, y - 2))
                return true;
        return false;
    }

    private static bool IsFurniture(int x, int y, int itemType)
    {
        Tile tile = Main.tile[x, y];
        Item item = ContentSamples.ItemsByType[itemType];
        return tile.HasTile && tile.TileType == item.createTile && TileObjectData.GetTileStyle(tile) == item.placeStyle;
    }

    private static bool IsNotch(int x, int y)
    {
        Tile tile = Main.tile[x, y];
        return tile.WallType == WallID.IceUnsafe && tile.WallColor == PaintID.ShadowPaint;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write((ushort)positions.Count);
        foreach (Point16 point in positions)
        {
            writer.Write(point.X);
            writer.Write(point.Y);
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        positions.Clear();
        int count = reader.ReadUInt16();
        for (int i = 0; i < count; i++)
            positions.Add(new Point16(reader.ReadInt16(), reader.ReadInt16()));
    }
}
