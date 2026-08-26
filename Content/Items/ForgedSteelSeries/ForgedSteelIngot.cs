using Luxcinder.Common.GlobalInstance.Items;
using Luxcinder.Content.Items.GoldenGuardsItems;
using Luxcinder.Content.Tiles.Building;
using Terraria.GameContent.Creative;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.ForgedSteelSeries
{
    public class ForgedSteelIngot : ModItem
    {
        public override void SetStaticDefaults()
        {
            CreativeItemSacrificesCatalog.Instance.SacrificeCountNeededByItemId[Type] = 2;

            Main.RegisterItemAnimation(Item.type, new DrawAnimationVertical(8, 6));
            ItemID.Sets.AnimatesAsSoul[Item.type] = true;
        }

        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 26;
            Item.value = Item.sellPrice(silver: 5);
            Item.rare = ItemRarityID.Blue;
            Item.maxStack = 9999;
        }
        public override void AddRecipes()
        {
            CreateRecipe().
                AddRecipeGroup(RecipeGroupID.IronBar, 2).
                AddRecipeGroup(LuxRecipeGroup.AnyCopperBar).
                AddTile<StoneBlastFurnaceTile>().
                Register();

            CreateRecipe().
                AddIngredient<NonferrousMetals>(4).
                AddTile<StoneBlastFurnaceTile>().
                Register();
        }
    }
}
