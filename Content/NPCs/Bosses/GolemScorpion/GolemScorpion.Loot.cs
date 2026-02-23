using Luxcinder;
using Luxcinder.Content.Items.BOSS_Booty.GolemScorpionItems;
using Luxcinder.Content.Items.Mission;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    public partial class GolemScorpion : ModNPC
    {
        public override void ModifyNPCLoot(NPCLoot npcLoot)
        {
            // 线索物品：始终只掉落“一个”世界掉落（非按玩家独立掉落）。
            // 单人：掉一个。
            // 联机：服务器生成一个，全体都能看见，但最终只有一个人能捡到（正常的世界物品行为）。
            npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<StrangeStone>(), chanceDenominator: 1, minimumDropped: 1, maximumDropped: 1));

            // 专家及以上：宝藏袋
            npcLoot.Add(ItemDropRule.ByCondition(new Conditions.IsExpert(), ModContent.ItemType<GolemScorpionTreasureBag>()));
        }

        public override void OnKill()
        {
            // 这里不再手动 Item.NewItem 掉落，避免联机/演出二次结算等情况下重复掉落。
            LuxcinderWorld.strangeStoneDefeated = true;
            if (Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendData(MessageID.WorldData);
            }
        }

        public override float SpawnChance(NPCSpawnInfo spawnInfo)
        {
            // 不使用原版生成系统，使用自定义生成逻辑
            return 0f;
        }
    }
}
