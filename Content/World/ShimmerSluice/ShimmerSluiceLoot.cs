using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.World.ShimmerSluice;

internal static class ShimmerSluiceLoot
{
    private static readonly int[] StoreAccessories = [ItemID.Radar, ItemID.Aglet, ItemID.ClimbingClaws];

    internal static int PlaceChests(ShimmerSluiceLayout site)
    {
        int copper = WorldGen.SavedOreTiers.Copper == TileID.Tin ? ItemID.TinOre : ItemID.CopperOre;
        int iron = WorldGen.SavedOreTiers.Iron == TileID.Lead ? ItemID.LeadOre : ItemID.IronOre;
        int silver = WorldGen.SavedOreTiers.Silver == TileID.Tungsten ? ItemID.TungstenOre : ItemID.SilverOre;

        int storeAccessory = StoreAccessories[WorldGen.genRand.Next(StoreAccessories.Length)];
        bool storePlaced = PlaceChest(site, ShimmerSluiceLayout.StoreChestX, ShimmerSluiceLayout.StoreFloor,
            copper, 10, 18, iron, 6, 12, storeAccessory);

        int upperChoice = storePlaced && storeAccessory == ItemID.ClimbingClaws ? 2 : 3;
        int archiveAccessory = WorldGen.genRand.Next(upperChoice) switch
        {
            0 => ItemID.BandofRegeneration,
            1 => ItemID.ShoeSpikes,
            _ => ItemID.ClimbingClaws
        };
        bool archivePlaced = PlaceChest(site, ShimmerSluiceLayout.ArchiveChestX, ShimmerSluiceLayout.ArchiveFloor,
            iron, 12, 20, silver, 5, 10, archiveAccessory);

        return (storePlaced ? 1 : 0) + (archivePlaced ? 1 : 0);
    }

    private static bool PlaceChest(ShimmerSluiceLayout site, int x, int floor,
        int firstOre, int firstMin, int firstMax, int secondOre, int secondMin, int secondMax, int accessory)
    {
        // PlaceChest takes the left column and the bottom row of the 2×2 container.
        var bottomLeft = site.ToWorld(site.Inward == 1 ? x : x + 1, floor - 1);
        int index = WorldGen.PlaceChest(bottomLeft.X, bottomLeft.Y, TileID.Containers, style: 0);
        if (index < 0 || Main.chest[index] is not { } chest)
            return false;

        chest.item[0].SetDefaults(firstOre);
        chest.item[0].stack = WorldGen.genRand.Next(firstMin, firstMax + 1);
        chest.item[1].SetDefaults(secondOre);
        chest.item[1].stack = WorldGen.genRand.Next(secondMin, secondMax + 1);
        chest.item[2].SetDefaults(accessory);
        return true;
    }
}
