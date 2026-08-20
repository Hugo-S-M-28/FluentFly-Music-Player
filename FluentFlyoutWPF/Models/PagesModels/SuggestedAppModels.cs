namespace FluentFlyoutWPF.Models.PagesModels;

public sealed record ExternalPlaybackState(
    bool HasMedia,
    bool IsPlaying,
    bool CanNext,
    bool CanPrevious,
    TimeSpan Position,
    TimeSpan Duration);

public enum SuggestedAppIconKind
{
    Music,
    Video,
    Web,
    MediaPlayer
}

public sealed record SuggestedAppModel(
    string Name,
    string ActionUrl,
    SuggestedAppIconKind IconKind);
