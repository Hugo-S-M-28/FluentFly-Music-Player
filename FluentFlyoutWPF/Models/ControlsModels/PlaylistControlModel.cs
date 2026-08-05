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

    public System.TimeSpan CalculateTotalDuration()
    {
        System.TimeSpan total = System.TimeSpan.Zero;
        foreach (var track in PlaylistItems)
        {
            total += track.Duration;
        }
        return total;
    }

    public System.Collections.Generic.IEnumerable<TrackModel> FilterItems(string searchQuery)
    {
        if (string.IsNullOrWhiteSpace(searchQuery))
        {
            return PlaylistItems;
        }

        string query = searchQuery.Trim();
        return System.Linq.Enumerable.Where(PlaylistItems, track =>
            (track.Title?.Contains(query, System.StringComparison.OrdinalIgnoreCase) ?? false) ||
            (track.Artist?.Contains(query, System.StringComparison.OrdinalIgnoreCase) ?? false) ||
            (track.Album?.Contains(query, System.StringComparison.OrdinalIgnoreCase) ?? false));
    }
}
