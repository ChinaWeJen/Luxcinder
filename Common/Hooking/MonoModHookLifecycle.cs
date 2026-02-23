using System;
using System.Reflection;
using Terraria.ModLoader;

namespace Luxcinder.Common.Hooking
{
    internal static class MonoModHookLifecycle
    {
        private static MethodInfo _monoModHooksRemove;
        private static MethodInfo _hookEndpointManagerRemove;

        private static void EnsureInitialized()
        {
            if (_monoModHooksRemove != null || _hookEndpointManagerRemove != null)
                return;

            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

            try
            {
                _monoModHooksRemove = typeof(MonoModHooks).GetMethod(
                    "Remove",
                    flags,
                    binder: null,
                    types: new[] { typeof(MethodBase), typeof(Delegate) },
                    modifiers: null);
            }
            catch
            {
                _monoModHooksRemove = null;
            }

            try
            {
                Type hem = Type.GetType("MonoMod.RuntimeDetour.HookGen.HookEndpointManager, MonoMod.RuntimeDetour.HookGen", throwOnError: false);
                _hookEndpointManagerRemove = hem?.GetMethod(
                    "Remove",
                    flags,
                    binder: null,
                    types: new[] { typeof(MethodBase), typeof(Delegate) },
                    modifiers: null);
            }
            catch
            {
                _hookEndpointManagerRemove = null;
            }
        }

        public static void TryRemove(MethodBase targetMethod, Delegate hookDelegate, Mod mod, string hookNameForLog)
        {
            if (targetMethod == null || hookDelegate == null)
                return;

            EnsureInitialized();

            try
            {
                if (_monoModHooksRemove != null)
                {
                    _monoModHooksRemove.Invoke(null, new object[] { targetMethod, hookDelegate });
                    return;
                }

                if (_hookEndpointManagerRemove != null)
                {
                    _hookEndpointManagerRemove.Invoke(null, new object[] { targetMethod, hookDelegate });
                    return;
                }

                mod?.Logger?.Warn($"[HookLifecycle] Hook remove API not found for '{hookNameForLog}'. Hooks may persist across reloads.");
            }
            catch (Exception ex)
            {
                mod?.Logger?.Warn($"[HookLifecycle] Failed to remove hook '{hookNameForLog}': {ex.GetType().Name}");
            }
        }
    }
}

