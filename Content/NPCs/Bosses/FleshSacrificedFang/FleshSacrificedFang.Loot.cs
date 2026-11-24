using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Luxcinder.Content.Items.Mission;
using Terraria.GameContent.ItemDropRules;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<Lostancientpendant>()));
        npcLoot.Add(ItemDropRule.BossBag(ModContent.ItemType<FleshSacrificeTreasureChest>()));
        var normal = new LeadingConditionRule(new Conditions.NotExpert());
        FleshSacrificeLoot.AddDrops(rule => normal.OnSuccess(rule), treasureBag: false);
        npcLoot.Add(normal);
    }
}
