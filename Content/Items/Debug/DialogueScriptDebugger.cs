using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

/// <summary>
/// 调试道具：让 NPC 使用脚本对话（原型验证用）
/// </summary>
public class DialogueScriptDebugger : ModItem
{
    public override string Texture => "Terraria/Images/Item_" + ItemID.CopperAxe;

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 24;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.Expert;
    }

    public override void AddRecipes()
    {
        // 调试道具不提供配方，需要通过作弊获取
    }
}

