
using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BlackSeries
{
	public class BlackHammer : ModItem
	{
		public override void SetStaticDefaults()
		{

			CreativeItemSacrificesCatalog.Instance.SacrificeCountNeededByItemId[Type] = 1;
		}

		public override void SetDefaults()
		{
			Item.damage = 15;  // 调整至金矿(17)和陨石矿(24)之间
			Item.crit = 4; // 标准暴击率
			Item.DamageType = DamageClass.Melee;
			Item.width = 40;
			Item.height = 40;
			Item.useTime = 20;
			Item.useAnimation = 20;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.knockBack = 6.5f;  // 中等偏上击退
			Item.value = Item.buyPrice(gold: 0, silver: 70);
			Item.rare = ItemRarityID.LightRed;
			Item.UseSound = SoundID.Item1;
			Item.autoReuse = true;
			Item.useTurn = true;

			Item.hammer = 75; // 锤力数值(铂金锤35的2倍)
		}

		public override void AddRecipes()
		{
			Recipe recipe = CreateRecipe();
			recipe.AddIngredient<BlackIronIngot>(10); // 与原版铂金锤材料数量一致
			recipe.AddIngredient(ItemID.Wood, 3); // 添加木材作为辅助材料
			recipe.AddTile(TileID.Anvils)
				.Register();
		}
	}
}