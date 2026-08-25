using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

[LegacyName("SkeletonSight")]
public class SkeletonDebugTool : ModItem
{
	public override string Texture => "Luxcinder/Assets/Textures/Items/Debug/SkeletonDebugTool";

	public override void SetDefaults()
	{
		Item.width = 10;
		Item.height = 10;
		Item.useTime = 7;
		Item.useAnimation = 7;
		Item.useStyle = ItemUseStyleID.Shoot;
		Item.noMelee = true;
		Item.noUseGraphic = true;
	}
}
