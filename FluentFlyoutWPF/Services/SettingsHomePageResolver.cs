using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Views.Pages;
using System;

namespace FluentFlyoutWPF.Services;

#region Settings Home Page Resolver

internal static class SettingsHomePageResolver
{
    #region Home Page & Mode Resolution

    internal static Type ResolveHomePage(
        PlaybackSourceMode mode)
    {
        return mode == PlaybackSourceMode.ExternalMediaControl
            ? typeof(ExternalHomePage)
            : typeof(HomePage);
    }

    internal static Type Normalize(
        Type requestedPage,
        PlaybackSourceMode mode)
    {
        return GetRequiredMode(requestedPage) is null
            ? requestedPage
            : ResolveHomePage(mode);
    }

    internal static PlaybackSourceMode? GetRequiredMode(
        Type pageType)
    {
        if (pageType == typeof(HomePage))
        {
            return PlaybackSourceMode.InternalPlayer;
        }

        if (pageType == typeof(ExternalHomePage))
        {
            return PlaybackSourceMode.ExternalMediaControl;
        }

        return null;
    }

    #endregion

    #region Section & Page Type Mapping

    internal static Type ResolvePage(
        SettingsSection section,
        PlaybackSourceMode mode) => section switch
    {
        SettingsSection.Home => ResolveHomePage(mode),
        SettingsSection.System => typeof(SystemPage),
        SettingsSection.Advanced => typeof(AdvancedPage),
        SettingsSection.MediaFlyout => typeof(MediaFlyoutPage),
        SettingsSection.LockKeys => typeof(LockKeysPage),
        SettingsSection.NextUp => typeof(NextUpPage),
        SettingsSection.TaskbarVisualizer => typeof(TaskbarVisualizerPage),
        SettingsSection.TaskbarWidget => typeof(TaskbarWidgetPage),
        _ => throw new ArgumentOutOfRangeException(nameof(section), section, null)
    };

    internal static SettingsSection ResolveSection(
        Type pageType)
    {
        if (pageType == typeof(HomePage) || pageType == typeof(ExternalHomePage))
        {
            return SettingsSection.Home;
        }

        if (pageType == typeof(SystemPage)) return SettingsSection.System;
        if (pageType == typeof(AdvancedPage)) return SettingsSection.Advanced;
        if (pageType == typeof(MediaFlyoutPage)) return SettingsSection.MediaFlyout;
        if (pageType == typeof(LockKeysPage)) return SettingsSection.LockKeys;
        if (pageType == typeof(NextUpPage)) return SettingsSection.NextUp;
        if (pageType == typeof(TaskbarVisualizerPage)) return SettingsSection.TaskbarVisualizer;
        if (pageType == typeof(TaskbarWidgetPage)) return SettingsSection.TaskbarWidget;

        return SettingsSection.Home;
    }

    #endregion
}

#endregion
