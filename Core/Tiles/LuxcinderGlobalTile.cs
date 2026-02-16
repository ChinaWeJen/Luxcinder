using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Core.Tiles;

public sealed class LuxcinderGlobalTile : GlobalTile
{
    public override bool CanExplode(int i, int j, int type)
    {
        if (LuxTileSets.UnbreakableBuilding[type])
            return false;

        return base.CanExplode(i, j, type);
    }
}
