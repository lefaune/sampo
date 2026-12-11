using Microsoft.UI.Xaml.Controls;
using Sampo.Presentation.ViewModels;

namespace Sampo.Desktop.Views;

public sealed partial class RotationView : UserControl
{
    public RotationView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public MainViewModel ViewModel { get; }
}
