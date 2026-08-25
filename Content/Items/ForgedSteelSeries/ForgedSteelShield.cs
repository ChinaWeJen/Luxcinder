using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;
using Luxcinder.Content.Tiles.Building;
using Luxcinder.Content.Players;

namespace Luxcinder.Content.Items.ForgedSteelSeries
{
    public class ForgedSteelShield : ModItem
    {

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 28;
            Item.value = Item.sellPrice(0, 0, 5, 0);
            Item.rare = ItemRarityID.Green;
            Item.accessory = true;
            Item.defense = 1;
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            if (player.statDefense < 20)
            {
                player.statDefense += 3; // 额外3点防御
            }

            var modPlayer = player.GetModPlayer<LuxcinderPlayer>();
            //这个效果永远无法触发
            if (modPlayer.shieldCooldown <= 0)
            {
                player.endurance += 0.3f; // 30%伤害减免
                modPlayer.shieldCooldown = 20 * 60; // 20秒冷却（以帧为单位）
            }
            else
            {
                modPlayer.shieldCooldown--;
            }
        }
        public override void AddRecipes()
        {
            CreateRecipe().
                AddIngredient<ForgedSteelIngot>(10).
                AddRecipeGroup(RecipeGroupID.Wood, 8).
                AddTile<global::Luxcinder.Content.Tiles.Building.ForgedSteelAnvil>().
                Register();
        }
    }
}
