using Terraria.ID;

namespace Luxcinder.Core;

internal static class LuxTileSets
{
    /// <summary>
    /// 标记：该 Tile 属于“不可破坏建筑”。
    /// <para>用途：</para>
    /// <para>- 在 <see cref="Core.Tiles.LuxcinderGlobalTile"/> 中阻止爆炸破坏</para>
    /// <para>- 配合 <c>MinPick = LuxDebugConstants.UnbreakableBuildingMinPickPower</c> 仅允许调试镐破坏</para>
    /// </summary>
    public static readonly bool[] UnbreakableBuilding = TileID.Sets.Factory.CreateBoolSet();
}
