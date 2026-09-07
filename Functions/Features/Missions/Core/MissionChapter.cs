using Terraria.Localization;

namespace Luxcinder.Functions.Features.Missions.Core;

public sealed class MissionChapter
{
    public string Id { get; }
    public LocalizedText Title { get; }
    public int Order { get; }

    public MissionChapter(string id, LocalizedText title, int order)
    {
        Id = id;
        Title = title;
        Order = order;
    }
}

public readonly struct MissionChapterProgress
{
    public string ChapterId { get; }
    public int TotalMissions { get; }
    public int AcceptedMissions { get; }
    public int CompletedMissions { get; }
    public bool IsCompleted => TotalMissions > 0 && CompletedMissions == TotalMissions;

    public MissionChapterProgress(string chapterId, int totalMissions, int acceptedMissions, int completedMissions)
    {
        ChapterId = chapterId;
        TotalMissions = totalMissions;
        AcceptedMissions = acceptedMissions;
        CompletedMissions = completedMissions;
    }
}
