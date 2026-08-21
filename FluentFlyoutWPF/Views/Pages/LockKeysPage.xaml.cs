using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Views.Pages;

#region Lock Keys Page View

public partial class LockKeysPage : Page
{
    #region Constructor

    public LockKeysPage(
        LockKeysPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    #endregion
}

#endregion
