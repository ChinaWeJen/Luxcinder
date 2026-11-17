using Luxcinder.Functions.Features.Missions.Core;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class StoryFlowTests
{
    private static StoryFlowDefinition Flow() => new(
        new("Meet", "meet", null, "books"),
        new("Build", "build", "books", "shelter"),
        new("Return", "return", "shelter", null));

    [Fact]
    public void UnacceptedStoryStartsAtMeeting()
        => Assert.Equal("Meet", Flow().Select(_ => default, _ => true)?.Id);

    [Fact]
    public void CompletedPreviousMissionCanResumeBeforeNextAcceptance()
    {
        StoryMissionProgress Progress(string id) => id == "books" ? new(true, false, true) : default;
        Assert.Equal("Build", Flow().Select(Progress, _ => true)?.Id);
    }

    [Fact]
    public void AcceptedNextMissionDoesNotReplayItsIntroduction()
    {
        StoryMissionProgress Progress(string id) => id == "books" ? new(true, false, true) : new(true, false, false);
        Assert.Null(Flow().Select(Progress, _ => true));
    }

    [Fact]
    public void PlayerSpecificGateBlocksReadyFinalTurnIn()
    {
        StoryMissionProgress Progress(string id) => id == "books" ? new(true, false, true) : new(true, true, false);
        Assert.Null(Flow().Select(Progress, s => s.Id != "Return"));
        Assert.Equal("Return", Flow().Select(Progress, _ => true)?.Id);
    }

    [Fact]
    public void CompletedFinalMissionDoesNotReplayEnding()
        => Assert.Null(Flow().Select(_ => new(true, false, true), _ => true));

    [Fact]
    public void BrokenTransitionIsRejectedAtDefinitionTime()
        => Assert.Throws<ArgumentException>(() => new StoryFlowDefinition(
            new("Meet", "meet", null, "books"), new("Build", "build", "wrong-mission", null)));

    [Fact]
    public void CallerCannotMutateRegisteredStageArray()
    {
        StoryStage[] stages = { new("Meet", "meet", null, "books") };
        var flow = new StoryFlowDefinition(stages);
        stages[0] = new("Changed", "changed", null, null);
        Assert.Equal("Meet", flow.Stages[0].Id);
    }
}
