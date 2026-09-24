#nullable enable
using Terraria;

namespace Luxcinder.Functions.Features.Blueprints;

public enum BlueprintBuildState
{
    Locked,
    MissingFoundation,
    Blocked,
    NoNearbySite,
    Restoring,
    Completed,
    Ready,
}

public readonly record struct BlueprintBuildEvaluation(BlueprintBuildState State)
{
    public bool CanExecute => State == BlueprintBuildState.Ready;
}

public interface IBlueprintBuildAction
{
    BlueprintBuildEvaluation Evaluate(BlueprintDefinition definition, Player player);

    bool TryExecute(BlueprintDefinition definition, Player player);

    string GetRequirementText(BlueprintDefinition definition);

    string GetUsageText(BlueprintDefinition definition);

    string GetCommandText();

    string GetStatusText(BlueprintBuildState state);

    string GetSummaryText(BlueprintDefinition definition);
}
