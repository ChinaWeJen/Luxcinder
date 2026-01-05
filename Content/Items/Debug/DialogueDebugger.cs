using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Siay;

namespace Luxcinder.Content.Items.Debug
{
    /// <summary>
    /// 调试道具：用于测试 Siay 对话系统
    /// </summary>
    public class DialogueDebugger : ModItem
    {
        // 使用 Terraria 原版贴图
        public override string Texture => "Terraria/Images/Item_" + ItemID.CopperAxe;

        // 对话页码计数器
        public int Counter { get; set; } = 1;

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Expert;
            Item.useTime = 30;
            Item.useAnimation = 30;
            Item.useStyle = ItemUseStyleID.HoldUp;
        }

        public override bool AltFunctionUse(Player player) => true;

        public override bool? UseItem(Player player)
        {
            if (player.whoAmI != Main.myPlayer) return null;

            int totalPages = SiayDialogue.GetDebugTotalPages();

            if (player.altFunctionUse == 2)
            {
                // 右键：增加计数
                Counter++;
                if (totalPages > 0 && Counter > totalPages)
                    Counter = 1;
            }
            else
            {
                // 左键：减少计数
                Counter--;
                if (Counter < 1)
                    Counter = totalPages > 0 ? totalPages : 1;
            }

            // 提示玩家当前计数
            Main.NewText(
                totalPages > 0
                    ? $"[DialogueDebugger] Page: {Counter}/{totalPages}"
                    : $"[DialogueDebugger] Page: {Counter}",
                Color.Yellow
            );
            return true;
        }

        public override void AddRecipes()
        {
            // 调试道具不提供配方，需要通过作弊获取
        }
    }
}
