using System;
using Luxcinder.Functions.MissionSystem.Core;

namespace Luxcinder.Functions.MissionSystem.UI;

public static class MissionAcceptanceEvents
{
    public static event Action<Mission> OnConfirmed;

    internal static void RaiseConfirmed(Mission mission)
    {
        OnConfirmed?.Invoke(mission);
    }
}

