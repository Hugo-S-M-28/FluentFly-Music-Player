using System;
using System.Windows.Media.Imaging;
using FluentFlyout.Windows;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Windows;

namespace FluentFlyoutWPF.Services;

public interface IWindowManager
{
    void ShowSettings(SettingsSection section = SettingsSection.Home);
    void ShowEditTrack(TrackModel track, bool lyricsOnly = false);
    void ShowEqualizer();
    void ShowManageLibrary();
    ITaskbarWindowHost ShowTaskbarWindow();
    ITaskbarWindowHost RecreateTaskbarWindow();
    NextUpWindow CreateNextUp(NextUpPresentation presentation);
    LockWindow GetOrCreateLockWindow();
}
