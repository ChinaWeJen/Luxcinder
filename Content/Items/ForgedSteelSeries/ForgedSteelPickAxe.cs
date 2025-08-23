
using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;
using Luxcinder.Content.Tiles.Building;

namespace Luxcinder.Content.Items.ForgedSteelSeries
{
	public class ForgedSteelPickAxe : ModItem
	{
		public override void SetStaticDefaults()
		{

			CreativeItemSacrificesCatalog.Instance.SacrificeCountNeededByItemId[Type] = 1;
		}

		public override void SetDefaults()
		{
			Item.damage = 13;
			Item.DamageType = DamageClass.Melee;
			Item.width = 40;
			Item.height = 40;
			Item.useTime = 10;
			Item.useAnimation = 10;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.knockBack = 6;
		 	Item.value = Item.sellPrice(0, 0, 5, 0);
            Item.rare = 2;; // 绿色
			Item.UseSound = SoundID.Item1;
			Item.autoReuse = true;

			Item.pick = 55;
		}
		public override void AddRecipes()
		{
			Recipe recipe = CreateRecipe();
			recipe.AddIngredient<ForgedSteelIngot>(10); // 与原版铂金斧材料数量一致
			recipe.AddIngredient(ItemID.Wood, 8); // 添加木材作为辅助材料
			recipe.AddTile<StoneBlastFurnace>()
			.AddTile(TileID.Anvils)
			.Register();
		}
	}
}
