using System;
using Luxcinder.Functions.MissionSystem;
using Luxcinder.Functions.NPCChat2.UI;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat2.Runtime;

/// <summary>
/// NPCChat2 与游戏逻辑的“动作绑定”统一入口。
///
/// 目标：
/// - 避免每次打开对话都重复注册回调（这会让结构越来越乱，也容易被别的 NPC 覆盖）。
/// - 后续要扩展更多 NPC/动作时，只需要在这里集中绑定一次。
/// </summary>
public sealed class DialogueBindingsSystem : ModSystem
{
    public override void Load()
    {
        Mod mod = ModContent.GetInstance<Luxcinder>();

        // 添加任务
        DialogueActionRegistry.OnAddMission = missionId => MissionAPI.Accept(missionId);

        // 完成任务（通过检查条件）
        DialogueActionRegistry.OnAccomplishMission = missionId => MissionAPI.Complete(missionId);

        // 立即完成任务（当前实现与“通过检查条件”一致：MissionAPI.Complete 内部仍会校验条件）
        DialogueActionRegistry.OnCompleteMission = missionId => MissionAPI.Complete(missionId);

        // 给予物品
        DialogueActionRegistry.OnGiveItem = (itemType, stack) =>
        {
            if (stack <= 0)
                stack = 1;

            // 允许脚本直接填数字 ID
            if (int.TryParse(itemType, out int itemId))
            {
                Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_GiftOrReward(), itemId, stack);
                return;
            }

            // 允许脚本填 ModItem 名称（同一个 Mod 内）
            try
            {
                var modItem = mod.Find<ModItem>(itemType);
                if (modItem != null)
                {
                    Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_GiftOrReward(), modItem.Type, stack);
                    return;
                }
            }
            catch (Exception e)
            {
                mod.Logger.Warn($"[NPCChat2] GiveItem 解析失败: {itemType}, {e.Message}");
            }

            mod.Logger.Warn($"[NPCChat2] 无法找到物品: {itemType}");
        };

        // 自定义动作：在玩家头顶弹出一句话（复用“点击选项”蹦字效果）
        DialogueActionRegistry.RegisterAction("player_popup", text =>
        {
            if (Main.netMode == Terraria.ID.NetmodeID.Server)
                return;

            var p = Main.LocalPlayer;
            if (p != null && p.active)
                PlayerOptionSpeechPopupSystem.Show(p, text);
        });

        // 自定义动作：弹出“玩家取名”UI
        DialogueActionRegistry.RegisterAction("prompt_player_name", parameter =>
        {
            if (Main.netMode == Terraria.ID.NetmodeID.Server)
                return;

            PlayerNamePromptOverlay.OpenForDialogueAction(parameter);
        });
    }

    public override void Unload()
    {
        DialogueActionRegistry.Clear();
    }
}
