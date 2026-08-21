using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Models.ControlsModels;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

#region Lyrics Control ViewModel

public partial class LyricsControlViewModel : ObservableObject
{
    #region Dependencies & Lifetime

    public LyricsControlModel Model { get; }
    public NowPlayingViewModel Player { get; }

    #endregion

    #region Constructor & Initialization

    public LyricsControlViewModel(
        LyricsControlModel model,
        NowPlayingViewModel player)
    {
        Model = model;
        Player = player;
    }

    #endregion
}

#endregion
