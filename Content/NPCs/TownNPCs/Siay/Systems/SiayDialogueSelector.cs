using System.Collections.Generic;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Functions.Features.Missions.API;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.TownNPCs.Siay;

/// <summary>
/// 希娅对话脚本选择器（只负责“选哪个脚本”）。
/// 规则：
/// - 阶段推进：优先从“可完成/已完成但未接到下一段任务”的阶段往前匹配，避免同时满足时乱跳。
/// - 开场：如果玩家尚未接到阶段 1 任务，则强制走 Phase1_Meet。
/// - 闲置：当没有阶段对话需要推进时，从已解锁的闲置对话池随机抽取。
/// </summary>
public static class SiayDialogueSelector
{
    private const string DialoguePath = "Content/NPCs/TownNPCs/Siay/Dialogues/";
    private const string Script_Phase1 = DialoguePath + "Phase1_Meet";
    private const float DialogueInteractionRange = 500f;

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

    public static string GetDialogueScriptPath(Player player = null)
    {
        // ---- 阶段推进（优先级从后往前，避免同时满足时乱跳） ----
        if (MissionAPI.CanComplete(SiayMissions.Shimmer) && PlayerCarriesPendant(player))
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

        // 阶段 1：相遇（第一段对话会接到任务；如果玩家中途关掉导致没接到，会重复阶段 1）
        if (!MissionAPI.IsAccepted(SiayMissions.Help))
            return Script_Phase1;

        // 阶段 1 任务进行中：刻意不走闲置（开场前无闲置；阶段 1 只给“进行中”提示）
        if (!MissionAPI.IsCompleted(SiayMissions.Help))
        {
            if (!LuxcinderWorld.siayPhase1FollowupSeen)
            {
                LuxcinderWorld.siayPhase1FollowupSeen = true;
                if (Main.netMode == Terraria.ID.NetmodeID.Server)
                    NetMessage.SendData(Terraria.ID.MessageID.WorldData);

                return DialoguePath + "Phase1_AfterAccepted";
            }

            return DialoguePath + "InProgress_01";
        }

        return GetRandomIdleScript();
    }

    internal static bool CanAcceptMissionFromCurrentDialogue(Player player, string missionId)
    {
        if (player == null || !player.active || string.IsNullOrWhiteSpace(missionId) || !IsNearSiay(player))
            return false;

        string requiredScript = missionId switch
        {
            SiayMissions.Help => Script_Phase1,
            SiayMissions.Tower => DialoguePath + "Phase2_HelpDone",
            SiayMissions.Chase => DialoguePath + "Phase3_TowerDone",
            SiayMissions.Shimmer => DialoguePath + "Phase4_BossKilled",
            _ => string.Empty,
        };

        return requiredScript.Length > 0 &&
               string.Equals(GetDialogueScriptPath(player), requiredScript, StringComparison.Ordinal);
    }

    private static bool IsNearSiay(Player player)
    {
        int siayType = ModContent.NPCType<Siay>();
        float maxDistanceSquared = DialogueInteractionRange * DialogueInteractionRange;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc != null && npc.active && npc.type == siayType &&
                Vector2.DistanceSquared(player.Center, npc.Center) <= maxDistanceSquared)
            {
                return true;
            }
        }

        return false;
    }

    private static bool PlayerCarriesPendant(Player player)
    {
        if (player == null || !player.active)
            return false;

        int pendantType = ModContent.ItemType<Lostancientpendant>();
        return player.HasItem(pendantType);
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
        if (MissionAPI.IsAccepted(SiayMissions.Tower) &&
            !MissionAPI.CanComplete(SiayMissions.Tower) &&
            !MissionAPI.IsCompleted(SiayMissions.Tower))
        {
            list.AddRange(Idle_Building);
        }

        // 阶段 3：完成庇护所后，解锁 1~7 通用闲置对话；后续新阶段只需要“追加内容”，不需要推翻规则。
        if (MissionAPI.IsAccepted(SiayMissions.Chase))
        {
            list.AddRange(Idle_CommonStage3);
        }

        // 阶段 5（收束）之后补充一条更“静”的闲置对话
        if (MissionAPI.IsCompleted(SiayMissions.Shimmer))
        {
            list.AddRange(Idle_AfterShimmer);
        }

        return list;
    }
}
