
using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;
using Luxcinder.Content.Tiles.Building;
using System.ComponentModel;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
	public class NightmarePickAxe : ModItem
	{
		public override void SetStaticDefaults()
		{

			CreativeItemSacrificesCatalog.Instance.SacrificeCountNeededByItemId[Type] = 1;
		}

		public override void SetDefaults()
		{
			Item.damage = 12;
			Item.DamageType = DamageClass.Melee;
			Item.width = 40;
			Item.height = 40;
			Item.useTime = 8;
			Item.useAnimation = 8;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.knockBack = 6;
			Item.value = Item.sellPrice(0, 0, 5, 0);
			Item.rare = 2;
			; // 绿色
			Item.UseSound = SoundID.Item1;
			Item.autoReuse = true;

			Item.pick = 60;
		}
		public override void AddRecipes()
		{
            CreateRecipe().
                AddIngredient<MeatminCeshell>(12).
                AddRecipeGroup(RecipeGroupID.Wood, 8).
                AddTile<global::Luxcinder.Content.Tiles.Building.ForgedSteelAnvil>().
                Register();
		}
	}
}
