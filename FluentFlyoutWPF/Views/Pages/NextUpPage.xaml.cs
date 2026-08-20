using System.Windows.Controls;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;

namespace FluentFlyoutWPF.Views.Pages;

public partial class NextUpPage : Page
{
    public NextUpPage(NextUpPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
