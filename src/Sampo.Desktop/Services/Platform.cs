using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Sampo.Presentation.Services;

namespace Sampo.Desktop.Services;

/// <summary>The WinUI dispatcher queue of the UI thread.</summary>
internal sealed class UiDispatcher : IUiDispatcher
{
    private readonly DispatcherQueue _queue;

    public UiDispatcher(DispatcherQueue queue)
    {
        _queue = queue;
    }

    public bool HasAccess => _queue.HasThreadAccess;

    public void Post(Action action) => _queue.TryEnqueue(() => action());
}

/// <summary>The Windows App SDK folder picker, which also works when the app runs as administrator.</summary>
internal sealed class FolderPicker : IFolderPicker
{
    private readonly Func<WindowId> _owner;

    public FolderPicker(Func<WindowId> owner)
    {
        _owner = owner;
    }

    public async Task<string?> PickFolderAsync()
    {
        var picker = new Microsoft.Windows.Storage.Pickers.FolderPicker(_owner());
        var result = await picker.PickSingleFolderAsync();
        return result?.Path;
    }
}
