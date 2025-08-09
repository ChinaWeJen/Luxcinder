using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BlackSeries.Armor
{
    [AutoloadEquip(EquipType.Legs)]
    public class BlackIronLegs : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 18;
            Item.height = 18;
            Item.value = Item.sellPrice(0, 1, 25, 0);
            Item.rare = ItemRarityID.LightRed;
            Item.defense = 5;

        }
        
                     public override void AddRecipes()
        {
            // 合成表
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<BlackIronIngot>(), 15)
                .AddIngredient(ItemID.Wood, 10)
                .AddTile(ModContent.TileType<GiantStoneBlastFurnace>())
                .Register();
        }
        
    }
}
        

