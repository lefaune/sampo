namespace Sampo.Presentation.Services;

/// <summary>The UI thread. Every view-model and the library are used only from it.</summary>
public interface IUiDispatcher
{
    /// <summary>True when called on the UI thread.</summary>
    bool HasAccess { get; }

    /// <summary>Queues an action on the UI thread.</summary>
    void Post(Action action);
}

public static class UiDispatcherExtensions
{
    /// <summary>Runs now when already on the UI thread, otherwise queues.</summary>
    public static void Run(this IUiDispatcher dispatcher, Action action)
    {
        if (dispatcher.HasAccess)
        {
            action();
        }
        else
        {
            dispatcher.Post(action);
        }
    }

    /// <summary>Runs on the UI thread and completes once it has run.</summary>
    public static Task RunAsync(this IUiDispatcher dispatcher, Action action)
    {
        if (dispatcher.HasAccess)
        {
            action();
            return Task.CompletedTask;
        }

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.Post(() =>
        {
            try
            {
                action();
                done.SetResult();
            }
            catch (Exception ex)
            {
                done.SetException(ex);
            }
        });
        return done.Task;
    }
}

/// <summary>Starting Sampo when the user signs in to Windows.</summary>
public interface IStartupRegistration
{
    bool IsEnabled { get; }

    /// <exception cref="IOException">The setting could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The setting could not be written.</exception>
    void SetEnabled(bool enabled);
}

/// <summary>Asks the user for a folder.</summary>
public interface IFolderPicker
{
    /// <returns>The chosen folder, or null if the user cancelled.</returns>
    Task<string?> PickFolderAsync();
}

/// <summary>Things the shell does for us.</summary>
public interface IShellLauncher
{
    /// <summary>Opens Explorer on a folder, or on the folder of a file with the file selected.</summary>
    void Reveal(string path);
}
