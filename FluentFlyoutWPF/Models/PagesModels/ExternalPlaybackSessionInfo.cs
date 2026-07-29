using System.Windows.Media;

namespace FluentFlyoutWPF.Models.PagesModels;

public sealed record ExternalPlaybackState(
    bool HasMedia,
    bool IsPlaying,
    bool CanNext,
    bool CanPrevious,
    TimeSpan Position,
    TimeSpan Duration);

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

public sealed record SuggestedAppModel(string Name, Wpf.Ui.Controls.SymbolRegular IconSymbol, string ActionUrl);
