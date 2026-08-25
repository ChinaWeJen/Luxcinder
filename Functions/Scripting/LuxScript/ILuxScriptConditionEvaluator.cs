#nullable enable

namespace Luxcinder.Functions.Scripting.LuxScript;

public interface ILuxScriptConditionEvaluator
{
    bool TryEvaluate(LuxScriptRuntimeContext ctx, string expr, out bool result, out string? error);
}

