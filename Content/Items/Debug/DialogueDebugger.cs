using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Functions.NPCChat.Scripting;

namespace Luxcinder.Content.Items.Debug
{
    /// <summary>
    /// 调试道具：用于查看对话脚本的玩家/世界持久状态
    /// </summary>
    public class DialogueDebugger : ModItem
    {
        // 使用 Terraria 原版贴图
        public override string Texture => "Terraria/Images/Item_" + ItemID.CopperAxe;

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
            if (player.whoAmI != Main.myPlayer)
                return null;

            DialogueStatePlayer ps = player.GetModPlayer<DialogueStatePlayer>();
            DialogueStateSystem ws = ModContent.GetInstance<DialogueStateSystem>();

            bool showWorld = player.altFunctionUse == 2;
            if (showWorld)
            {
                Main.NewText(
                    $"[DialogueDebugger] World flags={ws.Flags.Count} vars={ws.Vars.Count}",
                    Color.Yellow
                );
                foreach (string f in ws.Flags.Take(6))
                    Main.NewText($"  [WFlag] {f}", Color.Gray);
                foreach ((string k, string v) in ws.Vars.Take(6))
                    Main.NewText($"  [WVar] {k}={v}", Color.Gray);
            }
            else
            {
                Main.NewText(
                    $"[DialogueDebugger] Player flags={ps.Flags.Count} vars={ps.Vars.Count}",
                    Color.Yellow
                );
                foreach (string f in ps.Flags.Take(6))
                    Main.NewText($"  [PFlag] {f}", Color.Gray);
                foreach ((string k, string v) in ps.Vars.Take(6))
                    Main.NewText($"  [PVar] {k}={v}", Color.Gray);
            }
            return true;
        }

        public override void AddRecipes()
        {
            // 调试道具不提供配方，需要通过作弊获取
        }
    }
}
