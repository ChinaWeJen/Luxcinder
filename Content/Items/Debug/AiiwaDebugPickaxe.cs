using Luxcinder.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

public sealed class AiiwaDebugPickaxe : ModItem
{
    // 调试物品：用来破坏被标记为“不可破坏建筑”的方块（需要对应 Tile 设置 MinPick）。
    public override string Texture => "Luxcinder/Content/Items/Other/AIIWA";

    public override void SetDefaults()
    {
        Item.damage = 85449;
        Item.DamageType = DamageClass.Melee;
        Item.width = 40;
        Item.height = 40;
        Item.useTime = 6;
        Item.useAnimation = 12;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useTurn = true;
        Item.knockBack = 5f;
        Item.value = 0;
        Item.crit = 200;
        Item.rare = ItemRarityID.Expert;
        Item.UseSound = SoundID.Item1;
        Item.autoReuse = true;

        Item.pick = LuxDebugConstants.UnbreakableBuildingMinPickPower;
    }
}
