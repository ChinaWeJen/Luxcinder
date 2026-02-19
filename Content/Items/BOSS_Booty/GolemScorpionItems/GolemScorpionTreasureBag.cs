using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.GolemScorpionItems;

public sealed class GolemScorpionTreasureBag : ModItem
{
    public override void SetStaticDefaults()
    {
        ItemID.Sets.BossBag[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.maxStack = 9999;
        Item.consumable = true;
        Item.rare = ItemRarityID.Expert;
        Item.expert = true;
        Item.value = 0;
    }

    public override bool CanRightClick()
        => true;

    public override void RightClick(Player player)
    {
        player.QuickSpawnItem(player.GetSource_OpenItem(Type), ItemID.StoneBlock, 20);
    }
}
