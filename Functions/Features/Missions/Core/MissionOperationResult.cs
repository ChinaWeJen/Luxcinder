namespace Luxcinder.Functions.Features.Missions.Core;

public enum MissionOperationCode
{
    Success, AlreadyApplied, InvalidId, NotRegistered, NotAccepted, InvalidPlayer,
    PrerequisiteNotCompleted, TooFarFromQuestGiver, MissingRequiredItem,
    ConditionsNotMet, ItemsUnavailable, AuthorityRequired, NoAccessRule
}

public readonly record struct MissionOperationResult(MissionOperationCode Code, string Detail = "")
{
    public bool Succeeded => Code is MissionOperationCode.Success or MissionOperationCode.AlreadyApplied;
    public static MissionOperationResult Success => new(MissionOperationCode.Success);
}
