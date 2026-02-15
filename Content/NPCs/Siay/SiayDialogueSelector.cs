using System.Collections.Generic;
using Luxcinder.Functions.MissionSystem;
using Terraria;

namespace Luxcinder.Content.NPCs.Siay;

/// <summary>
/// 希娅对话脚本选择器（只负责“选哪个脚本”）。
///
/// 规则（与需求对应）：
/// - 每个世界独立：MissionSystem 已按世界 UniqueId 分片；这里额外记录“是否播过阶段1开场”。
/// - 首次对话：本世界第一次与希娅对话，强制进入阶段 1（Phase1_Meet），不走闲置。
/// - 阶段解锁：后续阶段随任务“获得/可完成/完成”推进；闲置对话随“下一阶段任务已获得”解锁（更符合‘解锁点=获得任务’）。
/// </summary>
public static class SiayDialogueSelector
{
    private const string DialoguePath = "Content/NPCs/Siay/Dialogues/";

    private const string Script_Phase1 = DialoguePath + "Phase1_Meet";

    public static string GetDialogueScriptPath()
    {
        // ---- 阶段推进（优先级从后往前，避免同时满足时乱跳） ----
        if (MissionAPI.CanComplete(SiayMissions.Shimmer))
            return DialoguePath + "Phase5_Return";

        if (MissionAPI.CanComplete(SiayMissions.Chase) ||
            (MissionAPI.IsCompleted(SiayMissions.Chase) && !MissionAPI.IsAccepted(SiayMissions.Shimmer)))
            return DialoguePath + "Phase4_BossKilled";

        if (MissionAPI.CanComplete(SiayMissions.Tower) ||
            (MissionAPI.IsCompleted(SiayMissions.Tower) && !MissionAPI.IsAccepted(SiayMissions.Chase)))
            return DialoguePath + "Phase3_TowerDone";

        if (MissionAPI.CanComplete(SiayMissions.Help) ||
            (MissionAPI.IsCompleted(SiayMissions.Help) && !MissionAPI.IsAccepted(SiayMissions.Tower)))
            return DialoguePath + "Phase2_HelpDone";

        // 阶段 1：相遇（一般情况下第一次对话会走到 add_mission；如果玩家中途关闭导致任务没接到，会重复阶段 1）
        if (!MissionAPI.IsAccepted(SiayMissions.Help))
            return Script_Phase1;

        // 阶段 1 任务进行中：这里刻意不进闲置池（需求：开场前无闲置；阶段 1 只给一个“进行中”提示）
        if (!MissionAPI.IsCompleted(SiayMissions.Help))
            return DialoguePath + "InProgress_01";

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

        // 闲置对话“随阶段解锁出现”：
        // - 阶段 2 解锁点：获得 Siay_Tower
        // - 阶段 3 解锁点：获得 Siay_Chase
        // - 阶段 4 解锁点：获得 Siay_Shimmer
        // - 阶段 5（收束）解锁点：完成 Siay_Shimmer
        if (MissionAPI.IsAccepted(SiayMissions.Tower))
        {
            list.Add(DialoguePath + "Idle_01");
            list.Add(DialoguePath + "Idle_02");
        }

        if (MissionAPI.IsAccepted(SiayMissions.Chase))
        {
            list.Add(DialoguePath + "Idle_03");
            list.Add(DialoguePath + "Idle_04");
        }

        if (MissionAPI.IsAccepted(SiayMissions.Shimmer))
        {
            list.Add(DialoguePath + "Idle_05");
            list.Add(DialoguePath + "Idle_06");
        }

        if (MissionAPI.IsCompleted(SiayMissions.Shimmer))
        {
            list.Add(DialoguePath + "Idle_07");
            list.Add(DialoguePath + "Idle_08");
        }

        return list;
    }
}
