using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Common.Systems;

namespace Luxcinder.Core.Tiles;

public sealed class LuxcinderGlobalTile : GlobalTile
{
    public override bool CanKillTile(int i, int j, int type, ref bool blockDamaged)
    {
        if (NightmarePlaceCorruptionGen.BuildingBounds != Rectangle.Empty && NightmarePlaceCorruptionGen.BuildingBounds.Contains(new Point(i, j)))
            return false;
        return base.CanKillTile(i, j, type, ref blockDamaged);
    }

    public override bool CanExplode(int i, int j, int type)
    {
        if (NightmarePlaceCorruptionGen.BuildingBounds != Rectangle.Empty && NightmarePlaceCorruptionGen.BuildingBounds.Contains(new Point(i, j)))
            return false;
        if (LuxTileSets.UnbreakableBuilding[type])
            return false;

        return base.CanExplode(i, j, type);
    }
}
