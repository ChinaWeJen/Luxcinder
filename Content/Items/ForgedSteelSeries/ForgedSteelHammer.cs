
using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;
using Luxcinder.Content.Tiles.Building;

namespace Luxcinder.Content.Items.ForgedSteelSeries
{
	public class ForgedSteelHammer : ModItem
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
            Item.value = Item.sellPrice(0, 0, 5, 0);
            Item.rare = 2;; // 绿色
			Item.UseSound = SoundID.Item1;
			Item.autoReuse = true;
			Item.useTurn = true;

			Item.hammer = 40; // 锤力数值(铂金锤35的2倍)
		}

		public override void AddRecipes()
		{
            CreateRecipe().
                AddIngredient<ForgedSteelIngot>(12).
                AddRecipeGroup(RecipeGroupID.Wood, 8).
                AddTile<global::Luxcinder.Content.Tiles.Building.ForgedSteelAnvil>().
                Register();
		}

		public override bool? UseItem(Player player)
		{
			// 30%概率触发猛然加速
			if (Main.rand.NextFloat() < 0.3f)
			{
				Item.useTime = 10; // 挥舞速度减半
				Item.useAnimation = 10;
				player.AddBuff(BuffID.Mining, 60); // 临时加速效果（1秒）
			}
			return true;
		}
	}
}
