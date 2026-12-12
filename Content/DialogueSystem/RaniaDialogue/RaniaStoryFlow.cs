using System;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.MainDialogueSystem.Runtime;
using Luxcinder.Functions.Features.Missions.API;
using Luxcinder.Functions.Features.Missions.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.TownNPCs.Rania;

namespace Luxcinder.Content.DialogueSystem.RaniaDialogue;

internal static class RaniaStoryFlow
{
    internal const string DialoguePath = "Content/DialogueSystem/RaniaDialogue/Dialogues/";
    internal const string FollowupScript = DialoguePath + "Phase1_AfterAccepted";
    internal static readonly StoryFlowDefinition Definition = new(
        new("Meet", DialoguePath + "Phase1_Meet", null, RaniaMissions.Help),
        new("BooksReturned", DialoguePath + "Phase2_HelpDone", RaniaMissions.Help, RaniaMissions.Tower),
        new("ShelterBuilt", DialoguePath + "Phase3_TowerDone", RaniaMissions.Tower, RaniaMissions.Chase),
        new("BossDefeated", DialoguePath + "Phase4_BossKilled", RaniaMissions.Chase, RaniaMissions.Shimmer),
        new("PendantReturned", DialoguePath + "Phase5_Return", RaniaMissions.Shimmer, null));

    internal static StoryStage SelectStage(Player player) => Definition.Select(Progress,
        stage => !RequiresPendant(stage) || CarriesPendant(player));

    private static bool RequiresPendant(StoryStage stage)
        => stage.CompleteMission == RaniaMissions.Chase || stage.CompleteMission == RaniaMissions.Shimmer;

    internal static StoryMissionProgress Progress(string id)
        => new(MissionAPI.IsAccepted(id), MissionAPI.CanComplete(id), MissionAPI.IsCompleted(id));

    internal static bool CarriesPendant(Player player)
        => player != null && player.active && player.HasItem(ModContent.ItemType<Lostancientpendant>());

    internal static void RegisterAccessRules()
    {
        foreach (StoryStage stage in Definition.Stages)
        {
            if (string.IsNullOrEmpty(stage.AcceptMission)) continue;
            MissionRegistry.RegisterAcceptRule(stage.AcceptMission, player => CheckAccept(stage, player));
        }
    }

    internal static MissionOperationResult CheckAccept(StoryStage stage, Player player)
    {
        if (player == null || !player.active) return new(MissionOperationCode.InvalidPlayer);
        if (!string.IsNullOrEmpty(stage.CompleteMission) && !MissionAPI.IsCompleted(stage.CompleteMission))
            return new(MissionOperationCode.PrerequisiteNotCompleted, stage.CompleteMission);
        if (!IsNearRania(player)) return new(MissionOperationCode.TooFarFromQuestGiver, nameof(Rania));
        if (RequiresPendant(stage) && !CarriesPendant(player))
            return new(MissionOperationCode.MissingRequiredItem, nameof(Lostancientpendant));
        return MissionOperationResult.Success;
    }

    private static bool IsNearRania(Player player)
    {
        int type = ModContent.NPCType<Rania>();
        foreach (NPC npc in Main.npc)
            if (npc != null && npc.active && npc.type == type &&
                Vector2.DistanceSquared(player.Center, npc.Center) <= 500f * 500f) return true;
        return false;
    }

    internal static void OnDialogueCompleted(string scriptPath)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient ||
            !string.Equals(DialogueProgressSnapshot.NormalizeScriptKey(scriptPath).Replace('\\', '/'),
                DialogueProgressSnapshot.NormalizeScriptKey(FollowupScript), StringComparison.OrdinalIgnoreCase) ||
            !MissionAPI.IsAccepted(RaniaMissions.Help) || LuxcinderWorld.raniaPhase1FollowupSeen) return;
        LuxcinderWorld.raniaPhase1FollowupSeen = true;
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.WorldData);
    }
}
