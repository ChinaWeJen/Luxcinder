using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSSFallingObject.FleshSacrificeFang
{
	public class BloodInvokingBoneStaff: ModItem
	{
		public override void SetDefaults()
		{
			Item.ResearchUnlockCount = 1;
			Item.damage = 24;
			Item.DamageType = DamageClass.Summon;
			Item.width = 40;
			Item.height = 40;
			Item.useTime = 20;
			Item.useAnimation = 20;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.knockBack = 6;
			Item.value = Item.sellPrice(0,0,55,0);
			Item.rare = 5;
			Item.UseSound = SoundID.Item44;
			Item.autoReuse = true;
			Item.useTurn = true;
		}
	}
}