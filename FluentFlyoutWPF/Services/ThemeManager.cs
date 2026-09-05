using FluentFlyoutWPF;
using MicaWPF.Core.Enums;
using MicaWPF.Core.Helpers;
using MicaWPF.Core.Services;
using System.Windows;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Helpers;
using IThemeService = FluentFlyoutWPF.Contracts.IThemeService;

namespace FluentFlyoutWPF.Services;

/// <summary>
/// Gestiona la configuración del tema de la aplicación y aplica el tema seleccionado.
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

    /// <summary>
    /// Maneja el evento de cambio de tema de la aplicación.
    /// </summary>
    private void OnApplicationThemeChanged(ApplicationTheme currentApplicationTheme, System.Windows.Media.Color systemAccent)
    {
        // 1. Sincronizar recursos de tema personalizados.
        SyncThemeResources(currentApplicationTheme);

        // 2. Sincronizar tema de MicaWPF.
        var micaTheme = currentApplicationTheme switch
        {
            ApplicationTheme.Light => WindowsTheme.Light,
            ApplicationTheme.Dark => WindowsTheme.Dark,
            _ => WindowsTheme.Auto
        };
        MicaWPFServiceUtility.ThemeService.ChangeTheme(micaTheme);

        // 3. Refrescar colores de acento tras el cambio de tema.
        MicaWPFServiceUtility.AccentColorService.RefreshAccentsColors();

        // 4. Refrescar recursos de paleta de acento para el nuevo tema.
        AccentResourceHelper.RefreshAccentResources(_settingsService.Current);

        // 5. Refrescar backdrops de las ventanas (Acrylic/Mica).
        WindowBlurHelper.RefreshAllWindowBackdrops(_settingsService.Current);

        // 6. Actualizar widget de la barra de tareas.
        RefreshTaskbarWidget();

        // 7. Recrear icono de la bandeja del sistema.
        _messenger.Send(new RecreateTrayIconMessage());

        // 8. Notificar a todos los suscriptores del cambio de tema.
        _messenger.Send(new ThemeChangedMessage());
    }

    #endregion

    #region Resource Dictionary & Dynamic Turntable Colors

    // Pinceles estáticos congelados para el brazo, aguja y overlay del tocadiscos.
    private static readonly System.Windows.Media.SolidColorBrush DarkTonearmBrush =
        CreateFrozenBrush(System.Windows.Media.Color.FromRgb(0xD7, 0xD7, 0xD7));
    private static readonly System.Windows.Media.SolidColorBrush LightTonearmBrush =
        CreateFrozenBrush(System.Windows.Media.Color.FromRgb(0x4A, 0x4A, 0x4A));

    private static readonly System.Windows.Media.SolidColorBrush DarkNeedleBrush =
        CreateFrozenBrush(System.Windows.Media.Color.FromRgb(0x4A, 0x4A, 0x4A));
    private static readonly System.Windows.Media.SolidColorBrush LightNeedleBrush =
        CreateFrozenBrush(System.Windows.Media.Color.FromRgb(0x8C, 0x8C, 0x8C));

    private static readonly System.Windows.Media.SolidColorBrush DarkOverlayBrush =
        CreateFrozenBrush(System.Windows.Media.Color.FromArgb(0x19, 0x00, 0x00, 0x00));
    private static readonly System.Windows.Media.SolidColorBrush LightOverlayBrush =
        CreateFrozenBrush(System.Windows.Media.Color.FromArgb(0x0D, 0x00, 0x00, 0x00));

    private static System.Windows.Media.SolidColorBrush CreateFrozenBrush(System.Windows.Media.Color color)
    {
        var brush = new System.Windows.Media.SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static ApplicationTheme? _lastSyncedTheme;

    /// <summary>
    /// Sincroniza los recursos de tema personalizados (pinceles del tocadiscos).
    /// Solo actualiza los diccionarios de temas cuando el tema ha cambiado.
    /// </summary>
    private static void SyncThemeResources(ApplicationTheme theme)
    {
        if (Application.Current == null)
            return;

        if (_lastSyncedTheme != theme)
        {
            _lastSyncedTheme = theme;
            UpdateThemesDictionary(Application.Current.Resources, theme);
        }

        bool isDark = theme == ApplicationTheme.Dark;
        Application.Current.Resources["PlayerTurntableTonearmBrush"] =
            isDark ? DarkTonearmBrush : LightTonearmBrush;
        Application.Current.Resources["PlayerTurntableNeedleBrush"] =
            isDark ? DarkNeedleBrush : LightNeedleBrush;
        Application.Current.Resources["PlayerTurntableOverlayBrush"] =
            isDark ? DarkOverlayBrush : LightOverlayBrush;
    }

    /// <summary>
    /// Actualiza recursivamente los diccionarios de temas (Wpf.Ui.Markup.ThemesDictionary).
    /// </summary>
    private static void UpdateThemesDictionary(ResourceDictionary dictionary, ApplicationTheme theme)
    {
        foreach (ResourceDictionary merged in dictionary.MergedDictionaries)
        {
            if (merged is Wpf.Ui.Markup.ThemesDictionary themesDict)
            {
                themesDict.Theme = theme;
            }
            else if (merged.GetType().Name == "ThemesDictionary")
            {
                var prop = merged.GetType().GetProperty("Theme");
                prop?.SetValue(merged, theme);
            }

            if (merged.MergedDictionaries.Count > 0)
            {
                UpdateThemesDictionary(merged, theme);
            }
        }
    }

    #endregion

    #region Theme Application & System Watcher

    /// <summary>
    /// Aplica el tema guardado en la configuración de la aplicación. Se usa en el arranque.
    /// </summary>
    /// <inheritdoc cref="ApplyTheme"/>
    /// <summary>
    /// Aplica el tema especificado.
    /// </summary>
    /// <param name="theme">El tema a aplicar. 1 para Claro, 2 para Oscuro, 0 u otro valor para Sistema.</param>
    public void ApplyTheme(int theme)
    {
        switch (theme)
        {
            case 1:
                UnWatchThemeChanges();
                ApplicationThemeManager.Apply(ApplicationTheme.Light, WindowBackdropType.None);
                SyncThemeResources(ApplicationTheme.Light);
                break;
            case 2:
                UnWatchThemeChanges();
                ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.None);
                SyncThemeResources(ApplicationTheme.Dark);
                break;
            default:
                WatchThemeChanges();
                ApplicationThemeManager.ApplySystemTheme();
                SyncThemeResources(ApplicationThemeManager.GetAppTheme());
                break;
        }
    }

    private static void WatchThemeChanges()
    {
        if (Application.Current?.MainWindow != null)
        {
            SystemThemeWatcher.Watch(Application.Current.MainWindow, WindowBackdropType.None, false);
        }
    }

    /// <summary>
    /// Deja de observar los cambios de tema del sistema. (Envoltorio de <see cref="SystemThemeWatcher.UnWatch"/>)
    /// </summary>
    /// <remarks>Esta función no era necesaria porque el tema era gestionado por MicaWPF.</remarks>
    private static void UnWatchThemeChanges()
    {
        // Comprobar si la ventana está cargada.
        if (Application.Current.MainWindow?.IsLoaded != true) return;

        SystemThemeWatcher.UnWatch(Application.Current.MainWindow);
    }

    #endregion

    #region Taskbar Refresh & Disposal

    /// <summary>
    /// Actualiza el tema del widget de la barra de tareas para que coincida con el tema actual de Windows.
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
