using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.Contracts;

#region Playback Source Resolver Contract

public interface IPlaybackSourceResolver
{
    #region Resolution Operations

    ResolvedPlaybackSource Resolve();

    #endregion
}

#endregion
