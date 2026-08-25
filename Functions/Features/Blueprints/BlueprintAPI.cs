namespace Luxcinder.Functions.Features.Blueprints;

public static class BlueprintAPI
{
    public static bool IsUnlocked(string id) => BlueprintWorldSystem.IsUnlocked(id);

    public static bool Unlock(string id, bool announce = true)
        => BlueprintWorldSystem.Unlock(id, announce);
}
