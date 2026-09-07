using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Functions.Features.Missions.Core;
using Terraria;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.GloomMessenger;

public static class GloomMessengerAPI
{
    public static bool Show(string id, string title, string body, bool repeat = false)
    {
        if (Main.dedServ || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(body))
            return false;

        return GloomMessengerSystem.Enqueue(
            new GloomMessengerMessage(id, title?.Trim() ?? string.Empty, body.Trim()), repeat);
    }

    public static bool ReplayLast() => GloomMessengerSystem.ReplayLast();

    public static bool ShowMissionStarted(Mission mission)
    {
        if (mission == null || string.IsNullOrWhiteSpace(mission.Id))
            return false;

        string title = mission.Name?.Value ?? mission.Id;
        string body = mission.Description?.Value;
        if (string.IsNullOrWhiteSpace(body))
            body = Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Continue", title);

        return Show($"mission.started:{mission.Id}", title, body, repeat: true);
    }

    public static bool ShowMissionCompleted(Mission mission)
    {
        if (mission == null || string.IsNullOrWhiteSpace(mission.Id))
            return false;

        string title = Language.GetTextValue("Mods.Luxcinder.GloomMessenger.ProgressTitle");
        string missionName = mission.Name?.Value ?? mission.Id;
        string body = Language.GetTextValue("Mods.Luxcinder.GloomMessenger.ProgressConfirmed", missionName);
        return Show($"mission.completed:{mission.Id}", title, body, repeat: true);
    }

    public static bool ShowBlueprint(BlueprintDefinition blueprint)
    {
        if (blueprint == null || string.IsNullOrWhiteSpace(blueprint.Id))
            return false;

        string title = Language.GetTextValue("Mods.Luxcinder.GloomMessenger.BuildTitle", blueprint.GetDisplayName());
        string body = Language.GetTextValue("Mods.Luxcinder.GloomMessenger.BuildBody", blueprint.GetDescription());
        return Show($"blueprint.unlocked:{blueprint.Id}", title, body, repeat: true);
    }
}
