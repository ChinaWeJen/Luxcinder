
using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;
using Luxcinder.Content.Tiles.Building;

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
			Item.width = 44; // 贴图宽度
			Item.height = 44; // 贴图高度
			Item.useTime = 20;
			Item.useAnimation = 20;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.knockBack = 6.5f;  // 中等偏上击退
			Item.value = Item.buyPrice(0,0,34,0);
			Item.rare = ItemRarityID.LightRed;
			Item.UseSound = SoundID.Item1;
			Item.autoReuse = true;
			Item.useTurn = true;

			Item.hammer = 40; // 锤力数值(铂金锤35的2倍)
		}

		public override void AddRecipes()
		{
			Recipe recipe = CreateRecipe();
			recipe.AddIngredient<BlackIronIngot>(12); 
			recipe.AddIngredient(ItemID.Wood, 8); 
			recipe.AddTile<GiantStoneBlastFurnace>()
				.Register();
		}
	}
}