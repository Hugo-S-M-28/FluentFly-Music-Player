using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using System.Windows;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Views.Controls;

public partial class LyricsControl : UserControl
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(LyricsControlViewModel),
            typeof(LyricsControl),
            new PropertyMetadata(null, OnViewModelChanged));

    public LyricsControlViewModel? ViewModel
    {
        get => (LyricsControlViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public LyricsControl()
    {
        InitializeComponent();
    }

    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LyricsControl control && e.NewValue is LyricsControlViewModel vm)
        {
            control.DataContext = vm;
        }
    }
}
