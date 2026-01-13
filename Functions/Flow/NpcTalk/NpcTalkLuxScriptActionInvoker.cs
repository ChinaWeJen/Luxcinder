#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Functions.LuxScript;
using Luxcinder.Functions.NPCChat.Scripting;

namespace Luxcinder.Functions.Flow.NpcTalk;

public sealed class NpcTalkLuxScriptActionInvoker : ILuxScriptActionInvoker
{
    private static readonly Dictionary<string, string> BuiltInAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["accept"] = "mission.accept",
        ["complete"] = "mission.complete",
    };

    public bool TryInvoke(LuxScriptRuntimeContext ctx, string name, IReadOnlyList<LuxScriptArg> args, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            error = "Empty action name.";
            return false;
        }

        if (ctx.Context is not DialogueScriptContext dctx)
        {
            error = "NpcTalk actions require DialogueScriptContext.";
            return false;
        }

        string mapped = name.Trim();
        if (BuiltInAliases.TryGetValue(mapped, out string? aliasTarget) && !string.IsNullOrWhiteSpace(aliasTarget))
            mapped = aliasTarget.Trim();

        var actionCtx = new DialogueActionContext
        {
            Context = dctx,
            ActionName = mapped,
            Args = (args ?? Array.Empty<LuxScriptArg>()).Select(a => a.Text).ToArray(),
        };

        return DialogueActionRegistry.TryInvoke(mapped, actionCtx, out error);
    }
}
