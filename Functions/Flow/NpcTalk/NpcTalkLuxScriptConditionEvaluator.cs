#nullable enable
using System;
using Luxcinder.Functions.LuxScript;
using Luxcinder.Functions.NPCChat.Scripting;

namespace Luxcinder.Functions.Flow.NpcTalk;

public sealed class NpcTalkLuxScriptConditionEvaluator : ILuxScriptConditionEvaluator
{
    public bool TryEvaluate(LuxScriptRuntimeContext ctx, string expr, out bool result, out string? error)
    {
        result = false;
        error = null;

        if (ctx.Context is not DialogueScriptContext dctx)
        {
            error = "NpcTalk conditions require DialogueScriptContext.";
            return false;
        }

        try
        {
            result = DialogueCondition.Parse(expr).Evaluate(dctx);
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }
}

