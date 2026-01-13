#nullable enable
using System.Collections.Generic;

namespace Luxcinder.Functions.LuxScript;

public interface ILuxScriptActionInvoker
{
    bool TryInvoke(LuxScriptRuntimeContext ctx, string name, IReadOnlyList<string> args, out string? error);
}

