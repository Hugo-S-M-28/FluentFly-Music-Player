using System;

namespace FluentFlyoutWPF.Models.PagesModels;

#region External Playback State

public sealed record ExternalPlaybackState(
    bool HasMedia,
    bool IsPlaying,
    bool CanNext,
    bool CanPrevious,
    TimeSpan Position,
    TimeSpan Duration);

#endregion

#region Suggested App Definition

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

#endregion
