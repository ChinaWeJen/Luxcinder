using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Common.Systems;

namespace Luxcinder.Core.Tiles;

public sealed class LuxcinderGlobalWall : GlobalWall
{
    public override bool CanExplode(int i, int j, int type)
    {
        if (NightmarePlaceCorruptionGen.BuildingBounds != Rectangle.Empty && NightmarePlaceCorruptionGen.BuildingBounds.Contains(new Point(i, j)))
            return false;
        return base.CanExplode(i, j, type);
    }

    public override void KillWall(int i, int j, int type, ref bool fail)
    {
        if (NightmarePlaceCorruptionGen.BuildingBounds != Rectangle.Empty && NightmarePlaceCorruptionGen.BuildingBounds.Contains(new Point(i, j)))
            fail = true;
    }
}
