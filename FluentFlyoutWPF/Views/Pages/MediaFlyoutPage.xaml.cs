using System.Windows.Controls;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;

namespace FluentFlyoutWPF.Views.Pages;

public partial class MediaFlyoutPage : Page
{
    public MediaFlyoutPage(MediaFlyoutPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
