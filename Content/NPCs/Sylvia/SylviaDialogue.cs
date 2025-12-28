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

namespace Luxcinder.Content.NPCs.Sylvia
{
    /// <summary>
    /// Sylvia NPC 对话逻辑
    /// </summary>
    public static class SylviaDialogue
    {
        private const string NPCInternalName = Sylvia.NPCInternalName;
        private const string M_HELP = "Sylvia_Help";
        private const string M_TOWER = "Sylvia_Tower";
        private const string M_CHASE = "Sylvia_ChaseFlash";
        private const string M_SHIMMER = "Sylvia_Shimmer";
        private const string AvatarPath = "Luxcinder/Content/NPCs/Sylvia/SylviaPortrait";

        private static string L(Mod mod, string key) => mod.GetLocalization($"{NPCInternalName}.Dialogue.{key}").Value;

        /// <summary>
        /// 根据任务状态构建对话
        /// </summary>
        public static DialogueLine BuildDialogue(Mod mod)
        {
            var player = Main.LocalPlayer;
            var missionPlayer = player.GetModPlayer<MissionPlayer>();

            // Phase 1: 初次见面
            if (!missionPlayer.IsMissionAccepted(M_HELP) && !missionPlayer.IsMissionCompleted(M_HELP))
            {
                return BuildPhase1(mod);
            }
            // Phase 2: 收集书籍后
            if (missionPlayer.IsMissionCanComplete(M_HELP) && !missionPlayer.IsMissionCompleted(M_HELP))
            {
                return BuildPhase2(mod);
            }
            if (missionPlayer.IsMissionCompleted(M_HELP) && !missionPlayer.IsMissionAccepted(M_TOWER) && !missionPlayer.IsMissionCompleted(M_TOWER))
            {
                return BuildPhase2(mod);
            }
            // Phase 3: 建塔后
            if (missionPlayer.IsMissionCanComplete(M_TOWER) && !missionPlayer.IsMissionCompleted(M_TOWER))
            {
                return BuildPhase3(mod);
            }
            if (missionPlayer.IsMissionCompleted(M_TOWER) && !missionPlayer.IsMissionAccepted(M_CHASE) && !missionPlayer.IsMissionCompleted(M_CHASE))
            {
                return BuildPhase3(mod);
            }
            // Phase 4: Boss 击败后
            if (missionPlayer.IsMissionCanComplete(M_CHASE) && !missionPlayer.IsMissionCompleted(M_CHASE))
            {
                return BuildPhase4(mod);
            }
            if (missionPlayer.IsMissionCompleted(M_CHASE) && !missionPlayer.IsMissionAccepted(M_SHIMMER) && !missionPlayer.IsMissionCompleted(M_SHIMMER))
            {
                return BuildPhase4(mod);
            }
            // Phase 5: 归还吊坠
            if (missionPlayer.IsMissionAccepted(M_SHIMMER) && player.HasItem(ModContent.ItemType<Lostancientpendant>()))
            {
                return BuildPhase5(mod);
            }
            // 任务进行中对话
            if (missionPlayer.IsMissionAccepted(M_HELP)) return BuildIdle(mod, "Phase1.Repeat");
            if (missionPlayer.IsMissionAccepted(M_TOWER)) return BuildIdle(mod, "Phase2.Repeat");
            if (missionPlayer.IsMissionAccepted(M_SHIMMER)) return BuildIdle(mod, "Phase5.Repeat");

            return BuildIdle(mod);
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
                .Say(() => L(mod, "Phase1.Player_NotSavage2"))
                .Say(() => L(mod, "Phase1.Line9"))
                .Say(() => L(mod, "Phase1.Line10"))
                .Say(() => L(mod, "Phase1.Line11"))
                .OnEnd(() => {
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
                .OnEnter(() => {
                    // 每次进入时检查是否全部问完
                    if (questions.Count == 0)
                    {
                        NPCChatAPI.JumpTo(afterQuestions);
                    }
                })
                .WithOptions(
                    () => questions.Select<(string, DialogueLine), Func<string>>((t, index) => () => t.Item1).ToArray()
                )
                .OnSelect(idx => {
                    var ans = questions[idx].Item2;
                    questions.RemoveAt(idx);
                    NPCChatAPI.JumpTo(ans);
                });

            return new DialogueLine(() => L(mod, "Phase1.Line1"), AvatarPath)
                .Say(() => L(mod, "Phase1.Line2"))
                .Say(() => L(mod, "Phase1.Line3"))
                .Say(() => L(mod, "Phase1.Player_NotSavage"))
                .Say(() => L(mod, "Phase1.Line4"))
                .Say(() => L(mod, "Phase1.Player_WhoAreYou"))
                .Say(() => L(mod, "Phase1.Line5"))
                .Say(() => L(mod, "Phase1.Player_Amnesia"))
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
                .Say(() => L(mod, "Phase2.Player_NameQuestion"))
                .Say(() => string.Format(L(mod, "Phase2.Line5"), Main.LocalPlayer.name))
                .Say(() => L(mod, "Phase2.Line6"))
                .Say(() => L(mod, "Phase2.Line7"))
                .Say(() => L(mod, "Phase2.Line8"))
                .Say(() => L(mod, "Phase2.Line9"))
                .Say(() => L(mod, "Phase2.Line10"))
                .OnEnd(() => {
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
                .OnEnd(() => {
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
                .Say(() => L(mod, "Phase4.Player_Boss"))
                .Say(() => L(mod, "Phase4.Line3"))
                .Say(() => L(mod, "Phase4.Player_Drops"))
                .OnEnd(() => {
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
                .Say(() => L(mod, "Phase5.Player_Whatsup"))
                .Say(() => L(mod, "Phase5.Line3"))
                .Say(() => L(mod, "Phase5.Line4"))
                .Say(() => L(mod, "Phase5.Line5"))
                .WithOptions(() => L(mod, "Phase5.Action_Give"))
                .OnSelect(idx => {
                    var pendantType = ModContent.ItemType<Lostancientpendant>();
                    if (Main.LocalPlayer.HasItem(pendantType))
                    {
                        int index = Main.LocalPlayer.FindItem(pendantType);
                        if (index >= 0) Main.LocalPlayer.inventory[index].TurnToAir();
                    }
                })
                .Say(() => L(mod, "Phase5.Line6"))
                .Say(() => L(mod, "Phase5.Player_Why"))
                .Say(() => L(mod, "Phase5.Line7"))
                .Say(() => L(mod, "Phase5.Line8"))
                .Say(() => L(mod, "Phase5.Player_Huh"))
                .Say(() => L(mod, "Phase5.Line9"))
                .Say(() => L(mod, "Phase5.Player_Sleepy"))
                .Say(() => L(mod, "Phase5.Line10"))
                .Say(() => L(mod, "Phase5.Line11"))
                .Say(() => L(mod, "Phase5.Line12"))
                .OnEnd(() => NPCChatAPI.Close());
        }

        // --- 闲聊 ---
        private static DialogueLine BuildIdle(Mod mod, string repeatKey = null)
        {
            Func<string> randomIdle = () => {
                if (repeatKey != null) return L(mod, repeatKey);
                int r = Main.rand.Next(1, 9);
                return L(mod, $"Idle.{r}");
            };
            return new DialogueLine(randomIdle, AvatarPath)
                .OnEnd(() => NPCChatAPI.Close());
        }

        // --- 任务操作 ---
        private static void AcceptMission1(Mod mod)
        {
            var m = new Mission {
                Id = M_HELP,
                Name = mod.GetLocalization($"{NPCInternalName}.Missions.First_Books.Title"),
                Description = mod.GetLocalization($"{NPCInternalName}.Missions.First_Books.Description"),
                Status = MissionStatus.NotAccepted,
                Conditions = new List<MissionCondition> {
                    new ItemCollectCondition(ModContent.ItemType<Encyclopedia>(), 1),
                    new ItemCollectCondition(ModContent.ItemType<ScienceTechnologyANDInnovation>(), 1),
                    new ItemCollectCondition(ModContent.ItemType<SurvivalGuide>(), 1)
                }
            };
            Main.LocalPlayer.GetModPlayer<MissionPlayer>().AcceptMission(m);
            LuxUISystem.SetActive<MissionPageUI_InventoryLayer>(true);
        }

        private static void CompleteMission1(Mod mod)
        {
            Main.LocalPlayer.GetModPlayer<MissionPlayer>().CompleteMission(M_HELP);
        }

        private static void AcceptMission2(Mod mod)
        {
            var m = new Mission {
                Id = M_TOWER,
                Name = mod.GetLocalization($"{NPCInternalName}.Missions.Tower.Title"),
                Description = mod.GetLocalization($"{NPCInternalName}.Missions.Tower.Description"),
                Status = MissionStatus.NotAccepted,
                Conditions = new List<MissionCondition> {
                    new WorldFlagCondition("deepLightTowerPlaced", $"{NPCInternalName}.Missions.Tower.Condition")
                }
            };
            Main.LocalPlayer.GetModPlayer<MissionPlayer>().AcceptMission(m);
            LuxUISystem.SetActive<MissionPageUI_InventoryLayer>(true);
            Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_GiftOrReward(), ModContent.ItemType<global::Luxcinder.Content.Items.Placement.DeepLightTower>());
        }

        private static void CompleteMission2(Mod mod)
        {
            Main.LocalPlayer.GetModPlayer<MissionPlayer>().CompleteMission(M_TOWER);
        }

        private static void AcceptMission3(Mod mod)
        {
            var m = new Mission {
                Id = M_CHASE,
                Name = mod.GetLocalization($"{NPCInternalName}.Missions.Chase.Title"),
                Description = mod.GetLocalization($"{NPCInternalName}.Missions.Chase.Description"),
                Status = MissionStatus.NotAccepted,
                Conditions = new List<MissionCondition> {
                    new WorldFlagCondition("downedNightmareCorruption", $"{NPCInternalName}.Missions.Chase.Condition")
                }
            };
            Main.LocalPlayer.GetModPlayer<MissionPlayer>().AcceptMission(m);
            LuxUISystem.SetActive<MissionPageUI_InventoryLayer>(true);
        }

        private static void CompleteMission3(Mod mod)
        {
            Main.LocalPlayer.GetModPlayer<MissionPlayer>().CompleteMission(M_CHASE);
        }

        private static void AcceptMission4(Mod mod)
        {
            var m = new Mission {
                Id = M_SHIMMER,
                Name = mod.GetLocalization($"{NPCInternalName}.Missions.Shimmer.Title"),
                Description = mod.GetLocalization($"{NPCInternalName}.Missions.Shimmer.Description"),
                Status = MissionStatus.NotAccepted,
                Conditions = new List<MissionCondition> {
                    new BiomeCondition("Shimmer")
                }
            };
            Main.LocalPlayer.GetModPlayer<MissionPlayer>().AcceptMission(m);
            LuxUISystem.SetActive<MissionPageUI_InventoryLayer>(true);
        }
    }
}
