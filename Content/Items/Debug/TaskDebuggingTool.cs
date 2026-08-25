using Luxcinder.Functions.UI.Runtime;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

/// <summary>
/// 调试道具：任务/任务 UI 调试面板入口。
/// - 无配方，只能作弊获取
/// - 用于：重置任务进度、快速切到某个任务的“刚接取”状态进行测试
/// </summary>
public sealed class TaskDebuggingTool : ModItem
{
    public override string Texture => "Luxcinder/Content/Items/Debug/TaskDebugging";

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 24;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.Expert;

        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 12;
        Item.useAnimation = 12;
        Item.UseSound = SoundID.MenuOpen;
    }

    public override void AddRecipes()
    {
        // 调试道具不提供配方，需要通过作弊获取
    }

    public override bool? UseItem(Player player)
    {
        if (player == null || player.whoAmI != Main.myPlayer)
            return true;

        LuxUIManagerSystem.Toggle<TaskDebuggingLayer>();
        return true;
    }
}
