using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Functions.Features.Missions.Core;
using Terraria;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.Guidance;

public static class GuideAPI
{
    public static bool Show(string id, string title, string body, bool repeat = false,
        bool openInventory = false)
    {
        if (Main.dedServ || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(body))
            return false;

        bool queued = GuideSystem.Enqueue(
            new GuideMessage(id, title?.Trim() ?? string.Empty, body.Trim()), repeat);
        if (queued && openInventory)
            Main.playerInventory = true;
        return queued;
    }

    public static bool ReplayLast() => GuideSystem.ReplayLast();

    public static bool ShowMissionStarted(Mission mission)
    {
        if (mission == null || string.IsNullOrWhiteSpace(mission.Id))
            return false;

        string title = mission.Name?.Value ?? mission.Id;
        string body = mission.Description?.Value;
        if (string.IsNullOrWhiteSpace(body))
            body = Language.GetTextValue("Mods.Luxcinder.Guidance.Continue", title);

        return Show($"mission.started:{mission.Id}", title, body, repeat: true, openInventory: true);
    }

    public static bool ShowMissionCompleted(Mission mission)
    {
        if (mission == null || string.IsNullOrWhiteSpace(mission.Id))
            return false;

        string title = Language.GetTextValue("Mods.Luxcinder.Guidance.ProgressTitle");
        string missionName = mission.Name?.Value ?? mission.Id;
        string body = Language.GetTextValue("Mods.Luxcinder.Guidance.ProgressConfirmed", missionName);
        return Show($"mission.completed:{mission.Id}", title, body, repeat: true);
    }

    public static bool ShowBlueprint(BlueprintDefinition blueprint)
    {
        if (blueprint == null || string.IsNullOrWhiteSpace(blueprint.Id))
            return false;

        string title = Language.GetTextValue("Mods.Luxcinder.Guidance.BuildTitle", blueprint.GetDisplayName());
        string body = Language.GetTextValue("Mods.Luxcinder.Guidance.BuildBody", blueprint.GetDescription());
        return Show($"blueprint.unlocked:{blueprint.Id}", title, body, repeat: true);
    }
}
