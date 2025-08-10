using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSSFallingObject.FleshSacrificeFang
{
	public class CarnageGloves : ModItem
	{
		public override void SetDefaults()
		{
			Item.ResearchUnlockCount = 1;
			Item.defense = 2;
			Item.accessory = true;
			Item.width = 40;
			Item.height = 40;
			Item.useTime = 20;
			Item.useAnimation = 20;
			Item.value = Item.sellPrice(0,0,20,0);
			Item.rare = 2;
			Item.autoReuse = true;
			Item.useTurn = true;
		}
		public override void UpdateAccessory(Player player, bool hideVisual)
		{
			player.GetDamage(DamageClass.Generic) += 0.1f;
			player.statLifeMax2 += 60;
			player.lifeRegen -= 5;
		}
	}
}
