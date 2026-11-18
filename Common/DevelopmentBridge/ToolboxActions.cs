#if !LUXCINDER_PRODUCTION
using Luxcinder.Content.Items.Debug;
using Luxcinder.Content.Items.Debug.Dialogue;
using Luxcinder.Functions.UI.Runtime;
using Terraria.ModLoader;

namespace Luxcinder.DevelopmentBridge;

internal static class ToolboxActions
{
    internal static string Execute(Mod mod, string command, Player player)
    {
        switch (command)
        {
            case "toolbox.close-panels":
                LuxUIManagerSystem.SetActive<TaskDebuggingLayer>(false);
                LuxUIManagerSystem.SetActive<DebugDialogueLayer>(false);
                return "已返回工具箱。";
            case "toolbox.missions":
                LuxUIManagerSystem.SetActive<DebugDialogueLayer>(false);
                LuxUIManagerSystem.SetActive<TaskDebuggingLayer>(true);
                return "已打开任务与剧情面板；F10 返回工具箱。";
            case "toolbox.dialogue":
                LuxUIManagerSystem.SetActive<TaskDebuggingLayer>(false);
                LuxUIManagerSystem.SetActive<DebugDialogueLayer>(true);
                return "已打开对话面板；F10 返回工具箱。";
            case "toolbox.portal-reset":
                var item = new Item(ModContent.ItemType<PortalResetDebugItem>());
                item.ModItem.UseItem(player);
                return "传送门和相关剧情状态已重置，并补发缺少的任务物品。";
        }
        string name = command switch
        {
            "toolbox.building" => nameof(RuinsBuildingDebugPlacer),
            "toolbox.pickaxe" => nameof(AiiwaDebugPickaxe),
            "toolbox.skeleton" => nameof(SkeletonDebugTool),
            "toolbox.damage" => nameof(DamageDebugger),
            "toolbox.fang" => nameof(FleshSacrificedFangSummon),
            "toolbox.spider" => nameof(StiltSpiderPrototypeSummon),
            _ => null
        };
        if (name == null) throw new System.ArgumentException("未知工具箱操作。");
        if (!mod.TryFind<ModItem>(name, out var tool))
            throw new System.InvalidOperationException("该工具在当前内容配置中未启用。");
        if (player.HasItem(tool.Type)) return "背包里已有该工具，无需重复领取。";
        player.QuickSpawnItem(player.GetSource_Misc("LuxcinderToolbox"), tool.Type);
        return "已领取：" + tool.DisplayName.Value + "；从背包选用，F10 随时返回工具箱。";
    }
}
#endif
