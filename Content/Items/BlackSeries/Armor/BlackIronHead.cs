using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BlackSeries.Armor
{
    [AutoloadEquip(EquipType.Head)]
    public class BlackIronHead : ModItem
    {
        public override void SetStaticDefaults()
        {

            
            // 合成表

        }

        public override void SetDefaults()
        {
            Item.width = 18;
            Item.height = 18;
            Item.value = Item.sellPrice(0, 1, 0, 0);
            Item.rare = ItemRarityID.LightRed;
            Item.defense = 6;
        }

        public override bool IsArmorSet(Item head, Item body, Item legs)
        {
            return body.type == ModContent.ItemType<BlackIronBody>() && legs.type == ModContent.ItemType<BlackIronLegs>();
        }



        public override void UpdateArmorSet(Player player)
        {
            player.setBonus = "增加10%近战伤害";
            player.GetDamage(DamageClass.Melee) += 0.1f;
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