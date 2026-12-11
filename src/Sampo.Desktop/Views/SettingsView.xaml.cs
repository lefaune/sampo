using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Sampo.Presentation.ViewModels;

namespace Sampo.Desktop.Views;

public sealed partial class SettingsView : UserControl
{
    public SettingsView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Logo.Source = new BitmapImage(new Uri(App.AssetPath("Logo.png")));
    }

    public MainViewModel ViewModel { get; }
}
