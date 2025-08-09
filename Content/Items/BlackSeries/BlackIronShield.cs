using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;
using Luxcinder.Content.Tiles.Building;

namespace Luxcinder.Content.Items.BlackSeries
{
    public class BlackIronShield : ModItem
    {

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 28;
            Item.value = Item.buyPrice(0,0,34,0);
            Item.rare = ItemRarityID.LightRed;
            Item.accessory = true;
            Item.defense = 3;
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            if (player.statDefense < 20)
            {
                player.statDefense += 3; // 额外3点防御
            }
        }
        public override void AddRecipes()
		{
			Recipe recipe = CreateRecipe();
			recipe.AddIngredient<BlackIronIngot>(15);
		    recipe.AddTile<GiantStoneBlastFurnace>();
            recipe.Register();
		}
    }
}