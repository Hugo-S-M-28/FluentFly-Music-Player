using System.Windows.Controls;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;

namespace FluentFlyoutWPF.Pages;

public partial class TaskbarVisualizerPage : Page
{
    public TaskbarVisualizerPage(TaskbarVisualizerPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
