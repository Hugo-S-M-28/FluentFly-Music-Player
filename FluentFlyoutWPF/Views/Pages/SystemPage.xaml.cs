using System.Windows.Controls;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;

namespace FluentFlyoutWPF.Views.Pages;

public partial class SystemPage : Page
{
    public SystemPage(SystemPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
