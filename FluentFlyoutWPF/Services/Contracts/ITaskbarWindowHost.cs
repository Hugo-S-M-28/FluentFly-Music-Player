using System;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace FluentFlyoutWPF.Contracts;

#region Taskbar Window Host Contract

public interface ITaskbarWindowHost
{
    #region Window State & Threading

    bool IsLoaded { get; }
    bool HasThreadAccess();
    Task InvokeAsync(Func<Task> callback);

    #endregion

    #region Playback Presentation Updates

    Task UpdatePlaybackAsync(
        string title,
        string artist,
        BitmapImage? artwork,
        GlobalSystemMediaTransportControlsSessionPlaybackStatus? playbackStatus,
        GlobalSystemMediaTransportControlsSessionPlaybackControls? playbackControls = null);

    void SetExplorerRestarting(bool isRestarting);
    void UpdateProgress(double currentSeconds, double totalSeconds);

    #endregion

    #region Window Lifecycle

    void Close();

    #endregion
}

#endregion
