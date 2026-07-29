using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Pages;

namespace FluentFlyoutWPF.Services;

internal static class SettingsHomePageResolver
{
    internal static Type ResolveHomePage(PlaybackSourceMode mode) =>
        mode == PlaybackSourceMode.ExternalMediaControl
            ? typeof(ExternalHomePage)
            : typeof(HomePage);

    internal static Type Normalize(Type requestedPage, PlaybackSourceMode mode) =>
        GetRequiredMode(requestedPage) is null
            ? requestedPage
            : ResolveHomePage(mode);

    internal static PlaybackSourceMode? GetRequiredMode(Type pageType)
    {
        if (pageType == typeof(HomePage))
            return PlaybackSourceMode.InternalPlayer;
        if (pageType == typeof(ExternalHomePage))
            return PlaybackSourceMode.ExternalMediaControl;
        return null;
    }
}
