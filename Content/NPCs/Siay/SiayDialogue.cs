using System;
using System.Collections.Generic;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Content.Items.Placement;
using Luxcinder.Functions.MissionSystem;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.MissionSystem.UI;
using Luxcinder.Functions.NPCChat;
using Luxcinder.Functions.UISystem;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Options;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Siay
{
    /// <summary>
    /// Siay NPC 对话逻辑
    /// </summary>
    public static class SiayDialogue
    {
        private const string NPCInternalName = Siay.NPCInternalName;

        internal const int DebugItemsPerPage = 5;

        public static int GetDebugTotalPages()
        {
            int totalPhases = Phases.Count;
            return totalPhases <= 0 ? 0 : (totalPhases + DebugItemsPerPage - 1) / DebugItemsPerPage;
        }

        // 建议将任务 ID 放在这里或单独的类，保持模块化
        public static class Missions
        {
            public const string Help = "Siay_Help";
            public const string Tower = "Siay_Tower";
            public const string Chase = "Siay_ChaseFlash";
            public const string Shimmer = "Siay_Shimmer";
        }

        private struct DialoguePhase
        {
            public string Name;
            public Func<bool> Condition;
            public Func<Mod, DialogueLine> Builder;

            public DialoguePhase(string name, Func<bool> condition, Func<Mod, DialogueLine> builder)
            {
                Name = name;
                Condition = condition;
                Builder = builder;
            }
        }

        private static List<DialoguePhase> _phases;
        private static List<DialoguePhase> Phases => _phases ??= new List<DialoguePhase>
        {
            // Phase 1: 初次见面
            new DialoguePhase("Phase1",
                () => !MissionAPI.IsAccepted(Missions.Help) && !MissionAPI.IsCompleted(Missions.Help),
                BuildPhase1),

            // Phase 2: 收集书籍后
            new DialoguePhase("Phase2",
                () => (MissionAPI.CanComplete(Missions.Help) && !MissionAPI.IsCompleted(Missions.Help)) ||
                      (MissionAPI.IsCompleted(Missions.Help) && !MissionAPI.IsAccepted(Missions.Tower) && !MissionAPI.IsCompleted(Missions.Tower)),
                BuildPhase2),

            // Phase 3: 建塔后
            new DialoguePhase("Phase3",
                () => (MissionAPI.CanComplete(Missions.Tower) && !MissionAPI.IsCompleted(Missions.Tower)) ||
                      (MissionAPI.IsCompleted(Missions.Tower) && !MissionAPI.IsAccepted(Missions.Chase) && !MissionAPI.IsCompleted(Missions.Chase)),
                BuildPhase3),

            // Phase 4: Boss 击败后
            new DialoguePhase("Phase4",
                () => (MissionAPI.CanComplete(Missions.Chase) && !MissionAPI.IsCompleted(Missions.Chase)) ||
                      (MissionAPI.IsCompleted(Missions.Chase) && !MissionAPI.IsAccepted(Missions.Shimmer) && !MissionAPI.IsCompleted(Missions.Shimmer)),
                BuildPhase4),

            // Phase 5: 归还吊坠
            new DialoguePhase("Phase5",
                () => MissionAPI.IsAccepted(Missions.Shimmer) && Main.LocalPlayer.HasItem(ModContent.ItemType<Lostancientpendant>()),
                BuildPhase5),

            // 任务进行中对话 (Repeats)
            new DialoguePhase("Phase1.Repeat",
                () => MissionAPI.IsAccepted(Missions.Help),
                mod => BuildIdle(mod, "Phase1.Repeat")),

            new DialoguePhase("Phase2.Repeat",
                () => MissionAPI.IsAccepted(Missions.Tower),
                mod => BuildIdle(mod, "Phase2.Repeat")),

            new DialoguePhase("Phase5.Repeat",
                () => MissionAPI.IsAccepted(Missions.Shimmer),
                mod => BuildIdle(mod, "Phase5.Repeat")),

            // Idle (Fallback)
            new DialoguePhase("Idle",
                () => true,
                mod => BuildIdle(mod))
        };

        private const string AvatarPath = "Luxcinder/Content/NPCs/Siay/SiayPortrait";

        private static string L(Mod mod, string key) => mod.GetLocalization($"{NPCInternalName}.Dialogue.{key}").Value;

        // 自动注册系统
        public class SiayMissionSystem : ModSystem
        {
            public override void OnModLoad() => RegisterMissions(Mod);
        }

        public static void RegisterMissions(Mod mod)
        {
            // 注册任务 1: 收集书籍
            MissionRegistry.RegisterMission(Missions.Help, () => new MissionBuilder()
                .Id(Missions.Help)
                .Name(mod.GetLocalization($"{NPCInternalName}.Missions.First_Books.Title"))
                .Description(mod.GetLocalization($"{NPCInternalName}.Missions.First_Books.Description"))
                .Condition(new ItemCollectCondition(ModContent.ItemType<Encyclopedia>(), 1))
                .Condition(new ItemCollectCondition(ModContent.ItemType<ScienceTechnologyANDInnovation>(), 1))
                .Condition(new ItemCollectCondition(ModContent.ItemType<SurvivalGuide>(), 1))
                .Build(),
                // 奖励 - 目前没有定义奖励物品，或者是在对话中处理？
                // 原代码 CompleteMission1 没有任何特殊奖励逻辑，只是状态变更。
                null
            );

            // 注册任务 2: 建造塔
            MissionRegistry.RegisterMission(Missions.Tower, () => new MissionBuilder()
                .Id(Missions.Tower)
                .Name(mod.GetLocalization($"{NPCInternalName}.Missions.Tower.Title"))
                .Description(mod.GetLocalization($"{NPCInternalName}.Missions.Tower.Description"))
                .Condition(new WorldFlagCondition("deepLightTowerPlaced", $"{NPCInternalName}.Missions.Tower.Condition"))
                .Build(),
                null // 完成时似乎没有物品奖励，只有对话推进
            );

            // 注册任务 3: 追逐闪光
            MissionRegistry.RegisterMission(Missions.Chase, () => new MissionBuilder()
                .Id(Missions.Chase)
                .Name(mod.GetLocalization($"{NPCInternalName}.Missions.Chase.Title"))
                .Description(mod.GetLocalization($"{NPCInternalName}.Missions.Chase.Description"))
                .Condition(new WorldFlagCondition("downedNightmareCore", $"{NPCInternalName}.Missions.Chase.Condition"))
                .Build(),
                null
            );

            // 注册任务 4: 寻找 Shimmer
            MissionRegistry.RegisterMission(Missions.Shimmer, () => new MissionBuilder()
                .Id(Missions.Shimmer)
                .Name(mod.GetLocalization($"{NPCInternalName}.Missions.Shimmer.Title"))
                .Description(mod.GetLocalization($"{NPCInternalName}.Missions.Shimmer.Description"))
                .Condition(new BiomeCondition("Shimmer")) // 之后可以改成本地化 Key
                .Build(),
                null
            );
        }

        /// <summary>
        /// 根据任务状态构建对话
        /// </summary>
        public static DialogueLine BuildDialogue(Mod mod)
        {
            foreach (var phase in Phases)
            {
                if (phase.Condition())
                {
                    return phase.Builder(mod);
                }
            }
            return BuildIdle(mod);
        }

        /// <summary>
        /// 构建调试对话，分页显示所有对话阶段
        /// </summary>
        public static DialogueLine BuildDebugDialogue(Mod mod, int pageIndex)
        {
            // 计算分页
            int totalPhases = Phases.Count;
            int totalPages = GetDebugTotalPages();

            if (totalPages == 0)
                return new DialogueLine(() => "No dialogues found.", AvatarPath).OnEnd(NPCChatAPI.Close);

            // 防止 pageIndex 越界
            int normalizedPageIndex = pageIndex < 1 ? 1 : pageIndex;
            int currentPage = (normalizedPageIndex - 1) % totalPages;
            int startIndex = currentPage * DebugItemsPerPage;
            int count = Math.Min(DebugItemsPerPage, totalPhases - startIndex);

            // 构建选项
            var options = new List<Func<string>>();
            var actions = new List<Action>();

            for (int i = 0; i < count; i++)
            {
                int phaseIndex = startIndex + i;
                var phase = Phases[phaseIndex];

                options.Add(() => $"{phaseIndex}: {phase.Name}");
                actions.Add(() =>
                {
                    var dialogue = phase.Builder(mod);
                    NPCChatAPI.JumpTo(dialogue);
                });
            }

            return new DialogueLine(() => $"[Debug Mode] Page {currentPage + 1}/{totalPages} (Total: {totalPhases})", AvatarPath)
                .WithOptions(options.ToArray())
                .OnSelect(idx =>
                {
                    if (idx >= 0 && idx < actions.Count)
                    {
                        actions[idx]();
                    }
                });
        }

        // --- Phase 1: 初次见面 ---
        private static DialogueLine BuildPhase1(Mod mod)
        {
            // 问答选项共用的 hub
            var questionHub = new DialogueLine[1];

            var ansA = new DialogueLine(() => L(mod, "Phase1.AnswerA"), AvatarPath)
                .OnEnd(() => NPCChatAPI.JumpTo(questionHub[0]));
            var ansB = new DialogueLine(() => L(mod, "Phase1.AnswerB"), AvatarPath)
                .OnEnd(() => NPCChatAPI.JumpTo(questionHub[0]));
            var ansC = new DialogueLine(() => L(mod, "Phase1.AnswerC"), AvatarPath)
                .OnEnd(() => NPCChatAPI.JumpTo(questionHub[0]));

            // 后续对话
            var afterQuestions = new DialogueLine(() => L(mod, "Phase1.Line7"), AvatarPath)
                .Say(() => L(mod, "Phase1.Line8"))
                .WithOptions(() => L(mod, "Phase1.Player_NotSavage2"))
                .Say(() => L(mod, "Phase1.Line9"))
                .Say(() => L(mod, "Phase1.Line10"))
                .Say(() => L(mod, "Phase1.Line11"))
                .OnEnd(() =>
                {
                    AcceptMission1(mod);
                    NPCChatAPI.Close();
                });

            var questions = new List<(string, DialogueLine)>
            {
                (L(mod, "Phase1.OptionA"), ansA),
                (L(mod, "Phase1.OptionB"), ansB),
                (L(mod, "Phase1.OptionC"), ansC),
            };

            // 问题 hub - 动态生成选项
            questionHub[0] = new DialogueLine(() => L(mod, "Phase1.Line6"), AvatarPath)
                .OnEnter(() =>
                {
                    // 每次进入时检查是否全部问完
                    if (questions.Count == 0)
                    {
                        NPCChatAPI.JumpTo(afterQuestions);
                    }
                })
                .WithOptions(
                    () => questions.Select<(string, DialogueLine), Func<string>>((t, index) => () => t.Item1).ToArray()
                )
                .OnSelect(idx =>
                {
                    var ans = questions[idx].Item2;
                    questions.RemoveAt(idx);
                    NPCChatAPI.JumpTo(ans);
                });

            return new DialogueLine(() => L(mod, "Phase1.Line1"), AvatarPath)
                .Say(() => L(mod, "Phase1.Line2"))
                .Say(() => L(mod, "Phase1.Line3"))
                .WithOptions(() => L(mod, "Phase1.Player_NotSavage"))
                .Say(() => L(mod, "Phase1.Line4"))
                .WithOptions(() => L(mod, "Phase1.Player_WhoAreYou"))
                .Say(() => L(mod, "Phase1.Line5"))
                .WithOptions(() => L(mod, "Phase1.Player_Amnesia"))
                .Then(questionHub[0]);
        }

        // --- Phase 2: 收集书籍后 ---
        private static DialogueLine BuildPhase2(Mod mod)
        {
            return new DialogueLine(() => L(mod, "Phase2.Line1"), AvatarPath)
                .OnEnter(() => CompleteMission1(mod))
                .Say(() => L(mod, "Phase2.Line2"))
                .Say(() => L(mod, "Phase2.Line3"))
                .Say(() => L(mod, "Phase2.Line4"))
                .WithOptions(() => L(mod, "Phase2.Player_NameQuestion"))
                .Say(() => string.Format(L(mod, "Phase2.Line5"), Main.LocalPlayer.name))
                .Say(() => L(mod, "Phase2.Line6"))
                .Say(() => L(mod, "Phase2.Line7"))
                .Say(() => L(mod, "Phase2.Line8"))
                .Say(() => L(mod, "Phase2.Line9"))
                .Say(() => L(mod, "Phase2.Line10"))
                .OnEnd(() =>
                {
                    AcceptMission2(mod);
                    NPCChatAPI.Close();
                });
        }

        // --- Phase 3: 建塔后 ---
        private static DialogueLine BuildPhase3(Mod mod)
        {
            return new DialogueLine(() => L(mod, "Phase3.Line1"), AvatarPath)
                .OnEnter(() => CompleteMission2(mod))
                .Say(() => L(mod, "Phase3.Line2"))
                .Say(() => L(mod, "Phase3.Line3"))
                .Say(() => L(mod, "Phase3.Line4"))
                .Say(() => L(mod, "Phase3.Line5"))
                .Say(() => L(mod, "Phase3.Line6"))
                .Say(() => L(mod, "Phase3.Line7"))
                .Say(() => L(mod, "Phase3.Line8"))
                .OnEnd(() => AcceptMission3(mod))
                .Say(() => L(mod, "Phase3.Line9"))
                .Say(() => L(mod, "Phase3.Line10"))
                .OnEnd(() =>
                {
                    Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_GiftOrReward(), ModContent.ItemType<IceDagger>());
                    NPCChatAPI.Close();
                });
        }

        // --- Phase 4: Boss 击败后 ---
        private static DialogueLine BuildPhase4(Mod mod)
        {
            return new DialogueLine(() => L(mod, "Phase4.Line1"), AvatarPath)
                .OnEnter(() => CompleteMission3(mod))
                .Say(() => L(mod, "Phase4.Line2"))
                .WithOptions(() => L(mod, "Phase4.Player_Boss"))
                .Say(() => L(mod, "Phase4.Line3"))
                .WithOptions(() => L(mod, "Phase4.Player_Drops"))
                .OnEnd(() =>
                {
                    if (!Main.LocalPlayer.HasItem(ModContent.ItemType<Lostancientpendant>()))
                    {
                        Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_GiftOrReward(), ModContent.ItemType<Lostancientpendant>());
                    }
                })
                .Say(() => L(mod, "Phase4.Line4"))
                .Say(() => L(mod, "Phase4.Line5"))
                .Say(() => L(mod, "Phase4.Line6"))
                .Say(() => L(mod, "Phase4.Line7"))
                .Say(() => L(mod, "Phase4.Line8"))
                .Say(() => L(mod, "Phase4.Line9"))
                .Say(() => L(mod, "Phase4.Line10"))
                .Say(() => L(mod, "Phase4.Line11"))
                .Say(() => L(mod, "Phase4.Line12"))
                .OnEnd(() => AcceptMission4(mod))
                .Say(() => L(mod, "Phase4.Line13"))
                .Say(() => L(mod, "Phase4.Line14"))
                .Say(() => L(mod, "Phase4.Line15"))
                .Say(() => L(mod, "Phase4.Line16"))
                .OnEnd(() => NPCChatAPI.Close());
        }

        // --- Phase 5: 归还吊坠 ---
        private static DialogueLine BuildPhase5(Mod mod)
        {
            return new DialogueLine(() => L(mod, "Phase5.Line1"), AvatarPath)
                .Say(() => L(mod, "Phase5.Line2"))
                .WithOptions(() => L(mod, "Phase5.Player_Whatsup"))
                .Say(() => L(mod, "Phase5.Line3"))
                .Say(() => L(mod, "Phase5.Line4"))
                .Say(() => L(mod, "Phase5.Line5"))
                .WithOptions(() => L(mod, "Phase5.Action_Give"))
                .OnSelect(idx =>
                {
                    var pendantType = ModContent.ItemType<Lostancientpendant>();
                    if (Main.LocalPlayer.HasItem(pendantType))
                    {
                        int index = Main.LocalPlayer.FindItem(pendantType);
                        if (index >= 0)
                            Main.LocalPlayer.inventory[index].TurnToAir();
                    }
                })
                .Say(() => L(mod, "Phase5.Line6"))
                .WithOptions(() => L(mod, "Phase5.Player_Why"))
                .Say(() => L(mod, "Phase5.Line7"))
                .Say(() => L(mod, "Phase5.Line8"))
                .WithOptions(() => L(mod, "Phase5.Player_Huh"))
                .Say(() => L(mod, "Phase5.Line9"))
                .WithOptions(() => L(mod, "Phase5.Player_Sleepy"))
                .Say(() => L(mod, "Phase5.Line10"))
                .Say(() => L(mod, "Phase5.Line11"))
                .Say(() => L(mod, "Phase5.Line12"))
                .OnEnd(() => NPCChatAPI.Close());
        }

        // --- 闲聊 ---
        private static DialogueLine BuildIdle(Mod mod, string repeatKey = null)
        {
            Func<string> randomIdle = () =>
            {
                if (repeatKey != null)
                    return L(mod, repeatKey);
                int r = Main.rand.Next(1, 9);
                return L(mod, $"Idle.{r}");
            };
            return new DialogueLine(randomIdle, AvatarPath)
                .OnEnd(() => NPCChatAPI.Close());
        }

        // --- 任务操作 ---
        private static void AcceptMission1(Mod mod)
        {
            MissionAPI.Accept(Missions.Help);
            LuxUISystem.SetActive<MissionAcceptanceLayer>(true);
        }

        private static void CompleteMission1(Mod mod)
        {
            MissionAPI.Complete(Missions.Help);
        }

        private static void AcceptMission2(Mod mod)
        {
            MissionAPI.Accept(Missions.Tower);
            LuxUISystem.SetActive<MissionAcceptanceLayer>(true);
            Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_GiftOrReward(), ModContent.ItemType<Content.Items.Placement.DeepLightTower>());
        }

        private static void CompleteMission2(Mod mod)
        {
            MissionAPI.Complete(Missions.Tower);
        }

        private static void AcceptMission3(Mod mod)
        {
            MissionAPI.Accept(Missions.Chase);
            LuxUISystem.SetActive<MissionAcceptanceLayer>(true);
        }

        private static void CompleteMission3(Mod mod)
        {
            MissionAPI.Complete(Missions.Chase);
        }

        private static void AcceptMission4(Mod mod)
        {
            MissionAPI.Accept(Missions.Shimmer);
            LuxUISystem.SetActive<MissionAcceptanceLayer>(true);
        }
    }
}
