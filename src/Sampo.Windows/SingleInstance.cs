using System.Runtime.Versioning;

namespace Sampo.Windows;

/// <summary>
/// Keeps one Sampo per user session. A second launch signals the first one (which shows its window) and exits.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _signal;
    private readonly RegisteredWaitHandle? _wait;

    private SingleInstance(Mutex mutex, EventWaitHandle signal, Action onSignal)
    {
        _mutex = mutex;
        _signal = signal;
        _wait = ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => onSignal(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>
    /// Becomes the running instance, or signals the one already running.
    /// </summary>
    /// <param name="name">Unique name, per user session.</param>
    /// <param name="onSignal">Called on a thread-pool thread when a later launch asks to be shown.</param>
    /// <returns>The instance to keep alive, or null when another Sampo runs (it has been signalled).</returns>
    public static SingleInstance? TryStart(string name, Action onSignal)
    {
        var mutex = new Mutex(initiallyOwned: true, $@"Local\{name}.Instance", out var created);
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{name}.Show");
        if (!created)
        {
            signal.Set();
            signal.Dispose();
            mutex.Dispose();
            return null;
        }

        return new SingleInstance(mutex, signal, onSignal);
    }

    public void Dispose()
    {
        _wait?.Unregister(null);
        _signal.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
