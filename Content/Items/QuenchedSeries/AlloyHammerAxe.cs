using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;
using Terraria.Audio;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Items.QuenchedSeries
{
	public class AlloyHammerAxe : ModItem
	{
		public override void SetDefaults()
		{
			Item.ResearchUnlockCount = 1;
			Item.damage = 80;
			Item.DamageType = DamageClass.Melee;
			Item.width = 40;
			Item.height = 40;
			Item.useTime = 25;
			Item.useAnimation = 25;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.knockBack = 6;
			Item.value = Item.buyPrice(0, 6, 60, 0); //售卖价值
			Item.UseSound = SoundID.Item1;
			Item.autoReuse = true;
			Item.useTurn = true;
			Item.axe = 40;
			Item.hammer = 125;
			
			// 物品稀有度
            Item.rare = ItemRarityID.Orange;
            // ItemRarityID.White`（白色）：适合基础材料，如矿石、木材等。
            // ItemRarityID.Blue/Green`（蓝/绿）：适合早期游戏装备或普通魔法物品。
            // ItemRarityID.Orange/LightRed`（橙/浅红）：适合Boss掉落或困难模式初期装备。
            // ItemRarityID.Pink/LightPurple`（粉/浅紫）：适合后期高级装备。
            // ItemRarityID.Yellow/Red`（黄/红）：适合终极装备或大师模式专属物品。
		}
		public override void AddRecipes()
		{
			Recipe recipe = CreateRecipe();
			recipe.AddIngredient<QuenchedIngot>(10);
			recipe.AddIngredient(ItemID.Wood, 13);
			recipe.AddTile(TileID.Anvils)
				.Register();
		}
	}
}