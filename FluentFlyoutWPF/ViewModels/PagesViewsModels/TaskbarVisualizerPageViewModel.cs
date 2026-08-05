using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed class TaskbarVisualizerPageViewModel : SettingsPageViewModel
{
    public TaskbarVisualizerPageModel PageModel { get; }

    public TaskbarVisualizerPageViewModel(SettingsWindowViewModel shell, TaskbarVisualizerPageModel pageModel) : base(shell)
    {
        PageModel = pageModel;
    }
}
