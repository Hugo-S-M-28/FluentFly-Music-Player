using System.Windows;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.Views.Windows;

public partial class ManageLibraryWindow : Wpf.Ui.Controls.FluentWindow
{
    public ManageLibraryWindow(ManageLibraryWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
