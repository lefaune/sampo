using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Sampo.Desktop.Services;
using Sampo.Presentation.ViewModels;

namespace Sampo.Desktop.Views;

public sealed partial class MonitorsView : UserControl
{
    public MonitorsView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        ViewModel.Monitors.Monitors.CollectionChanged += OnMonitorsChanged;
        Loaded += (_, _) =>
        {
            Hook();
            DrawMap();
        };
        Unloaded += (_, _) => Unhook();
    }

    public MainViewModel ViewModel { get; }

    private void OnMonitorsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Hook();
        DrawMap();
    }

    private void Hook()
    {
        foreach (var monitor in ViewModel.Monitors.Monitors)
        {
            monitor.PropertyChanged -= OnMonitorChanged;
            monitor.PropertyChanged += OnMonitorChanged;
        }
    }

    private void Unhook()
    {
        foreach (var monitor in ViewModel.Monitors.Monitors)
        {
            monitor.PropertyChanged -= OnMonitorChanged;
        }
    }

    private void OnMonitorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MonitorViewModel.CurrentImage) or nameof(MonitorViewModel.Rotate))
        {
            DrawMap();
        }
    }

    private static Brush? Res(string key) =>
        Application.Current.Resources.TryGetValue(key, out var value) ? value as Brush : null;

    /// <summary>Draws each monitor as a tile with its wallpaper and its number, where Windows places it.</summary>
    private void DrawMap()
    {
        Map.Children.Clear();
        foreach (var monitor in ViewModel.Monitors.Monitors)
        {
            var tile = new Grid
            {
                Width = monitor.MapWidth,
                Height = monitor.MapHeight,
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                BorderBrush = Res("CardStrokeColorDefaultBrush"),
                Background = Res("ControlFillColorSecondaryBrush"),
                Opacity = monitor.Rotate ? 1.0 : 0.6,
            };
            ToolTipService.SetToolTip(tile, monitor.Name);
            tile.Children.Add(new Image { Source = Ui.Preview(monitor.CurrentImage), Stretch = Stretch.UniformToFill });
            tile.Children.Add(new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(6),
                Padding = new Thickness(8, 2, 8, 2),
                CornerRadius = new CornerRadius(4),
                Background = Res("AccentFillColorDefaultBrush"),
                Child = new TextBlock
                {
                    Text = monitor.Number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Foreground = Res("TextOnAccentFillColorPrimaryBrush"),
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                },
            });
            Canvas.SetLeft(tile, monitor.MapLeft);
            Canvas.SetTop(tile, monitor.MapTop);
            Map.Children.Add(tile);
        }
    }
}
