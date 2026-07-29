using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.Windows;

public partial class EqualizerWindow : FluentWindow
{
    private readonly EqualizerWindowViewModel _viewModel;

    public EqualizerWindow(EqualizerWindowViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = _viewModel;
    }
}
