using Terraria.ModLoader;

namespace Luxcinder.Core;

internal static class LuxUnbreakableBuilding
{
    /// <summary>
    /// 把一个 <see cref="ModTile"/> 标记为“不可破坏建筑”。
    /// <para>效果：</para>
    /// <para>- 记录到 <see cref="LuxTileSets.UnbreakableBuilding"/></para>
    /// <para>- 设置 <c>MinPick</c> 到极高门槛，让正常镐挖不动</para>
    /// <para>- 设置 <c>MineResist</c>，控制挖掘耗时（仅在能挖时生效）</para>
    /// </summary>
    public static void Mark(ModTile tile, float mineResist = 10f)
    {
        LuxTileSets.UnbreakableBuilding[tile.Type] = true;
        tile.MinPick = LuxDebugConstants.UnbreakableBuildingMinPickPower;
        tile.MineResist = mineResist;
    }
}
