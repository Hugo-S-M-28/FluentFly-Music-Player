using System.Windows;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.Windows;

public partial class ManageLibraryWindow : Wpf.Ui.Controls.FluentWindow
{
    public ManageLibraryWindow(ManageLibraryWindowViewModel viewModel)
    {
        InitializeComponent();
        Owner = System.Windows.Application.Current.MainWindow;
        DataContext = viewModel;
    }
}
