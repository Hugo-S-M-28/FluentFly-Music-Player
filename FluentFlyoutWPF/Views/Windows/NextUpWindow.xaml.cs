using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using MicaWPF.Controls;
using System.Windows;

namespace FluentFlyoutWPF.Views.Windows;

#region Next Up Window View

/// <summary>
/// Interaction logic for NextUpWindow.xaml
/// </summary>
public partial class NextUpWindow : MicaWindow
{
    #region View Model Accessor

    public NextUpWindowViewModel ViewModel { get; }

    #endregion

    #region Constructor & Window Initialization

    public NextUpWindow(
        NextUpWindowViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = ViewModel;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = SystemParameters.VirtualScreenLeft - Width - 100; // move window safely off-screen (multi-monitor safe)
        Top = SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight + 100;
        WindowHelper.SetNoActivate(this);
        InitializeComponent();
        WindowHelper.SetTopmost(this);
        CustomWindowChrome.CaptionHeight = 0;
    }

    #endregion
}

#endregion
