using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Services;

#region App Navigation Service

public sealed class AppNavigationService(
    IWindowManager windowManager) : IAppNavigationService
{
    #region Navigation Operations

    public void OpenSettings(
        SettingsSection section = SettingsSection.Home)
    {
        windowManager.ShowSettings(section);
    }

    public void OpenEditTrack(
        TrackModel track,
        EditTrackMode mode = EditTrackMode.Full) =>
        windowManager.ShowEditTrack(
            track,
            mode == EditTrackMode.Lyrics);

    public void OpenEqualizer() =>
        windowManager.ShowEqualizer();

    public void OpenLibraryManager() =>
        windowManager.ShowManageLibrary();

    #endregion
}

#endregion
