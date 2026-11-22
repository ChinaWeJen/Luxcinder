#if !LUXCINDER_PRODUCTION
using System.Runtime.CompilerServices;

namespace Luxcinder.DevelopmentBridge;

internal static class CodeReloadProbe
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static int Value() => 1;
}
#endif
