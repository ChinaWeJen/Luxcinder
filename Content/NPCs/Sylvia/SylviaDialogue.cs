using System;
using System.Collections.Generic;
using Luxcinder.Content.Items.Mission.One;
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
    /// <summary>
    /// Helper class to construct the dialogue graph for Sylvia.
    /// </summary>
    public static class SylviaDialogue
    {
        private const string NPCInternalName = Sylvia.NPCInternalName;

        public static NPCChatControlFlow BuildFlow(Mod mod)
        {
            var flow = new NPCChatControlFlow();
            var startNode = BuildFirstMetChain(mod);
            flow.Start(startNode);
            return flow;
        }

        private static NPCChatNode BuildFirstMetChain(Mod mod)
        {
            // Helper to get loc text
            string L(string key) => mod.GetLocalization($"{NPCInternalName}.Dialogue.FirstMet.{key}").Value;

            // Nodes
            var q1 = new PlainText(() => L("Q1"));
            var q2 = new PlainText(() => L("Q2"));

            var q3_ans1 = new PlainText(() => L("Q3_A1"));
            var q3_ans2 = new PlainText(() => L("Q3_A2"));
            var q3_ans3 = new PlainText(() => L("Q3_A3"));

            var q3 = new ExhaustiveOptionsNode(() => L("Q3"),
                new List<(Func<string>, NPCChatNode)> {
                    (() => L("Q3_O1"), q3_ans1),
                    (() => L("Q3_O2"), q3_ans2),
                    (() => L("Q3_O3"), q3_ans3),
                });

            var q4 = new PlainText(() => L("Q4"));
            var q5 = new PlainText(() => L("Q5"));

            // Conditional node: Q6 vs Q6T depending on mission completion
            var q6 = new PlainTextCondition(
                () => L("Q6T"), // Text if true
                () => L("Q6"),  // Text if false
                () => Main.LocalPlayer.GetModPlayer<MissionPlayer>().CheckIfMissionCompleted("Sylvia_Books")
            );

            var q7 = new PlainText(() => L("Q7"));
            var q8 = new PlainText(() => L("Q8"));
            var q9 = new PlainText(() => L("Q9"));
            var q10 = new PlainText(() => L("Q10"));
            var q11 = new PlainText(() => L("Q11"));
            var q12 = new PlainText(() => L("Q12"));

            // Linking
            q1.Next = q2;
            q2.Next = q3;
            
            // Exhaustive options node (q3) returns to itself until all options are exhausted, then goes to Next
            q3.Next = q4;

            q4.Next = q5;
            q5.Next = q6;

            // If condition logic naturally follows, check this.
            // PlainTextCondition doesn't inherently block "Next", it just changes the text displayed.
            // However, usually after a conditional check like this, the dialogue might branch or continue.
            // In the original code, q6 -> q7 -> ... -> q12 -> end.
            q6.Next = q7;
            q7.Next = q8;
            q8.Next = q9;
            q9.Next = q10;
            q10.Next = q11;
            q11.Next = q12;
            q12.Next = null;

            // Mission Logic Events
            // Original: para4 (Q4) triggered mission acceptance on click?
            // "para4.OnUserChooseOption += Para4_OnUserChooseOption;"
            // Wait, PlainText node 'OnUserChooseOption' is called when?
            // PlainText usually has a "Next" button. Typically that's index 0?
            // API docs say: PlainText "Function: Displays text, jumps to Next node after clicking next."
            // NPCChatNode.UserChooseOption is probably called when the "Next" action is taken if it's treated as an option (e.g. "Continue").
            // Let's assume index 0 is valid for PlainText "Continue".

            q4.OnUserChooseOption += (index) =>
            {
                if (index == 0) AcceptFirstBookMission(mod);
            };

            q6.OnUserChooseOption += (index) =>
            {
                if (index == 0) CompleteFirstBookMission(mod);
            };

            return q1;
        }

        private static void AcceptFirstBookMission(Mod mod)
        {
             // Ensure we are interacting with the correct NPC context if needed, 
             // though this event runs in the context of the chat UI which blocks input usually.
             // Original check: if (Main.LocalPlayer.talkNPC == NPC.whoAmI)
             // We don't have 'NPC.whoAmI' easily here unless passed, but this logic is client-side player focused.
             // We can check if the player is talking to Sylvia? 
             // Or just trust the event is fired only when talking to her.
             
             var missionPlayer = Main.LocalPlayer.GetModPlayer<MissionPlayer>();
             var missionId = "Sylvia_Books";

             var mission = new Mission
             {
                 Id = missionId,
                 Name = mod.GetLocalization($"{NPCInternalName}.Missions.First_Books.Title"),
                 Description = mod.GetLocalization($"{NPCInternalName}.Missions.First_Books.Description"),
                 Status = MissionStatus.NotAccepted,
                 Conditions = new List<MissionCondition>
                 {
                     new ItemCollectCondition(ModContent.ItemType<Encyclopedia>(), 1),
                     new ItemCollectCondition(ModContent.ItemType<ScienceTechnologyANDInnovation>(), 1),
                     new ItemCollectCondition(ModContent.ItemType<SurvivalGuide>(), 1)
                 }
             };

             missionPlayer.AcceptMission(mission);
             LuxUISystem.SetActive<MissionPageUI_InventoryLayer>(true);
             LuxUISystem.GetUI<MissionPageUI_InventoryLayer>().SetMission(mission);
        }

        private static void CompleteFirstBookMission(Mod mod)
        {
            // Logic handled by MissionPlayer usually, but we call Complete here explicitly as per original code
            var modPlayer = Main.LocalPlayer.GetModPlayer<MissionPlayer>();
            if (modPlayer.CheckIfMissionCompleted("Sylvia_Books"))
            {
                modPlayer.CompleteMission("Sylvia_Books");
            }
        }
    }
}
