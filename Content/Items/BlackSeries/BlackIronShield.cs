using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BlackSeries
{
    public class BlackIronShield : ModItem
    {

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 28;
            Item.value = Item.sellPrice(silver: 50);
            Item.rare = ItemRarityID.Blue;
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
			recipe.AddIngredient<BlackIronIngot>(12);
		    recipe.AddTile(TileID.TinkerersWorkbench);
            recipe.Register();
		}
    }
}