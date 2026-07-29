using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Models.ControlsModels;

public sealed class PlaylistControlModel
{
    /// <summary>
    /// Stable UI-facing mirror of the playback queue. Keeping it in the model
    /// allows the view model to reconcile queue updates without replacing the
    /// collection observed by the virtualized ListView.
    /// </summary>
    public BulkObservableCollection<TrackModel> PlaylistItems { get; } = new();
}
