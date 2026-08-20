using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Models.ControlsModels;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

public partial class LyricsControlViewModel : ObservableObject
{
    public LyricsControlModel Model { get; }
    public NowPlayingViewModel Player { get; }

    public LyricsControlViewModel(
        LyricsControlModel model,
        NowPlayingViewModel player)
    {
        Model = model;
        Player = player;
    }
}
