#nullable enable
using System.Threading;

namespace Luxcinder.Common.Lifecycle;

internal sealed class ActionDisposable : IDisposable
{
    private Action? _dispose;

    public ActionDisposable(Action dispose)
    {
        _dispose = dispose ?? throw new ArgumentNullException(nameof(dispose));
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _dispose, null)?.Invoke();
    }
}

