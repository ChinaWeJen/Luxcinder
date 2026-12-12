using System.Linq;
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
/// - 回访：先反馈交付或阻塞任务的条件，再按当前阶段提供闲谈。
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

    internal static string GetDialogueScriptPath(Player player, bool turnedInBooks)
    {
        StoryStage stage = RaniaStoryFlow.SelectStage(player);
        if (stage != null) return stage.Script;

        if (MissionAPI.IsCompleted(RaniaMissions.Shimmer))
            return DialoguePath + "Idle_08";

        if (MissionAPI.IsAccepted(RaniaMissions.Shimmer))
        {
            var purification = MissionAPI.Get(RaniaMissions.Shimmer)?.Conditions
                .OfType<RaniaShimmerPurificationCondition>().FirstOrDefault();
            if (!RaniaStoryFlow.CarriesPendant(player) && purification?.IsAccomplished(player) == true)
                return DialoguePath + "Phase4_ShimmerMissing";

            return DialoguePath + "Phase4_ShimmerPending";
        }

        if (MissionAPI.IsAccepted(RaniaMissions.Chase))
        {
            var investigation = RaniaStoryFlow.Progress(RaniaMissions.Chase);
            if ((investigation.Ready || investigation.Completed) && !RaniaStoryFlow.CarriesPendant(player))
                return DialoguePath + "Phase3_MissingPendant";

            return Idle_CommonStage3[Main.rand.Next(Idle_CommonStage3.Length)];
        }

        if (MissionAPI.IsAccepted(RaniaMissions.Tower))
            return Idle_Building[Main.rand.Next(Idle_Building.Length)];

        if (turnedInBooks)
            return DialoguePath + "Phase1_BooksPartial";

        return LuxcinderWorld.raniaPhase1FollowupSeen
            ? DialoguePath + "InProgress_01"
            : RaniaStoryFlow.FollowupScript;
    }
}
