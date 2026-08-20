using System.Windows.Controls;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;

namespace FluentFlyoutWPF.Views.Pages;

public partial class TaskbarWidgetPage : Page
{
    public TaskbarWidgetPage(TaskbarWidgetPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
