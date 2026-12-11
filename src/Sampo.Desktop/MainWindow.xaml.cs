using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Sampo.Desktop.Views;
using Sampo.Presentation.ViewModels;
using Windows.Graphics;

namespace Sampo.Desktop;

public sealed partial class MainWindow : Window
{
    private readonly Dictionary<string, UIElement> _pages = new();
    private bool _closingForGood;

    public MainWindow(MainViewModel viewModel, string? firstPage = null)
    {
        ViewModel = viewModel;
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBar);
        TitleIcon.Source = new BitmapImage(new Uri(App.AssetPath("Logo.png")));
        AppWindow.SetIcon(App.AssetPath("AppIcon.ico"));
        AppWindow.Title = "Sampo";
        AppWindow.Closing += OnClosing;

        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        AppWindow.Resize(new SizeInt32((int)(1180 * scale), (int)(800 * scale)));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(760 * scale);
            presenter.PreferredMinimumHeight = (int)(560 * scale);
        }

        ApplyTheme();
        ViewModel.PropertyChanged += (_, e) =>
        {
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(MainViewModel.Theme))
            {
                ApplyTheme();
            }
        };

        Nav.SelectedItem = Nav.MenuItems.Concat(Nav.FooterMenuItems)
            .OfType<NavigationViewItem>()
            .FirstOrDefault(i => string.Equals(i.Tag as string, firstPage, StringComparison.OrdinalIgnoreCase))
            ?? Nav.MenuItems[0];
    }

    public MainViewModel ViewModel { get; }

    /// <summary>Brings the window back from the tray, restored and in front.</summary>
    public void ShowAndActivate()
    {
        ViewModel.Gallery.RefreshOnScreen();
        ViewModel.Monitors.Reload();
        AppWindow.Show();
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        Activate();
    }

    /// <summary>Closes the window when Sampo quits, instead of hiding it.</summary>
    public void CloseForGood()
    {
        _closingForGood = true;
        Close();
    }

    /// <summary>Light, dark, or as Windows: the content and the title bar buttons follow the choice.</summary>
    private void ApplyTheme()
    {
        var (element, titleBar) = ViewModel.Theme switch
        {
            "light" => (ElementTheme.Light, TitleBarTheme.Light),
            "dark" => (ElementTheme.Dark, TitleBarTheme.Dark),
            _ => (ElementTheme.Default, TitleBarTheme.UseDefaultAppMode),
        };
        Root.RequestedTheme = element;
        AppWindow.TitleBar.PreferredTheme = titleBar;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_closingForGood)
        {
            return;
        }

        // Closing the window leaves Sampo running in the notification area.
        args.Cancel = true;
        sender.Hide();
    }

    private void OnNavigationChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem { Tag: string tag })
        {
            return;
        }

        if (!_pages.TryGetValue(tag, out var page))
        {
            page = tag switch
            {
                "folders" => new FoldersView(ViewModel),
                "monitors" => new MonitorsView(ViewModel),
                "rotation" => new RotationView(ViewModel),
                "settings" => new SettingsView(ViewModel),
                _ => new GalleryView(ViewModel),
            };
            _pages[tag] = page;
        }

        PageHost.Content = page;
    }
}
