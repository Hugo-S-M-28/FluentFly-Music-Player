using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Models.ControlsModels;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

public partial class LibrarySongsControlViewModel : ObservableObject
{
    public LibrarySongsControlModel Model { get; }

    public LibrarySongsControlViewModel(LibrarySongsControlModel model)
    {
        Model = model;
    }
}
