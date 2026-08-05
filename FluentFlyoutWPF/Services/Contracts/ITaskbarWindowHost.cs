using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace FluentFlyoutWPF.Contracts;

public interface ITaskbarWindowHost
{
    bool IsLoaded { get; }
    bool HasThreadAccess();
    Task InvokeAsync(Func<Task> callback);
    Task UpdatePlaybackAsync(
        string title,
        string artist,
        BitmapImage? artwork,
        GlobalSystemMediaTransportControlsSessionPlaybackStatus? playbackStatus,
        GlobalSystemMediaTransportControlsSessionPlaybackControls? playbackControls = null);
    void SetExplorerRestarting(bool isRestarting);
    void UpdateProgress(double currentSeconds, double totalSeconds);
    void Close();
}
