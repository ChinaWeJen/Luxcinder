using System.Collections.Generic;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.API;
using Terraria;
using Luxcinder.Content.NPCs.TownNPCs.Rania;

namespace Luxcinder.Content.DialogueSystem.RaniaDialogue;

/// <summary>
/// 冉妮娅对话脚本选择器（只负责“选哪个脚本”）。
/// 规则：
/// - 阶段推进：优先从“可完成/已完成但未接到下一段任务”的阶段往前匹配，避免同时满足时乱跳。
/// - 开场：如果玩家尚未接到阶段 1 任务，则强制走 Phase1_Meet。
/// - 闲置：当没有阶段对话需要推进时，从已解锁的闲置对话池随机抽取。
/// </summary>
internal static class RaniaDialogueSelector
{
    private const string DialoguePath = RaniaStoryFlow.DialoguePath;

    private static readonly string[] Idle_Building =
    {
        DialoguePath + "Idle_Build_01",
        DialoguePath + "Idle_Build_02",
    };

    // 阶段 3 解锁的通用闲置对话：未来要加更多就往这个数组追加，不用改解锁逻辑。
    private static readonly string[] Idle_CommonStage3 =
    {
        DialoguePath + "Idle_01",
        DialoguePath + "Idle_02",
        DialoguePath + "Idle_03",
        DialoguePath + "Idle_04",
        DialoguePath + "Idle_05",
        DialoguePath + "Idle_06",
        DialoguePath + "Idle_07",
    };

    private static readonly string[] Idle_AfterShimmer =
    {
        DialoguePath + "Idle_08",
    };

    internal static string GetDialogueScriptPath(Player player = null)
    {
        StoryStage stage = RaniaStoryFlow.SelectStage(player);
        if (stage != null) return stage.Script;

        // 阶段 1 任务进行中：刻意不走闲置（开场前无闲置；阶段 1 只给“进行中”提示）
        if (!MissionAPI.IsCompleted(RaniaMissions.Help))
        {
            if (!LuxcinderWorld.raniaPhase1FollowupSeen)
            {
                return DialoguePath + "Phase1_AfterAccepted";
            }

            return DialoguePath + "InProgress_01";
        }

        return GetRandomIdleScript();
    }

    private static string GetRandomIdleScript()
    {
        var unlockedIdles = GetUnlockedIdleDialogues();
        if (unlockedIdles.Count == 0)
            return DialoguePath + "InProgress_01";

        int index = Main.rand.Next(unlockedIdles.Count);
        return unlockedIdles[index];
    }

    private static List<string> GetUnlockedIdleDialogues()
    {
        var list = new List<string>();

        // 阶段 2：建造进行中（仍有任务在做，给一些“施工提示”类闲置）
        if (MissionAPI.IsAccepted(RaniaMissions.Tower) &&
            !MissionAPI.CanComplete(RaniaMissions.Tower) &&
            !MissionAPI.IsCompleted(RaniaMissions.Tower))
        {
            list.AddRange(Idle_Building);
        }

        // 阶段 3：完成庇护所后，解锁 1~7 通用闲置对话；后续新阶段只需要“追加内容”，不需要推翻规则。
        if (MissionAPI.IsAccepted(RaniaMissions.Chase))
        {
            list.AddRange(Idle_CommonStage3);
        }

        // 阶段 5（收束）之后补充一条更“静”的闲置对话
        if (MissionAPI.IsCompleted(RaniaMissions.Shimmer))
        {
            list.AddRange(Idle_AfterShimmer);
        }

        return list;
    }
}
