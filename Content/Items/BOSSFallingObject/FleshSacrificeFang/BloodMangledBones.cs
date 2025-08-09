using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSSFallingObject.FleshSacrificeFang
{
	public class BloodMangledBones : ModItem
	{
		public override void SetDefaults()
		{
			Item.ResearchUnlockCount = 1;
			Item.defense = 0;
			Item.accessory = true;
			Item.width = 40;
			Item.height = 40;
			Item.useTime = 20;
			Item.useAnimation = 20;
			Item.value = Item.sellPrice(0,0,55,0);
			Item.rare = 5;
			Item.autoReuse = true;
			Item.useTurn = true;
		}
		public override void UpdateAccessory(Player player, bool hideVisual)
		{
			player.statLifeMax2 -= 40;
			player.lifeRegen += 10;
			player.maxMinions += 1;
		}
	}
}
