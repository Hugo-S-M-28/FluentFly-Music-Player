using CommunityToolkit.Mvvm.ComponentModel;

namespace FluentFlyoutWPF.Models.ControlsModels;

#region Taskbar Visualizer Control Model

public partial class TaskbarVisualizerControlModel : ObservableObject
{
    #region Observables

    [ObservableProperty]
    private bool isInitialized;

    [ObservableProperty]
    private bool hasContent;

    [ObservableProperty]
    private double currentLevel;

    [ObservableProperty]
    private double calibratedLevel;

    #endregion
}

#endregion
