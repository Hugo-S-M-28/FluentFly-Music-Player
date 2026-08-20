using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace FluentFlyoutWPF.Views.Controls;

public partial class PlaylistControl : UserControl
{
    public static readonly DependencyProperty CloseCommandProperty =
        DependencyProperty.Register(
            nameof(CloseCommand),
            typeof(ICommand),
            typeof(PlaylistControl),
            new PropertyMetadata(null));

    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(PlaylistControlViewModel),
            typeof(PlaylistControl),
            new PropertyMetadata(null));

    public ICommand? CloseCommand
    {
        get => (ICommand?)GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    public PlaylistControlViewModel? ViewModel
    {
        get => (PlaylistControlViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public PlaylistControl()
    {
        InitializeComponent();
    }
}
