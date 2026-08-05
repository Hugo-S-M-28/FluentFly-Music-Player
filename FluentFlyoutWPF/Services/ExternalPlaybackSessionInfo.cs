using System.Windows.Media;
using FluentFlyoutWPF.Models.PagesModels;

namespace FluentFlyoutWPF.Services;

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
