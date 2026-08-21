using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using System.Windows;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Views.Controls;

#region Lyrics Control

public partial class LyricsControl : UserControl
{
    #region Dependency Properties

    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(LyricsControlViewModel),
            typeof(LyricsControl),
            new PropertyMetadata(null, OnViewModelChanged));

    #endregion

    #region Properties

    public LyricsControlViewModel? ViewModel
    {
        get => (LyricsControlViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    #endregion

    #region Constructor

    public LyricsControl()
    {
        InitializeComponent();
    }

    #endregion

    #region Dependency Property Callbacks

    private static void OnViewModelChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        if (d is LyricsControl control && e.NewValue is LyricsControlViewModel vm)
        {
            control.DataContext = vm;
        }
    }

    #endregion
}

#endregion
