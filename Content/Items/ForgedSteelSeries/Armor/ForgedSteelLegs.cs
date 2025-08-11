using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.ForgedSteelSeries.Armor
{
    [AutoloadEquip(EquipType.Legs)]
    public class ForgedSteelLegs : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 18;
            Item.height = 18;
            Item.value = Item.sellPrice(0, 0, 5, 0);
            Item.rare = ItemRarityID.LightRed;
            Item.defense = 4;

        }
        
                     public override void AddRecipes()
        {
            // 合成表
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<ForgedSteelIngot>(), 15)
                .AddTile(ModContent.TileType<StoneBlastFurnace>())
                .Register();
        }
        
    }
}
        

