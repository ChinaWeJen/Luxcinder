namespace Luxcinder.Functions.Features.Missions.Core;

/// <summary>Authority-only progress updates, independent of read-only condition evaluation.</summary>
public interface IMissionWorldObjective
{
    void UpdateWorld();
}
