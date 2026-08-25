using System;
using Luxcinder.Functions.Features.Missions.Core;

namespace Luxcinder.Functions.Features.Missions.UI;

public static class MissionAcceptanceEvents
{
    public static event Action<Mission> OnConfirmed;

    internal static void RaiseConfirmed(Mission mission)
    {
        OnConfirmed?.Invoke(mission);
    }
}
