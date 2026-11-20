using Terraria;
using Terraria.ID;
using Terraria.GameContent.ItemDropRules;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;

[LegacyName("FleshSacrifice")]
public class FleshSacrificeTreasureChest : ModItem
{
    public override void SetStaticDefaults()
    {
        ItemID.Sets.BossBag[Type] = true;
        Item.ResearchUnlockCount = 3;
    }

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 24;
        Item.maxStack = 9999;
        Item.rare = ItemRarityID.Expert;
        Item.consumable = true;
        Item.expert = true;
    }

    public override bool CanRightClick() => true;

    public override void ModifyItemLoot(ItemLoot itemLoot)
    {
        FleshSacrificeLoot.AddDrops(rule => itemLoot.Add(rule), treasureBag: true);
        itemLoot.Add(ItemDropRule.Common(ItemID.GoldCoin, 1, 5, 5));
    }
}
