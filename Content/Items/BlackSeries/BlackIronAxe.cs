
using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BlackSeries
{
	public class BlackIronAxe
	 : ModItem
	{
		public override void SetDefaults()
		{
			Item.damage = 8;  // 调整至金矿(7)和陨石矿(9)之间
			Item.DamageType = DamageClass.Melee;
			Item.width = 40;
			Item.height = 40;
			Item.useTime = 20;
			Item.useAnimation = 20;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.knockBack = 3.5f;  // 中等击退
			Item.value = Item.buyPrice(gold: 0, silver: 70);
			Item.rare = ItemRarityID.LightRed; // 匹配陨石阶段
			Item.UseSound = SoundID.Item1;
			Item.autoReuse = true;
			Item.useTurn = true;

			Item.axe = 55; // 保持陨石阶段斧力
		}

		public override void AddRecipes()
		{
			Recipe recipe = CreateRecipe();
			recipe.AddIngredient<BlackIronIngot>(8); // 与原版铂金斧材料数量一致
			recipe.AddIngredient(ItemID.Wood, 3); // 添加木材作为辅助材料
			recipe.AddTile<GiantStoneBlastFurnace>()
				.Register();
		}
	}
}