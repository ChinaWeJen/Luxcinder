﻿using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;
using Terraria;
using Terraria.Audio;
using Luxcinder.Content.Tiles.Building;
using Terraria.DataStructures; // 引入音效命名空间

namespace Luxcinder.Content.Items.BlackSeries
{
    public class BlackIronIngot : ModItem
	{
		public override void SetStaticDefaults() {
			CreativeItemSacrificesCatalog.Instance.SacrificeCountNeededByItemId[Type] = 2;

			Main.RegisterItemAnimation(Item.type, new DrawAnimationVertical(8, 6));
			ItemID.Sets.AnimatesAsSoul[Item.type] = true;
		}

		public override void SetDefaults() {
			Item.width = 32;
			Item.height = 26;
			Item.value = Item.sellPrice(silver: 1);
			Item.rare = ItemRarityID.Pink;
			Item.maxStack = 999;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.useTurn = true;
			Item.useAnimation = 15;
		}		public override void AddRecipes() {
			CreateRecipe()
				.Register();
		}
        }
    }
