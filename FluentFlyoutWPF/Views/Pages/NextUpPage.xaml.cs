using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Views.Pages;

#region Next Up Page View

public partial class NextUpPage : Page
{
    #region Constructor

    public NextUpPage(
        NextUpPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    #endregion
}

#endregion
