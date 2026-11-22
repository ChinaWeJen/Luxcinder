#if !LUXCINDER_PRODUCTION
using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;

namespace Luxcinder.DevelopmentBridge;

internal static class BuildingTestArea
{
    private readonly record struct Cell(TileTypeData Type, WallTypeData Wall, LiquidData Liquid,
        TileWallWireStateData State, TileWallBrightnessInvisibilityData Coating)
    {
        internal static Cell Read(Tile tile) => new(tile.Get<TileTypeData>(), tile.Get<WallTypeData>(), tile.Get<LiquidData>(),
            tile.Get<TileWallWireStateData>(), tile.Get<TileWallBrightnessInvisibilityData>());
        internal void Write(Tile tile)
        {
            tile.Get<TileTypeData>() = Type; tile.Get<WallTypeData>() = Wall; tile.Get<LiquidData>() = Liquid;
            tile.Get<TileWallWireStateData>() = State; tile.Get<TileWallBrightnessInvisibilityData>() = Coating;
        }
    }
    private static Cell[,] _tiles;
    private static Rectangle _bounds;
    internal static Point Origin { get; private set; }
    internal static Rectangle Bounds => _bounds;
    internal static bool Active => _tiles != null;
    internal static string Status => Active ? $"测试区：({Origin.X}, {Origin.Y}) {_bounds.Width - 4}×{_bounds.Height - 5}，本次世界会话有效" : "未设置测试区";
    internal static void Capture(int x, int y, int width, int height)
    {
        if (Active) throw new InvalidOperationException("请先恢复已有测试区。");
        if (width <= 0 || height <= 0 || x < 2 || y < 2 || (long)x + width + 2 >= Main.tile.Width
            || (long)y + height + 3 >= Main.tile.Height) throw new ArgumentException("测试区超出世界边界。");
        if (width * (long)height > 262144) throw new InvalidOperationException("测试建筑超过 262144 格，请使用普通放置。");
        _bounds = new Rectangle(x - 2, y - 2, width + 4, height + 5);
        if (TileEntity.ByPosition.Keys.Any(p => _bounds.Contains(p.X, p.Y))
            || Main.chest.Any(c => c != null && _bounds.Contains(c.x, c.y))
            || Main.sign.Any(s => s != null && _bounds.Contains(s.x, s.y)))
            throw new InvalidOperationException("测试区边界有箱子、告示牌或实体，请换位置。");
        var snapshot = new Cell[_bounds.Width, _bounds.Height];
        for (int i = 0; i < _bounds.Width; i++)
        for (int j = 0; j < _bounds.Height; j++)
            snapshot[i, j] = Cell.Read(Main.tile[_bounds.X + i, _bounds.Y + j]);
        Origin = new Point(x, y);
        _tiles = snapshot;
    }
    internal static void Restore()
    {
        if (!Active) throw new InvalidOperationException("当前会话没有测试区。");
        // Only explicitly reserved cells are restored; no world-wide reset or item drops.
        foreach (var pair in TileEntity.ByPosition.Where(p => _bounds.Contains(p.Key.X, p.Key.Y)).ToArray())
        { TileEntity.ByPosition.Remove(pair.Key); TileEntity.ByID.Remove(pair.Value.ID); }
        for (int i = 0; i < Main.chest.Length; i++)
            if (Main.chest[i] is { } chest && _bounds.Contains(chest.x, chest.y)) Main.chest[i] = null;
        for (int i = 0; i < Main.sign.Length; i++)
            if (Main.sign[i] is { } sign && _bounds.Contains(sign.x, sign.y)) Main.sign[i] = null;
        for (int i = 0; i < _bounds.Width; i++)
        for (int j = 0; j < _bounds.Height; j++) _tiles[i, j].Write(Main.tile[_bounds.X + i, _bounds.Y + j]);
        Forget();
    }
    internal static void Forget() { _tiles = null; _bounds = default; }
}
#endif
