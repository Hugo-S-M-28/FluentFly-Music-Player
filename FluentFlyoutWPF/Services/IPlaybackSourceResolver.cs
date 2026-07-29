using FluentFlyoutWPF.Classes;

namespace FluentFlyoutWPF.Services;

public interface IPlaybackSourceResolver
{
    ResolvedPlaybackSource Resolve();
}
