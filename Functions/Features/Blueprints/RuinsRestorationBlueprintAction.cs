#nullable enable
using Luxcinder.Content.Tiles.Building.RuinsBuilding;
using Terraria;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.Blueprints;

public sealed class RuinsRestorationBlueprintAction : IBlueprintBuildAction
{
    public static RuinsRestorationBlueprintAction Instance { get; } = new();

    private RuinsRestorationBlueprintAction()
    {
    }

    public BlueprintBuildEvaluation Evaluate(BlueprintDefinition definition, Player player)
    {
        if (!definition.CanBuild(player))
            return new BlueprintBuildEvaluation(BlueprintBuildState.Locked);
        return new BlueprintBuildEvaluation(RuinsRestorationWorldSystem.EvaluateFor(player));
    }

    public bool TryExecute(BlueprintDefinition definition, Player player)
        => RuinsRestorationWorldSystem.TryBeginNearest(player);

    public string GetRequirementText(BlueprintDefinition definition)
        => Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Construction.RestorationRequirement");

    public string GetUsageText(BlueprintDefinition definition)
        => Language.GetTextValue("Mods.Luxcinder.MissionSystem.Blueprint.RestorationUsage");

    public string GetCommandText()
        => Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Construction.Restore");

    public string GetStatusText(BlueprintBuildState state)
        => Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Construction.RestorationStatus." + state);

    public string GetSummaryText(BlueprintDefinition definition)
        => Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Construction.RestorationTargets");
}
