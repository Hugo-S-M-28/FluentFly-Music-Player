using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Views.Pages;

#region Media Flyout Page View

public partial class MediaFlyoutPage : Page
{
    #region Constructor

    public MediaFlyoutPage(
        MediaFlyoutPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    #endregion
}

#endregion
