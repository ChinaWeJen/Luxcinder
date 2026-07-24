using System;
using System.Reflection;
using Terraria.ModLoader;

namespace Luxcinder.Common.Hooking
{
    internal static class MonoModHookLifecycle
    {
        public static void TryRemove(MethodBase targetMethod, Delegate hookDelegate, Mod mod, string hookNameForLog)
        {
            // MonoModHooks.Add associates the detour with the hook delegate's mod assembly.
            // tModLoader undoes those detours before ModSystem.Unload and clears its cache afterward.
        }
    }
}
