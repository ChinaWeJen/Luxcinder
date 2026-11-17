using System;
using System.Collections.Generic;
using System.Linq;

namespace Luxcinder.Functions.Features.Missions.Core;

public readonly record struct StoryMissionProgress(bool Accepted, bool Ready, bool Completed);

public sealed record StoryStage(string Id, string Script, string CompleteMission, string AcceptMission);

/// <summary>Ordered story transitions. Selection is read-only; effects remain in mission commands.</summary>
public sealed class StoryFlowDefinition
{
    public IReadOnlyList<StoryStage> Stages { get; }

    public StoryFlowDefinition(params StoryStage[] stages)
    {
        if (stages == null || stages.Length == 0)
            throw new ArgumentException("A story flow must contain stages.", nameof(stages));
        if (stages.Any(s => s == null || string.IsNullOrWhiteSpace(s.Id) || string.IsNullOrWhiteSpace(s.Script)) ||
            stages.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count() != stages.Length)
            throw new ArgumentException("Stage IDs must be unique and scripts must be specified.", nameof(stages));
        for (int i = 1; i < stages.Length; i++)
            if (string.IsNullOrEmpty(stages[i].CompleteMission) ||
                stages[i].CompleteMission != stages[i - 1].AcceptMission)
                throw new ArgumentException("Each stage must complete the preceding stage's mission.", nameof(stages));
        Stages = Array.AsReadOnly((StoryStage[])stages.Clone());
    }

    public StoryStage Select(Func<string, StoryMissionProgress> progress, Func<StoryStage, bool> canEnter)
    {
        // Later stages win when old saves contain multiple completed objectives.
        for (int i = Stages.Count - 1; i >= 0; i--)
        {
            StoryStage stage = Stages[i];
            if (!string.IsNullOrEmpty(stage.AcceptMission) && progress(stage.AcceptMission).Accepted)
                continue;
            if (string.IsNullOrEmpty(stage.CompleteMission))
            {
                if (canEnter(stage)) return stage;
                continue;
            }
            StoryMissionProgress previous = progress(stage.CompleteMission);
            if ((previous.Ready || previous.Completed) &&
                !(string.IsNullOrEmpty(stage.AcceptMission) && previous.Completed) && canEnter(stage))
                return stage;
        }
        return null;
    }
}
