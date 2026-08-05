using CommunityToolkit.Mvvm.ComponentModel;

namespace FluentFlyoutWPF.Models.ControlsModels;

public partial class TaskbarVisualizerControlModel : ObservableObject
{
    [ObservableProperty]
    private bool isInitialized;

    [ObservableProperty]
    private bool hasContent;

    [ObservableProperty]
    private double currentLevel;

    [ObservableProperty]
    private double calibratedLevel;

}
