using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Classes.Messages;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

/// <summary>
/// Commands owned by TaskbarWidgetControl. The remaining observable playback
/// state stays in the same partial type while the migration is kept binary
/// compatible with existing window registrations.
/// </summary>
public partial class TaskbarWidgetControlViewModel
{
    [RelayCommand]
    private async Task Previous()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            await resolved.ExternalSession.ControlSession.TrySkipPreviousAsync();
        }
        else if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.PlayPrevious();
        }
    }

    [RelayCommand]
    private async Task PlayPause()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            if (IsPaused)
            {
                await resolved.ExternalSession.ControlSession.TryPlayAsync();
            }
            else
            {
                await resolved.ExternalSession.ControlSession.TryPauseAsync();
            }
        }
        else if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.TogglePlayPause();
        }
    }

    [RelayCommand]
    private async Task Next()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            await resolved.ExternalSession.ControlSession.TrySkipNextAsync();
        }
        else if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.PlayNext();
        }
    }

    [RelayCommand]
    private void OpenFlyout()
    {
        _messenger.Send(new ShowMediaFlyoutMessage(toggleMode: true, forceShow: true));
    }
}
