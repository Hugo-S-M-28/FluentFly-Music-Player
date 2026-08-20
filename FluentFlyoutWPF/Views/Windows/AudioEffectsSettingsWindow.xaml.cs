using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.Views.Windows;

public partial class AudioEffectsSettingsWindow : FluentWindow
{
    private readonly AudioEffectsSettingsWindowViewModel _viewModel;

    public AudioEffectsSettingsWindow(AudioEffectsSettingsWindowViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = _viewModel;
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.Dispose();
        base.OnClosed(e);
    }
}
