using Microsoft.Xna.Framework;
using Luxcinder.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.Localization;
using Terraria.ModLoader;
using Luxcinder.Content.Items.QuenchedSeries;

namespace Luxcinder.Content.Items.QuenchedSeries
{
	public class Quenchedalloypickaxe : ModItem
	{
		private int blocksMined = 0;
		private int cooldown = 0;
		private const int BuffThreshold = 230; // 提高触发门槛
		private const int DefenseBuffAmount = 15; // 增强buff效果
		private const int BuffDuration = 3600;
		private const float CoinDropChance = 0.005f; // 降低掉落概率
		private const int MinCoinAmount = 15;
		private const int MaxCoinAmount = 50;
		private const int CooldownTime = 300; // 5秒冷却(60*5)
		public override void SetStaticDefaults()
		{
			CreativeItemSacrificesCatalog.Instance.SacrificeCountNeededByItemId[Type] = 1;
		}

		public override void SetDefaults()
		{
			Item.damage = 16;  // 原14降低14.3%
			Item.DamageType = DamageClass.Melee;
			Item.width = 40;
			Item.height = 40;
			Item.useTime = 20;  // 与原版铂金镐一致
			Item.useAnimation = 20;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.knockBack = 3;  // 与原版铂金镐一致
			Item.value = Item.buyPrice(0, 0, 15, 0); //售卖价值
			Item.UseSound = SoundID.Item1;
			Item.autoReuse = true;
			Item.useTurn = true; // 允许使用转向
			Item.rare = 3;//橙色
			Item.pick = 78;		}

		public override void AddRecipes()
		{
            CreateRecipe().
                AddIngredient<QuenchedIngot>(12).
                AddRecipeGroup(RecipeGroupID.Wood, 15).
                AddTile<global::Luxcinder.Content.Tiles.Building.ForgedSteelAnvil>().
                Register();
		}

		public override bool? UseItem(Player player)
		{
			// 冷却时间更新
			if (cooldown > 0)
			{
				cooldown--;
				return base.UseItem(player);
			}

			// 检查玩家是否在挖掘矿物/石头类方块
			if (player.itemAnimation > 0 && player.controlUseItem)
			{
				int tileType = Main.tile[Player.tileTargetX, Player.tileTargetY].TileType;
				if (tileType == TileID.Stone || (tileType >= TileID.Copper && tileType <= TileID.Chlorophyte) ||
					(tileType >= TileID.Amethyst && tileType <= TileID.Diamond))
				{
					// 增加挖掘计数器
					blocksMined++;

					// 检查是否达到buff触发条件
					if (blocksMined >= BuffThreshold)
					{
						player.AddBuff(BuffID.Ironskin, BuffDuration);
						player.statDefense += DefenseBuffAmount;
						blocksMined = 0;
						cooldown = CooldownTime; // 触发冷却

						// 显示buff获得提示
						if (player.whoAmI == Main.myPlayer)
						{
							const string key = "Mods.Luxcinder.Items.Quenchedalloypickaxe.MiningReward";
							bool isZh = LuxcinderLanguageSystem.CultureName.StartsWith("zh");
							string msg = Language.GetTextValue(key, DefenseBuffAmount);
							if (string.IsNullOrWhiteSpace(msg) || string.Equals(msg, key, StringComparison.Ordinal))
								msg = isZh
									? $"淬火合金镐：挖掘奖励 - 获得 {DefenseBuffAmount} 点防御力（持续 1 分钟）"
									: $"Quenched Alloy Pickaxe: mining bonus - +{DefenseBuffAmount} defense (1 minute)";
							Main.NewText(msg, Color.LightGreen);
						}
					}

					// 检查是否掉落铜币
					if (Main.rand.NextFloat() < CoinDropChance)
					{
						int coinAmount = Main.rand.Next(MinCoinAmount, MaxCoinAmount + 1);
						Item.NewItem(null, player.position, ItemID.CopperCoin, coinAmount);

						if (player.whoAmI == Main.myPlayer)
						{
							const string key = "Mods.Luxcinder.Items.Quenchedalloypickaxe.CoinFound";
							bool isZh = LuxcinderLanguageSystem.CultureName.StartsWith("zh");
							string msg = Language.GetTextValue(key, coinAmount);
							if (string.IsNullOrWhiteSpace(msg) || string.Equals(msg, key, StringComparison.Ordinal))
								msg = isZh
									? $"淬火合金镐：发现 {coinAmount} 个铜币！"
									: $"Quenched Alloy Pickaxe: found {coinAmount} copper coins!";
							Main.NewText(msg, Color.Orange);
						}
					}
				}

				return base.UseItem(player);
			}
			return null;
		}
	}
}
