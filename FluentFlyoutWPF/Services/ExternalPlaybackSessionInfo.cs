using FluentFlyoutWPF.Models.PagesModels;
using System.Windows.Media;

namespace FluentFlyoutWPF.Services;

#region External Playback Session Info

public sealed record ExternalPlaybackSessionInfo(
    string SessionId,
    string ApplicationName,
    string Title,
    string Artist,
    string AlbumTitle,
    ImageSource? ApplicationIcon,
    ImageSource? Artwork,
    ExternalPlaybackState Playback,
    bool CanSeek,
    bool CanShuffle,
    bool CanRepeat,
    bool IsSelected);

#endregion
