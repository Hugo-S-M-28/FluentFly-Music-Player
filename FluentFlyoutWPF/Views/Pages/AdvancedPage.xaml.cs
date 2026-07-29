using System.Windows.Controls;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;

namespace FluentFlyoutWPF.Pages;

public partial class AdvancedPage : Page
{
    public AdvancedPage(AdvancedPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
