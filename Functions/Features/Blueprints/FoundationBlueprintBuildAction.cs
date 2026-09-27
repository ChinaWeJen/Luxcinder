#nullable enable
using Terraria;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.Blueprints;

public sealed class FoundationBlueprintBuildAction : IBlueprintBuildAction
{
    public static FoundationBlueprintBuildAction Instance { get; } = new();

    private FoundationBlueprintBuildAction()
    {
    }

    public BlueprintBuildEvaluation Evaluate(BlueprintDefinition definition, Player player)
    {
        if (!definition.CanBuild(player))
            return new BlueprintBuildEvaluation(BlueprintBuildState.Locked);

        bool found = BlueprintPlacementService.TryFindFoundationPlacement(
            definition, player, out _, out _, out bool blocked);
        return new BlueprintBuildEvaluation(!found
            ? BlueprintBuildState.MissingFoundation
            : blocked ? BlueprintBuildState.Blocked : BlueprintBuildState.Ready);
    }

    public bool TryExecute(BlueprintDefinition definition, Player player)
        => BlueprintPlacementService.TryPlaceOnFoundation(definition, player);

    public string GetRequirementText(BlueprintDefinition definition)
    {
        string foundationName = Language.GetTextValue(
            "Mods.Luxcinder.MissionSystem.Blueprint.FoundationName");
        return Language.GetTextValue(
            "Mods.Luxcinder.MissionSystem.Blueprint.FoundationRequirement",
            foundationName,
            definition.WidthTiles);
    }

    public string GetUsageText(BlueprintDefinition definition)
    {
        return Language.GetTextValue(
            "Mods.Luxcinder.MissionSystem.Blueprint.Usage",
            definition.WidthTiles);
    }

    public string GetCommandText()
        => Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Construction.Build");

    public string GetStatusText(BlueprintBuildState state)
        => Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Construction.Status." + state);

    public string GetSummaryText(BlueprintDefinition definition)
        => Language.GetTextValue(
            "Mods.Luxcinder.GloomMessenger.Construction.Size",
            definition.WidthTiles,
            definition.HeightTiles);
}
