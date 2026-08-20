using FluentFlyoutWPF.Helpers;

namespace FluentFlyoutWPF.Contracts;

public interface IPlaybackSourceResolver
{
    ResolvedPlaybackSource Resolve();
}
