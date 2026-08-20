using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Models.ControlsModels;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

public partial class LibraryCardsControlViewModel : ObservableObject
{
    public LibraryCardsControlModel Model { get; }

    public LibraryCardsControlViewModel(LibraryCardsControlModel model)
    {
        Model = model;
    }
}
