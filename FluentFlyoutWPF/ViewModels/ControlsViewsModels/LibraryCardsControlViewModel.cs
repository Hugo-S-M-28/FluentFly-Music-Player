using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Models.ControlsModels;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

#region Library Cards Control ViewModel

public partial class LibraryCardsControlViewModel : ObservableObject
{
    #region Dependencies & Lifetime

    public LibraryCardsControlModel Model { get; }

    #endregion

    #region Constructor & Initialization

    public LibraryCardsControlViewModel(
        LibraryCardsControlModel model)
    {
        Model = model;
    }

    #endregion
}

#endregion
