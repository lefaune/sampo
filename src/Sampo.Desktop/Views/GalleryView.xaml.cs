using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Sampo.Presentation.ViewModels;

namespace Sampo.Desktop.Views;

public sealed partial class GalleryView : UserControl
{
    public GalleryView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Loaded += (_, _) => ApplyThumbnailSize();
    }

    public MainViewModel ViewModel { get; }

    private void OnThumbnailSizeChanged(object sender, RangeBaseValueChangedEventArgs e) => ApplyThumbnailSize();

    private void ApplyThumbnailSize()
    {
        if (ImageGrid?.ItemsPanelRoot is ItemsWrapGrid panel)
        {
            var width = ViewModel.Gallery.ThumbnailSize;
            panel.ItemWidth = width + 8;
            panel.ItemHeight = (width * 0.625) + 42;
        }
    }

    private void OnItemDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ImageItemViewModel item)
        {
            item.ShowOnAllCommand.Execute(null);
        }
    }

    /// <summary>Builds the menu of an image when it opens, with one entry per monitor.</summary>
    private void OnItemMenuOpening(object? sender, object e)
    {
        if (sender is not MenuFlyout menu || (menu.Target as FrameworkElement)?.DataContext is not ImageItemViewModel item)
        {
            return;
        }

        var text = ViewModel.Text;
        menu.Items.Clear();
        menu.Items.Add(Entry(text.ShowOnAll, "", () => item.ShowOnAllCommand.Execute(null)));
        foreach (var monitor in ViewModel.Gallery.Monitors)
        {
            menu.Items.Add(Entry(monitor.Label, null, () => item.ShowOnMonitorCommand.Execute(monitor.Id)));
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(Entry(item.FavoriteLabel, item.IsFavorite ? "" : "", () => item.ToggleFavoriteCommand.Execute(null)));
        menu.Items.Add(Entry(item.ExcludeLabel, item.IsExcluded ? "" : "", () => item.ToggleExcludedCommand.Execute(null)));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(Entry(text.RevealInExplorer, "", () => item.RevealCommand.Execute(null)));
    }

    private static MenuFlyoutItem Entry(string label, string? glyph, Action action)
    {
        var entry = new MenuFlyoutItem { Text = label };
        if (glyph is not null)
        {
            entry.Icon = new FontIcon { Glyph = glyph };
        }

        entry.Click += (_, _) => action();
        return entry;
    }
}
