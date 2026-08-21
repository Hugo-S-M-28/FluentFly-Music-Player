using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Views.Pages;

#region Advanced Page View

public partial class AdvancedPage : Page
{
    #region Constructor

    public AdvancedPage(
        AdvancedPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    #endregion
}

#endregion
