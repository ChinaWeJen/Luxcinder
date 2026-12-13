using System;
using System.Linq;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Content.DialogueSystem.RaniaDialogue;
using Luxcinder.Content.MainDialogueSystem.Runtime;
using Luxcinder.Functions.Features.Missions.API;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Multiplayer;
using Luxcinder.Functions.Networking;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

/// <summary>Read-only story inspection. Never selects a random idle or updates objectives.</summary>
public sealed class StoryDiagnosticsCommand : ModCommand
{
    public override string Command => "luxstory";
    public override CommandType Type => CommandType.Chat;
    public override string Usage => "/luxstory [missionId]";
    public override string Description => Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.Commands.StoryDiagnostics.Description");

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        Player player = caller.Player;
        bool client = Main.netMode == NetmodeID.MultiplayerClient;
        caller.Reply(client ? "[Story] Client mirror; team data below is the last server snapshot." : "[Story] World authority.");
        StoryStage selected = RaniaStoryFlow.SelectStage(player);
        caller.Reply($"Stage: {selected?.Id ?? "No transition ready (in progress or chapter finished)"}; script: {selected?.Script ?? "idle/progress pool"}");
        caller.Reply($"Active dialogue: {DialogueAPI.State?.Script?.SourcePath ?? "none"}; paragraph: {DialogueAPI.CurrentParagraph?.Name ?? "none"}");
        caller.Reply($"Follow-up completed: {LuxcinderWorld.raniaPhase1FollowupSeen}; carries pendant: {RaniaStoryFlow.CarriesPendant(player)}");

        foreach (StoryStage stage in RaniaStoryFlow.Definition.Stages)
        {
            if (!string.IsNullOrEmpty(stage.CompleteMission))
            {
                var progress = RaniaStoryFlow.Progress(stage.CompleteMission);
                caller.Reply($"{stage.Id}: previous={stage.CompleteMission}, accepted={progress.Accepted}, ready={progress.Ready}, completed={progress.Completed}");
            }
            if (!string.IsNullOrEmpty(stage.AcceptMission))
            {
                var access = MissionRegistry.CheckAccept(stage.AcceptMission, player);
                caller.Reply($"  Accept {stage.AcceptMission}: {access.Code} {access.Detail}");
            }
        }

        string[] ids = args.Length > 0 ? new[] { args[0] } : RaniaStoryFlow.Definition.Stages
            .Select(s => s.AcceptMission).Where(id => !string.IsNullOrEmpty(id)).ToArray();
        if (client)
        {
            LuxNet.RequestMissionTeamProgressBatch(Mod, ids);
            caller.Reply(Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.Commands.StoryDiagnostics.TeamData"));
        }
        foreach (string id in ids)
        {
            var mission = MissionAPI.Get(id);
            caller.Reply($"{id}: {mission?.Status.ToString() ?? "NotAccepted"}");
            if (mission == null) continue;
            var snapshot = ModContent.GetInstance<MissionTeamProgressCache>().GetSnapshot(id);
            if (client) caller.Reply($"  Team snapshot tick: {snapshot?.ServerTick.ToString() ?? "unavailable"}");
            for (int i = 0; i < mission.Conditions.Count; i++)
            {
                var condition = mission.Conditions[i];
                if (condition == null) continue;
                // Custom world objectives may not replicate their private progress to clients.
                string satisfied = client && condition is IMissionWorldObjective
                    ? "server-owned; inspect server snapshot"
                    : condition.IsAccomplished(player).ToString();
                string detail = condition is ItemCollectCondition item
                    ? $"; inventory={player.inventory.Where(x => x.type == item.ItemType).Sum(x => x.stack)}/{item.Amount}, itemType={item.ItemType}"
                    : "";
                caller.Reply($"  [{i}] {condition.GetType().Name}: local={satisfied}{detail}");
                if (client && snapshot != null)
                    foreach (var member in snapshot.Players)
                        if (i < member.Satisfied.Length) caller.Reply($"    {member.Name}: {member.Satisfied[i]}");
            }
        }
    }
}
