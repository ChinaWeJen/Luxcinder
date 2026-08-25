#nullable enable
using System.Collections.Generic;

namespace Luxcinder.Functions.Scripting.LuxScript;

public interface ILuxScriptActionInvoker
{
    bool TryInvoke(LuxScriptRuntimeContext ctx, string name, IReadOnlyList<LuxScriptArg> args, out string? error);
}
