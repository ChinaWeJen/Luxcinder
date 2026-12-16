using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Systems;

namespace Luxcinder.Core.Tiles;

public sealed class LuxcinderGlobalTile : GlobalTile
{
    public override bool CanKillTile(int i, int j, int type, ref bool blockDamaged)
    {
        // 死亡掉落的墓碑是玩家自己的东西，不在场地蓝图里，任何情况下都得能挖掉。
        if (type == TileID.Tombstones)
            return true;
        if (NightmarePlaceCorruptionGen.IsProtectedTile(i, j))
            return false;
        return base.CanKillTile(i, j, type, ref blockDamaged);
    }

    public override bool CanExplode(int i, int j, int type)
    {
        if (type == TileID.Tombstones)
            return true;
        if (NightmarePlaceCorruptionGen.IsProtectedTile(i, j))
            return false;
        if (LuxTileSets.UnbreakableBuilding[type])
            return false;

        return base.CanExplode(i, j, type);
    }
}
