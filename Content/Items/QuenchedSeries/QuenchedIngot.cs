
using Luxcinder.Common.GlobalInstance.Items;
using Luxcinder.Content.Items.ForgedSteelSeries;
using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.QuenchedSeries
{
    public class QuenchedIngot : ModItem
    {
        public override void SetStaticDefaults()
        {

            ItemID.Sets.SortingPriorityMaterials[Item.type] = 90;
            Main.RegisterItemAnimation(Item.type, new Terraria.DataStructures.DrawAnimationVertical(8, 9));
			ItemID.Sets.AnimatesAsSoul[Item.type] = true;
        }


        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 24;
            Item.maxStack = 9999;
			Item.value = Item.buyPrice(0, 0, 7, 0); //售卖价值
            Item.useStyle = ItemUseStyleID.Swing; // 或者 ItemUseStyleID.Throwing
            Item.useTime = 15;
            Item.useAnimation = 15;
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.placeStyle = 0;
			Item.rare = ItemRarityID.Green;
        }

        public override void AddRecipes()
        {
            CreateRecipe().
                AddIngredient<Quenched>().
                AddIngredient<ForgedSteelIngot>(2).
                AddRecipeGroup(LuxRecipeGroup.AnyEvilBar).
                AddTile<StoneBlastFurnaceTile>().
                Register();
        }

        public override void PostUpdate()
        {
            Lighting.AddLight(Item.Center, 0.8f, 0.4f, 0.1f); // 红橙色发光效果
        }
    }
}