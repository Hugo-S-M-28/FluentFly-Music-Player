using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Views.Windows;

namespace FluentFlyoutWPF.Contracts;

#region Window Manager Contract

public interface IWindowManager
{
    #region Window Presentation Operations

    void ShowSettings(
        SettingsSection section = SettingsSection.Home);

    void ShowEditTrack(
        TrackModel track,
        bool lyricsOnly = false);

    void ShowEqualizer();
    void ShowManageLibrary();

    #endregion

    #region Window Factory & Lifetime Operations

    ITaskbarWindowHost ShowTaskbarWindow();
    ITaskbarWindowHost RecreateTaskbarWindow();
    NextUpWindow CreateNextUp(NextUpPresentation presentation);
    LockWindow GetOrCreateLockWindow();

    #endregion
}

#endregion
