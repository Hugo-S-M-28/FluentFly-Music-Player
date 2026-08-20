using System;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Views.Windows;

namespace FluentFlyoutWPF.Contracts;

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
