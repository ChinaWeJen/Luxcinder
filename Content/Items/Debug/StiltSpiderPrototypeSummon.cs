using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses;
using Luxcinder.Content.NPCs.Bosses.StiltSpiderPrototype;

namespace Luxcinder.Content.Items.Debug
{
    /// <summary>
    /// 调试道具：召唤高脚蜘蛛Boss原型
    /// </summary>
    public class StiltSpiderPrototypeSummon : ModItem
    {
        public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.StiltSpiderPrototype;

        // 使用原版蜘蛛卵贴图
        public override string Texture => "Terraria/Images/Item_" + ItemID.SpiderEgg;

        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 1;
            ItemID.Sets.SortingPriorityBossSpawns[Type] = 12;
        }

        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 26;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Expert;
            Item.useTime = 20;
            Item.useAnimation = 20;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.useTurn = true;
            Item.consumable = false;
        }

        public override bool CanUseItem(Player player)
        {
            return !NPC.AnyNPCs(ModContent.NPCType<StiltSpiderPrototype>());
        }

        public override bool? UseItem(Player player)
        {
            if (player.whoAmI != Main.myPlayer)
                return null;

            if (NPC.AnyNPCs(ModContent.NPCType<StiltSpiderPrototype>()))
                return false;

            Vector2 spawnPos = player.Center + new Vector2(0f, -240f);
            int index = NPC.NewNPC(player.GetSource_ItemUse(Item), (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<StiltSpiderPrototype>());
            if (Main.netMode == NetmodeID.Server && index >= 0 && index < Main.maxNPCs)
                NetMessage.SendData(MessageID.SyncNPC, number: index);

            SoundEngine.PlaySound(SoundID.Roar, player.Center);
            return true;
        }

        public override void AddRecipes()
        {
            // 调试道具不提供配方，需要通过作弊/旅途研究获取
        }
    }
}

