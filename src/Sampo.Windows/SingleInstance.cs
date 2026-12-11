using System.Runtime.Versioning;

namespace Sampo.Windows;

/// <summary>
/// Keeps one Sampo per user session. A second launch signals the first one (which shows its window) and exits.
/// <c>Sampo.exe --quit</c> asks the running one to quit, which the installer and the uninstaller use.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class SingleInstance : IDisposable
{
    public const string QuitArgument = "--quit";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _show;
    private readonly EventWaitHandle _quit;
    private readonly RegisteredWaitHandle _showWait;
    private readonly RegisteredWaitHandle _quitWait;

    private SingleInstance(Mutex mutex, EventWaitHandle show, EventWaitHandle quit, Action onShow, Action onQuit)
    {
        _mutex = mutex;
        _show = show;
        _quit = quit;
        _showWait = ThreadPool.RegisterWaitForSingleObject(show, (_, _) => onShow(), null, Timeout.Infinite, executeOnlyOnce: false);
        _quitWait = ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => onQuit(), null, Timeout.Infinite, executeOnlyOnce: true);
    }

    /// <summary>
    /// Becomes the running instance, or signals the one already running.
    /// </summary>
    /// <param name="name">Unique name, per user session.</param>
    /// <param name="onShow">Called on a thread-pool thread when a later launch asks to be shown.</param>
    /// <param name="onQuit">Called on a thread-pool thread when <c>--quit</c> asks this instance to end.</param>
    /// <returns>The instance to keep alive, or null when another Sampo runs (it has been signalled).</returns>
    public static SingleInstance? TryStart(string name, Action onShow, Action onQuit)
    {
        var mutex = new Mutex(initiallyOwned: true, MutexName(name), out var created);
        var show = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{name}.Show");
        if (!created)
        {
            show.Set();
            show.Dispose();
            mutex.Dispose();
            return null;
        }

        var quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEventName(name));
        return new SingleInstance(mutex, show, quit, onShow, onQuit);
    }

    /// <summary>
    /// Asks the running Sampo, if any, to quit, and waits until it has let go of its instance.
    /// </summary>
    /// <returns>True when no Sampo runs any more.</returns>
    public static bool RequestQuit(string name, TimeSpan timeout)
    {
        if (!EventWaitHandle.TryOpenExisting(QuitEventName(name), out var quit))
        {
            return true;
        }

        using (quit)
        {
            quit.Set();
        }

        if (!Mutex.TryOpenExisting(MutexName(name), out var mutex))
        {
            return true;
        }

        using (mutex)
        {
            try
            {
                if (!mutex.WaitOne(timeout))
                {
                    return false;
                }
            }
            catch (AbandonedMutexException)
            {
                // The other Sampo ended without releasing it: it is gone all the same.
            }

            mutex.ReleaseMutex();
            return true;
        }
    }

    public void Dispose()
    {
        _showWait.Unregister(null);
        _quitWait.Unregister(null);
        _show.Dispose();
        _quit.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }

    private static string MutexName(string name) => $@"Local\{name}.Instance";

    private static string QuitEventName(string name) => $@"Local\{name}.Quit";
}
