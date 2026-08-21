using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Models.ControlsModels;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

#region Library Songs Control ViewModel

public partial class LibrarySongsControlViewModel : ObservableObject
{
    #region Dependencies & Lifetime

    public LibrarySongsControlModel Model { get; }

    #endregion

    #region Constructor & Initialization

    public LibrarySongsControlViewModel(
        LibrarySongsControlModel model)
    {
        Model = model;
    }

    #endregion
}

#endregion
