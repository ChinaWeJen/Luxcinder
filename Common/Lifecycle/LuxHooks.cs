#nullable enable
namespace Luxcinder.Common.Lifecycle;

internal static class LuxHooks
{
    public static bool TryInstall(string key, Action add, Action remove, out Exception? error)
    {
        return LuxLifecycle.TryInstallHook(
            key,
            () =>
            {
                add();
                return new ActionDisposable(remove);
            },
            out error);
    }
}

