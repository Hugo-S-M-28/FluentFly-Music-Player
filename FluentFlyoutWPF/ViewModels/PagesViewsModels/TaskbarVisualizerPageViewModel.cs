using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed class TaskbarVisualizerPageViewModel : SettingsPageViewModel
{
    private readonly IAudioVisualizerSource? _visualizer;

    public TaskbarVisualizerPageModel PageModel { get; }

    public TaskbarVisualizerPageViewModel(
        SettingsWindowViewModel shell,
        TaskbarVisualizerPageModel pageModel,
        IAudioVisualizerSource? visualizer = null) : base(shell)
    {
        PageModel = pageModel;
        _visualizer = visualizer;
        _visualizer?.AddClient();
    }

    public override void Dispose()
    {
        _visualizer?.RemoveClient();
        base.Dispose();
    }
}

