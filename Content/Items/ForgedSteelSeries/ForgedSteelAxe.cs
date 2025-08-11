
using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.ForgedSteelSeries
{
	public class ForgedSteelAxe
	 : ModItem
	{
		public override void SetDefaults()
		{
			Item.damage = 8;  // 调整至金矿(7)和陨石矿(9)之间
			Item.DamageType = DamageClass.Melee;
			Item.width = 50; // 贴图宽度
			Item.height = 48; // 贴图高度
			Item.useTime = 20;
			Item.useAnimation = 20;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.knockBack = 3.5f;  // 中等击退
            Item.value = Item.sellPrice(0, 0, 5, 0);
			Item.rare = ItemRarityID.LightRed;; // 匹配陨石阶段
			Item.UseSound = SoundID.Item1;
			Item.autoReuse = true;
			Item.useTurn = true;

			Item.axe = 55; // 保持陨石阶段斧力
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