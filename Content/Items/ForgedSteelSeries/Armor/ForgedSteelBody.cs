using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.ForgedSteelSeries.Armor
{
    [AutoloadEquip(EquipType.Body)]
    public class ForgedSteelBody : ModItem
    {
        public override void SetStaticDefaults()
        {
            // 强制胸甲图层置顶
        }


        public override void SetDefaults()
        {
            Item.width = 18;
            Item.height = 18;
            Item.value = Item.sellPrice(0, 0, 5, 0);
			Item.rare = ItemRarityID.Green;; // 绿色
            Item.defense = 6;

        }
        
        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<ForgedSteelIngot>(), 15)
                .AddTile(ModContent.TileType<global::Luxcinder.Content.Tiles.Building.ForgedSteelAnvil>())
                .Register();
        }
        
    }
}
