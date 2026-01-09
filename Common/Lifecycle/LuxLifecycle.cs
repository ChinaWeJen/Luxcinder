#nullable enable
using System.Threading;

namespace Luxcinder.Common.Lifecycle;

internal static class LuxLifecycle
{
    private static readonly Dictionary<string, IDisposable> Hooks = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Action> Cleanups = new(StringComparer.Ordinal);
    private static int _unloading;

    public static bool IsHookInstalled(string key)
    {
        lock (Hooks)
            return Hooks.ContainsKey(key);
    }

    public static bool TryInstallHook(string key, Func<IDisposable> install, out Exception? error)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Hook key cannot be empty.", nameof(key));
        if (install == null)
            throw new ArgumentNullException(nameof(install));

        lock (Hooks)
        {
            if (Hooks.ContainsKey(key))
            {
                error = null;
                return true;
            }

            try
            {
                IDisposable? handle = install();
                Hooks[key] = handle ?? new ActionDisposable(static () => { });
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex;
                return false;
            }
        }
    }

    public static void RegisterCleanup(string key, Action cleanup)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Cleanup key cannot be empty.", nameof(key));
        if (cleanup == null)
            throw new ArgumentNullException(nameof(cleanup));

        lock (Cleanups)
            Cleanups[key] = cleanup;
    }

    public static void Unload()
    {
        if (Interlocked.Exchange(ref _unloading, 1) == 1)
            return;

        try
        {
            List<IDisposable> hookHandles;
            lock (Hooks)
            {
                hookHandles = Hooks.Values.ToList();
                Hooks.Clear();
            }

            foreach (IDisposable handle in hookHandles)
            {
                try { handle.Dispose(); } catch { }
            }

            List<Action> cleanupActions;
            lock (Cleanups)
            {
                cleanupActions = Cleanups.Values.ToList();
                Cleanups.Clear();
            }

            foreach (Action action in cleanupActions)
            {
                try { action(); } catch { }
            }
        }
        finally
        {
            Interlocked.Exchange(ref _unloading, 0);
        }
    }
}

