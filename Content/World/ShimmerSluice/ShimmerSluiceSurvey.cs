using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.ShimmerSluice;

// Prefix counts let many candidate cave connections share the same terrain survey.
internal sealed class ShimmerSluiceSurvey
{
    private readonly Rectangle _area;
    private readonly int[,] _blocked, _water;
    private readonly bool[] _anyTile = new bool[Main.tileSolid.Length];

    internal ShimmerSluiceSurvey(Rectangle area)
    {
        _area = area;
        _blocked = new int[area.Width, area.Height + 1];
        _water = new int[area.Width, area.Height + 1];
        Array.Fill(_anyTile, true);
        bool[] natural = (bool[])TileID.Sets.GeneralPlacementTiles.Clone();
        for (int i = 0; i < natural.Length; i++)
        {
            bool scenery = Main.tileCut[i] || TileID.Sets.BreakableWhenPlacing[i] || TileID.Sets.IsATreeTrunk[i] ||
                i is TileID.Stalactite or TileID.SmallPiles or TileID.Pots or TileID.ExposedGems or TileID.WaterDrip;
            natural[i] = i < TileID.Count && (scenery || !Main.tileFrameImportant[i] && (natural[i] || i == TileID.MushroomGrass));
        }
        for (int x = 0; x < area.Width; x++)
        for (int y = 0; y < area.Height; y++)
        {
            Tile tile = Main.tile[x + area.X, y + area.Y];
            bool blocked = tile.HasTile && !natural[tile.TileType] || tile.WallType >= WallID.Count ||
                Main.wallDungeon[tile.WallType] || Main.wallHouse[tile.WallType] ||
                tile.RedWire || tile.BlueWire || tile.GreenWire || tile.YellowWire || tile.HasActuator ||
                tile.LiquidAmount > 0 && tile.LiquidType != LiquidID.Water;
            _blocked[x, y + 1] = _blocked[x, y] + (blocked ? 1 : 0);
            _water[x, y + 1] = _water[x, y] + (tile.LiquidAmount > 0 ? 1 : 0);
        }
    }

    internal bool Clear(int worldX, int top, int bottom, bool dry)
    {
        int x = worldX - _area.X, y = top - _area.Y, end = bottom + 1 - _area.Y;
        return (uint)x < _area.Width && y >= 0 && end <= _area.Height &&
            _blocked[x, end] == _blocked[x, y] && (!dry || _water[x, end] == _water[x, y]);
    }

    internal bool Unreserved(Rectangle area) => GenVars.structures.CanPlace(area, _anyTile, 1);
}
