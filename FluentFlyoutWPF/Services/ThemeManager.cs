using FluentFlyoutWPF;
using MicaWPF.Core.Enums;
using MicaWPF.Core.Helpers;
using MicaWPF.Core.Services;
using System.Windows;
using Wpf.Ui.Appearance;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Helpers;
using IThemeService = FluentFlyoutWPF.Contracts.IThemeService;

namespace FluentFlyoutWPF.Services;

/// <summary>
/// Manages the application theme settings and applies the selected theme.
/// </summary>
internal sealed class ThemeManager : IThemeService, IDisposable
{
    #region Application Theme State & Initialization Lifecycle

    private readonly IMessenger _messenger;
    private readonly ISettingsService _settingsService;
    private bool _disposed;

    public ThemeManager(IMessenger messenger, ISettingsService settingsService)
    {
        _messenger = messenger;
        _settingsService = settingsService;
        ApplicationThemeManager.Changed += OnApplicationThemeChanged;
    }

    #endregion

    #region Application Theme Change Event & Coordination

    private void OnApplicationThemeChanged(ApplicationTheme currentApplicationTheme, System.Windows.Media.Color systemAccent)
    {
        SyncThemeResources(currentApplicationTheme);

        // 1. Sync MicaWPF theme
        var micaTheme = currentApplicationTheme switch
        {
            ApplicationTheme.Light => WindowsTheme.Light,
            ApplicationTheme.Dark => WindowsTheme.Dark,
            _ => WindowsTheme.Auto
        };
        MicaWPFServiceUtility.ThemeService.ChangeTheme(micaTheme);

        // 2. Refresh accent color to its counterpart after theme changes
        MicaWPFServiceUtility.AccentColorService.RefreshAccentsColors();

        // 3. Refresh window backdrops (Acrylic/Mica tints)
        WindowBlurHelper.RefreshAllWindowBackdrops(_settingsService.Current);

        // 4. Update taskbar widget theme
        RefreshTaskbarWidget();

        // 5. Update tray icon
        _messenger.Send(new RecreateTrayIconMessage());

        // 6. Notify all subscribers that the theme has changed so they can
        //    refresh any hardcoded/cached brushes (e.g. ShuffleForeground).
        _messenger.Send(new ThemeChangedMessage());
    }

    #endregion

    #region Resource Dictionary & Dynamic Turntable Colors

    private static void SyncThemeResources(ApplicationTheme theme)
    {
        if (Application.Current == null)
            return;

        ApplyThemeToDictionary(Application.Current.Resources, theme);
        ThemeResourceBootstrapper.Refresh();

        // Sincronizar colores del tocadiscos dinámicamente según el tema
        var tonearmColor = theme == ApplicationTheme.Dark ? "#D7D7D7" : "#4A4A4A";
        var needleColor = theme == ApplicationTheme.Dark ? "#4A4A4A" : "#8C8C8C";
        var overlayColor = theme == ApplicationTheme.Dark ? "#19000000" : "#0D000000";

        var converter = new System.Windows.Media.BrushConverter();
        if (converter.ConvertFromString(tonearmColor) is System.Windows.Media.Brush tonearmBrush)
            Application.Current.Resources["PlayerTurntableTonearmBrush"] = tonearmBrush;
        if (converter.ConvertFromString(needleColor) is System.Windows.Media.Brush needleBrush)
            Application.Current.Resources["PlayerTurntableNeedleBrush"] = needleBrush;
        if (converter.ConvertFromString(overlayColor) is System.Windows.Media.Brush overlayBrush)
            Application.Current.Resources["PlayerTurntableOverlayBrush"] = overlayBrush;
    }

    private static void ApplyThemeToDictionary(ResourceDictionary dictionary, ApplicationTheme theme)
    {
        foreach (var mergedDictionary in dictionary.MergedDictionaries)
        {
            if (mergedDictionary.GetType().Name == "ThemesDictionary")
            {
                var themeProperty = mergedDictionary.GetType().GetProperty("Theme");
                themeProperty?.SetValue(mergedDictionary, theme);
            }

            if (mergedDictionary.MergedDictionaries.Count > 0)
            {
                ApplyThemeToDictionary(mergedDictionary, theme);
            }
        }
    }

    #endregion

    #region Theme Application & System Watcher

    /// <summary>
    /// Applies the theme saved in the application settings. Used at application startup.
    /// </summary>
    /// <inheritdoc cref="ApplyTheme"/>
    /// <summary>
    /// Applies the specified theme.
    /// </summary>
    /// <param name="theme">The theme to apply. 1 for Light, 2 for Dark, 0 or any other value for System Default.</param>
    public void ApplyTheme(int theme)
    {
        switch (theme)
        {
            case 1:
                UnWatchThemeChanges();
                ApplicationThemeManager.Apply(ApplicationTheme.Light);
                break;
            case 2:
                UnWatchThemeChanges();
                ApplicationThemeManager.Apply(ApplicationTheme.Dark);
                break;
            default:
                WatchThemeChanges();
                ApplicationThemeManager.ApplySystemTheme();
                break;
        }
    }

    private static void WatchThemeChanges()
    {
        SystemThemeWatcher.Watch(Application.Current.MainWindow/*, WindowBackdropType.Mica, true*/);
    }

    /// <summary>
    /// Stops watching for system theme changes. (just a wrapper for <see cref="SystemThemeWatcher.UnWatch"/>)
    /// </summary>
    /// <remarks>This function was not necessary because the theme was managed by MicaWPF.</remarks>
    private static void UnWatchThemeChanges()
    {
        // check if window is loaded
        if (Application.Current.MainWindow?.IsLoaded != true) return;

        SystemThemeWatcher.UnWatch(Application.Current.MainWindow);
    }

    #endregion

    #region Taskbar Refresh & Disposal

    /// <summary>
    /// Changes the tray icon according to the specified app theme and setting.
    /// </summary>
    /// <summary>
    /// Updates the taskbar widget theme to match the current Windows theme.
    /// </summary>
    public void RefreshTaskbarWidget()
    {
        _messenger.Send(new ApplyTaskbarWidgetThemeMessage());
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ApplicationThemeManager.Changed -= OnApplicationThemeChanged;
    }

    #endregion
}
