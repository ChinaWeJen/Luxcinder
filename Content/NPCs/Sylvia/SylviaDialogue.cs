using System;
using System.Collections.Generic;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Content.Items.Placement;
using Luxcinder.Content.Tiles.Building;
using Luxcinder.Functions.MissionSystem;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.MissionSystem.UI;
using Luxcinder.Functions.NPCChat;
using Luxcinder.Functions.NPCChat.Nodes;
using Luxcinder.Functions.UISystem;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Sylvia
{
    public static class SylviaDialogue
    {
        private const string NPCInternalName = Sylvia.NPCInternalName;
        private const string M_HELP = "Sylvia_Help";
        private const string M_TOWER = "Sylvia_Tower";
        private const string M_CHASE = "Sylvia_ChaseFlash";
        private const string M_SHIMMER = "Sylvia_Shimmer";
        private const string AvatarPath = "Luxcinder/Content/NPCs/Sylvia/SylviaPortrait";

        public static NPCChatControlFlow BuildFlow(Mod mod)
        {
            var flow = new NPCChatControlFlow();
            var player = Main.LocalPlayer;
            var missionPlayer = player.GetModPlayer<MissionPlayer>();

            NPCChatNode startNode = null;

            // Check Mission 1
            if (!IsMissionAccepted(missionPlayer, M_HELP) && !IsMissionCompleted(missionPlayer, M_HELP))
            {
                startNode = BuildPhase1(mod);
            }
            else if (IsMissionCanComplete(player, M_HELP) && !IsMissionCompleted(missionPlayer, M_HELP))
            {
                // Completion of Mission 1 -> Trigger Phase 2
                startNode = BuildPhase2(mod);
            }
            else if (IsMissionCompleted(missionPlayer, M_HELP) && !IsMissionAccepted(missionPlayer, M_TOWER) && !IsMissionCompleted(missionPlayer, M_TOWER))
            {
                startNode = BuildPhase2(mod);
            }
            else if (IsMissionCanComplete(player, M_TOWER) && !IsMissionCompleted(missionPlayer, M_TOWER))
            {
                // Completion of Mission 2 -> Trigger Phase 3
                startNode = BuildPhase3(mod);
            }
            else if (IsMissionCompleted(missionPlayer, M_TOWER) && !IsMissionAccepted(missionPlayer, M_CHASE) && !IsMissionCompleted(missionPlayer, M_CHASE))
            {
                 // Phase 3 Fallback
                 startNode = BuildPhase3(mod);
            }
            else if (IsMissionCanComplete(player, M_CHASE) && !IsMissionCompleted(missionPlayer, M_CHASE))
            {
                // Completion of Mission 3 (Boss Down) -> Trigger Phase 4
                startNode = BuildPhase4(mod);
            }
            else if (IsMissionCompleted(missionPlayer, M_CHASE) && !IsMissionAccepted(missionPlayer, M_SHIMMER) && !IsMissionCompleted(missionPlayer, M_SHIMMER))
            {
                // Phase 4 Fallback
                startNode = BuildPhase4(mod);
            }
            else if (IsMissionAccepted(missionPlayer, M_SHIMMER) && !IsPendantReturned(player))
            {
                startNode = BuildPhase5(mod); 
            }
            else
            {
                // Idle or In-Progress Dialouge
                if (IsMissionAccepted(missionPlayer, M_HELP)) startNode = BuildIdle(mod, "Phase1.Repeat");
                else if (IsMissionAccepted(missionPlayer, M_TOWER)) startNode = BuildIdle(mod, "Phase2.Repeat");
                else if (IsMissionAccepted(missionPlayer, M_SHIMMER)) startNode = BuildIdle(mod, "Phase5.Repeat");
                else startNode = BuildIdle(mod);
            }

            flow.Start(startNode);
            return flow;
        }

        private static bool IsMissionAccepted(MissionPlayer mp, string id)
        {
            return mp.Missions.ContainsKey(id);
        }

        private static bool IsMissionCompleted(MissionPlayer mp, string id)
        {
            return mp.Missions.ContainsKey(id) && mp.Missions[id].Status == MissionStatus.Completed;
        }

        private static bool IsMissionCanComplete(Player player, string missionId)
        {
            var mp = player.GetModPlayer<MissionPlayer>();
            if (!mp.Missions.ContainsKey(missionId)) return false;
            var mission = mp.Missions[missionId];
            return mission.CheckCanComplete(player); // This updates status to CanComplete if true
        }
        
        // Custom flag for Phase 5 completion
        private static bool IsPendantReturned(Player player)
        {
             return !player.HasItem(ModContent.ItemType<Lostancientpendant>());
        }

        private static string L(Mod mod, string key) => mod.GetLocalization($"{NPCInternalName}.Dialogue.{key}").Value;

        // --- Phase 1: First Met ---
        private static NPCChatNode BuildPhase1(Mod mod)
        {
            var n1 = new PlainText(() => L(mod, "Phase1.Line1"), AvatarPath);
            var n2 = new PlainText(() => L(mod, "Phase1.Line2"), AvatarPath);
            var n3 = new PlainText(() => L(mod, "Phase1.Line3"), AvatarPath);
            
            var n_NotSavage = new PlainText(() => L(mod, "Phase1.Player_NotSavage"), AvatarPath);
            var n4 = new PlainText(() => L(mod, "Phase1.Line4"), AvatarPath);
            var n_WhoAreYou = new PlainText(() => L(mod, "Phase1.Player_WhoAreYou"), AvatarPath);
            var n5 = new PlainText(() => L(mod, "Phase1.Line5"), AvatarPath);
            var n_Amnesia = new PlainText(() => L(mod, "Phase1.Player_Amnesia"), AvatarPath);
            var n6 = new PlainText(() => L(mod, "Phase1.Line6"), AvatarPath);

            // Questions A, B, C
            var n_AnsA = new PlainText(() => L(mod, "Phase1.AnswerA"), AvatarPath);
            var n_AnsB = new PlainText(() => L(mod, "Phase1.AnswerB"), AvatarPath);
            var n_AnsC = new PlainText(() => L(mod, "Phase1.AnswerC"), AvatarPath);

            var n_Questions = new ExhaustiveOptionsNode(() => L(mod, "Phase1.Line6"), new List<(Func<string>, NPCChatNode)> {
                (() => L(mod, "Phase1.OptionA"), n_AnsA),
                (() => L(mod, "Phase1.OptionB"), n_AnsB),
                (() => L(mod, "Phase1.OptionC"), n_AnsC),
            }, AvatarPath);
            
            var n7 = new PlainText(() => L(mod, "Phase1.Line7"), AvatarPath);
            var n8 = new PlainText(() => L(mod, "Phase1.Line8"), AvatarPath);
            var n_NotSavage2 = new PlainText(() => L(mod, "Phase1.Player_NotSavage2"), AvatarPath);
            var n9 = new PlainText(() => L(mod, "Phase1.Line9"), AvatarPath);
            var n10 = new PlainText(() => L(mod, "Phase1.Line10"), AvatarPath);
            var n11 = new PlainText(() => L(mod, "Phase1.Line11"), AvatarPath);
            
            n1.Next = n2;
            n2.Next = n3;
            n3.Next = n_NotSavage;
            n_NotSavage.Next = n4;
            n4.Next = n_WhoAreYou;
            n_WhoAreYou.Next = n5;
            n5.Next = n_Amnesia;
            n_Amnesia.Next = n6;
            n6.Next = n_Questions;
            n_Questions.Next = n7;
            n7.Next = n8;
            n8.Next = n_NotSavage2;
            n_NotSavage2.Next = n9;
            n9.Next = n10;
            n10.Next = n11; 
            n11.Next = null;
            
            n10.OnUserChooseOption += (idx) => {
                 AcceptMission1(mod);
            };

            return n1;
        }

        // --- Phase 2: After Books ---
        private static NPCChatNode BuildPhase2(Mod mod)
        {
            var n1 = new PlainText(() => L(mod, "Phase2.Line1"), AvatarPath);
            var n2 = new PlainText(() => L(mod, "Phase2.Line2"), AvatarPath);
            var n3 = new PlainText(() => L(mod, "Phase2.Line3"), AvatarPath);
            var n4 = new PlainText(() => L(mod, "Phase2.Line4"), AvatarPath);
            var n_NameQ = new PlainText(() => L(mod, "Phase2.Player_NameQuestion"), AvatarPath);
            
            var n5 = new PlainText(() => string.Format(L(mod, "Phase2.Line5"), Main.LocalPlayer.name), AvatarPath);
            
            var n6 = new PlainText(() => L(mod, "Phase2.Line6"), AvatarPath);
            var n7 = new PlainText(() => L(mod, "Phase2.Line7"), AvatarPath);
            var n8 = new PlainText(() => L(mod, "Phase2.Line8"), AvatarPath);
            var n9 = new PlainText(() => L(mod, "Phase2.Line9"), AvatarPath);
            var n10 = new PlainText(() => L(mod, "Phase2.Line10"), AvatarPath);

            n1.Next = n2;
            n2.Next = n3;
            n3.Next = n4;
            n4.Next = n_NameQ;
            n_NameQ.Next = n5;
            n5.Next = n6;
            n6.Next = n7;
            n7.Next = n8; 
            n8.Next = n9; 
            n9.Next = n10; 

            n1.OnUserChooseOption += (idx) => {
                 CompleteMission1(mod);
            };
            
            n10.OnUserChooseOption += (idx) => {
                 AcceptMission2(mod);
            };

            return n1;
        }

        // --- Phase 3: After Tower ---
        private static NPCChatNode BuildPhase3(Mod mod)
        {
            var n1 = new PlainText(() => L(mod, "Phase3.Line1"), AvatarPath);
            var n2 = new PlainText(() => L(mod, "Phase3.Line2"), AvatarPath);
            var n3 = new PlainText(() => L(mod, "Phase3.Line3"), AvatarPath);
            var n4 = new PlainText(() => L(mod, "Phase3.Line4"), AvatarPath);
            var n5 = new PlainText(() => L(mod, "Phase3.Line5"), AvatarPath);
            var n6 = new PlainText(() => L(mod, "Phase3.Line6"), AvatarPath);
            var n7 = new PlainText(() => L(mod, "Phase3.Line7"), AvatarPath);
            var n8 = new PlainText(() => L(mod, "Phase3.Line8"), AvatarPath);
            
            var n9 = new PlainText(() => L(mod, "Phase3.Line9"), AvatarPath);
            var n10 = new PlainText(() => L(mod, "Phase3.Line10"), AvatarPath);

            n1.Next = n2;
            n2.Next = n3;
            n3.Next = n4;
            n4.Next = n5;
            n5.Next = n6;
            n6.Next = n7;
            n7.Next = n8;
            n8.Next = n9;
            n9.Next = n10;

            n1.OnUserChooseOption += (idx) => {
                 CompleteMission2(mod);
            };

            n8.OnUserChooseOption += (idx) => {
                AcceptMission3(mod);
            };

            n10.OnUserChooseOption += (idx) => {
                 Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_GiftOrReward(), ModContent.ItemType<IceDagger>());
            };

            return n1;
        }

        // --- Phase 4: After Boss ---
        private static NPCChatNode BuildPhase4(Mod mod)
        {
            var n1 = new PlainText(() => L(mod, "Phase4.Line1"), AvatarPath);
            var n2 = new PlainText(() => L(mod, "Phase4.Line2"), AvatarPath);
            var n_Boss = new PlainText(() => L(mod, "Phase4.Player_Boss"), AvatarPath);
            var n3 = new PlainText(() => L(mod, "Phase4.Line3"), AvatarPath);
            var n_Drops = new PlainText(() => L(mod, "Phase4.Player_Drops"), AvatarPath);
            var n4 = new PlainText(() => L(mod, "Phase4.Line4"), AvatarPath); 
            var n5 = new PlainText(() => L(mod, "Phase4.Line5"), AvatarPath); 
            var n6 = new PlainText(() => L(mod, "Phase4.Line6"), AvatarPath);
            var n7 = new PlainText(() => L(mod, "Phase4.Line7"), AvatarPath);
            var n8 = new PlainText(() => L(mod, "Phase4.Line8"), AvatarPath);
            var n9 = new PlainText(() => L(mod, "Phase4.Line9"), AvatarPath);
            var n10 = new PlainText(() => L(mod, "Phase4.Line10"), AvatarPath); 
            var n11 = new PlainText(() => L(mod, "Phase4.Line11"), AvatarPath);
            var n12 = new PlainText(() => L(mod, "Phase4.Line12"), AvatarPath); 

            var n13 = new PlainText(() => L(mod, "Phase4.Line13"), AvatarPath); 
            var n14 = new PlainText(() => L(mod, "Phase4.Line14"), AvatarPath);
            var n15 = new PlainText(() => L(mod, "Phase4.Line15"), AvatarPath);
            var n16 = new PlainText(() => L(mod, "Phase4.Line16"), AvatarPath);

            n1.Next = n2;
            n2.Next = n_Boss;
            n_Boss.Next = n3;
            n3.Next = n_Drops;
            n_Drops.Next = n4;
            n4.Next = n5;
            n5.Next = n6;
            n6.Next = n7;
            n7.Next = n8;
            n8.Next = n9;
            n9.Next = n10;
            n10.Next = n11;
            n11.Next = n12;
            n12.Next = n13;
            n13.Next = n14;
            n14.Next = n15;
            n15.Next = n16;

            n1.OnUserChooseOption += (idx) => {
                CompleteMission3(mod);
            };

            n_Drops.OnUserChooseOption += (idx) => {
                 if (!Main.LocalPlayer.HasItem(ModContent.ItemType<Lostancientpendant>()))
                 {
                     Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_GiftOrReward(), ModContent.ItemType<Lostancientpendant>());
                 }
            };

            n12.OnUserChooseOption += (idx) => {
                 AcceptMission4(mod);
            };

            return n1;
        }

        // --- Phase 5: Return Pendant ---
        private static NPCChatNode BuildPhase5(Mod mod)
        {
            var n1 = new PlainText(() => L(mod, "Phase5.Line1"), AvatarPath);
            var n2 = new PlainText(() => L(mod, "Phase5.Line2"), AvatarPath);
            var n_Whatsup = new PlainText(() => L(mod, "Phase5.Player_Whatsup"), AvatarPath);
            var n3 = new PlainText(() => L(mod, "Phase5.Line3"), AvatarPath);
            var n4 = new PlainText(() => L(mod, "Phase5.Line4"), AvatarPath);
            var n5 = new PlainText(() => L(mod, "Phase5.Line5"), AvatarPath);
            
            var n6 = new PlainText(() => L(mod, "Phase5.Line6"), AvatarPath);
            
            var n_ActionGive = new ExhaustiveOptionsNode(() => L(mod, "Phase5.Line5"), new List<(Func<string>, NPCChatNode)> {
                (() => L(mod, "Phase5.Action_Give"), n6)
            }, AvatarPath);

            var n_Why = new PlainText(() => L(mod, "Phase5.Player_Why"), AvatarPath);
            var n7 = new PlainText(() => L(mod, "Phase5.Line7"), AvatarPath);
            var n8 = new PlainText(() => L(mod, "Phase5.Line8"), AvatarPath);
            var n_Huh = new PlainText(() => L(mod, "Phase5.Player_Huh"), AvatarPath);
            var n9 = new PlainText(() => L(mod, "Phase5.Line9"), AvatarPath);
            var n_Sleepy = new PlainText(() => L(mod, "Phase5.Player_Sleepy"), AvatarPath);
            var n10 = new PlainText(() => L(mod, "Phase5.Line10"), AvatarPath);
            var n11 = new PlainText(() => L(mod, "Phase5.Line11"), AvatarPath);
            var n12 = new PlainText(() => L(mod, "Phase5.Line12"), AvatarPath);

            n1.Next = n2;
            n2.Next = n_Whatsup;
            n_Whatsup.Next = n3;
            n3.Next = n4;
            n4.Next = n5;
            n5.Next = n_ActionGive;
            n6.Next = n_Why;
            n_Why.Next = n7;
            n7.Next = n8;
            n8.Next = n_Huh;
            n_Huh.Next = n9;
            n9.Next = n_Sleepy;
            n_Sleepy.Next = n10;
            n10.Next = n11;
            n11.Next = n12;
            n12.Next = null;

            n_ActionGive.OnUserChooseOption += (idx) => {
                  var pendantType = ModContent.ItemType<Lostancientpendant>();
                  if (Main.LocalPlayer.HasItem(pendantType))
                  {
                      int index = Main.LocalPlayer.FindItem(pendantType);
                      if (index >= 0) Main.LocalPlayer.inventory[index].TurnToAir();
                  }
            };

            return n1;
        }
        
        // --- Idle ---
        private static NPCChatNode BuildIdle(Mod mod, string repeatKey = null)
        {
            Func<string> randomIdle = () => {
                if (repeatKey != null) return L(mod, repeatKey);
                int r = Main.rand.Next(1, 9); 
                return L(mod, $"Idle.{r}");
            };
            
            return new PlainText(randomIdle, AvatarPath);
        }

        // --- Mission Actions ---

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
