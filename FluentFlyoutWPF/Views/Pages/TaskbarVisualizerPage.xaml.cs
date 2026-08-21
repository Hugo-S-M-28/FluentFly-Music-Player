using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Views.Pages;

#region Taskbar Visualizer Page View

public partial class TaskbarVisualizerPage : Page
{
    #region Constructor

    public TaskbarVisualizerPage(
        TaskbarVisualizerPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    #endregion
}

#endregion
