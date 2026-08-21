using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

#region Taskbar Visualizer Page ViewModel

public sealed class TaskbarVisualizerPageViewModel : SettingsPageViewModel
{
    #region Dependencies & Lifetime

    private readonly IAudioVisualizerSource? _visualizer;

    public TaskbarVisualizerPageModel PageModel { get; }

    #endregion

    #region Constructor & Initialization

    public TaskbarVisualizerPageViewModel(
        SettingsWindowViewModel shell,
        TaskbarVisualizerPageModel pageModel,
        IAudioVisualizerSource? visualizer = null) : base(shell)
    {
        PageModel = pageModel;
        _visualizer = visualizer;
        _visualizer?.AddClient();
    }

    #endregion

    #region Disposal

    public override void Dispose()
    {
        _visualizer?.RemoveClient();
        base.Dispose();
    }

    #endregion
}

#endregion
