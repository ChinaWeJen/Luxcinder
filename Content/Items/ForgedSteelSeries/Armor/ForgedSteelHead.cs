using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.ForgedSteelSeries.Armor
{
    [AutoloadEquip(EquipType.Head)]
    public class ForgedSteelHead : ModItem
    {
        public override void SetStaticDefaults()
        {

            
            // 合成表

        }

        public override void SetDefaults()
        {
            Item.width = 18;
            Item.height = 18;
            Item.value = Item.sellPrice(0, 0, 5, 0);
            Item.rare = ItemRarityID.LightRed;
            Item.defense = 5;
        }

        public override bool IsArmorSet(Item head, Item body, Item legs)
        {
            return body.type == ModContent.ItemType<ForgedSteelBody>() && legs.type == ModContent.ItemType<ForgedSteelLegs>();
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