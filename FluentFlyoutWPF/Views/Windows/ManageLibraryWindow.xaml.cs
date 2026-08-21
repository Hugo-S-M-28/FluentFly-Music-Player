using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.Views.Windows;

#region Manage Library Window View

public partial class ManageLibraryWindow : FluentWindow
{
    #region Constructor & Window Initialization

    public ManageLibraryWindow(
        ManageLibraryWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    #endregion
}

#endregion
