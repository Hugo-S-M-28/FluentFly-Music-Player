using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Views.Pages;

#region Taskbar Widget Page View

public partial class TaskbarWidgetPage : Page
{
    #region Constructor

    public TaskbarWidgetPage(
        TaskbarWidgetPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    #endregion
}

#endregion
