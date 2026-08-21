using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Contracts;

#region Navigation Definitions & Request Models

public enum SettingsSection
{
    Home,
    System,
    Advanced,
    MediaFlyout,
    LockKeys,
    NextUp,
    TaskbarVisualizer,
    TaskbarWidget
}

public enum EditTrackMode
{
    Full,
    Lyrics
}

public readonly record struct SettingsNavigationRequest(
    SettingsSection Section,
    PlaybackSourceMode PlaybackMode);

#endregion

#region App Navigation Service Contract

/// <summary>
/// View-neutral navigation requested by ViewModels. Concrete WPF windows and
/// pages are resolved exclusively by the presentation infrastructure.
/// </summary>
public interface IAppNavigationService
{
    #region Navigation Operations

    void OpenSettings(
        SettingsSection section = SettingsSection.Home);

    void OpenEditTrack(
        TrackModel track,
        EditTrackMode mode = EditTrackMode.Full);

    void OpenEqualizer();
    void OpenLibraryManager();

    #endregion
}

#endregion
