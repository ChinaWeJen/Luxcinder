using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BlackSeries.Armor
{
    [AutoloadEquip(EquipType.Body)]
    public class BlackIronBody : ModItem
    {
        public override void SetStaticDefaults()
        {
            // 强制胸甲图层置顶
        }


        public override void SetDefaults()
        {
            Item.width = 18;
            Item.height = 18;
            Item.value = Item.sellPrice(0, 1, 50, 0);
            Item.rare = ItemRarityID.LightRed;
            Item.defense = 8;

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