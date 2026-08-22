using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Services.Coordinators;

#region Settings Change Coordinator

/// <summary>
/// Owns side effects caused by settings changes. UserSettings remains a
/// serializable observable model and does not locate services or persist itself.
/// </summary>
public sealed class SettingsChangeCoordinator : IDisposable
{
    #region Property Category Classification

    public static bool IsRuntimeOnlyProperty(string propertyName)
    {
        return propertyName is nameof(UserSettings.TaskbarVisualizerHasContent)
            or nameof(UserSettings.TaskbarVisualizerCurrentLevel)
            or nameof(UserSettings.TaskbarVisualizerCalibratedLevel);
    }

    private static readonly HashSet<string> TaskbarProperties =
    [
        nameof(UserSettings.TaskbarWidgetEnabled),
        nameof(UserSettings.TaskbarWidgetPosition),
        nameof(UserSettings.TaskbarWidgetPadding),
        nameof(UserSettings.TaskbarWidgetManualPadding),
        nameof(UserSettings.TaskbarWidgetBackgroundBlur),
        nameof(UserSettings.TaskbarWidgetHideCompletely),
        nameof(UserSettings.TaskbarWidgetControlsEnabled),
        nameof(UserSettings.TaskbarWidgetCornerRadius),
        nameof(UserSettings.TaskbarVisualizerPosition),
        nameof(UserSettings.TaskbarVisualizerEnabled),
        nameof(UserSettings.CoverArtGlowEnabled)
    ];

    private static readonly HashSet<string> BackdropProperties =
    [
        nameof(UserSettings.MediaFlyoutAcrylicWindowEnabled),
        nameof(UserSettings.NextUpAcrylicWindowEnabled),
        nameof(UserSettings.LockKeysAcrylicWindowEnabled),
        nameof(UserSettings.MediaFlyoutBackgroundBlur)
    ];

    private static readonly HashSet<string> AccentProperties =
    [
        nameof(UserSettings.UseAlbumArtAsAccentColor),
        nameof(UserSettings.UseCustomAccentColor),
        nameof(UserSettings.CustomAccentColorHex),
        nameof(UserSettings.PlaybackSourceMode)
    ];

    #endregion

    #region Dependencies & Coordinator State

    private readonly ISettingsService _settingsService;
    private readonly IPlaybackService _playbackService;
    private readonly IExternalMediaService _externalMediaService;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher _dispatcher;
    private readonly IThemeService _themeService;
    private readonly PlaybackSessionCoordinator? _playbackSessionCoordinator;
    private readonly TaskbarIntegrationCoordinator? _taskbarCoordinator;
    private readonly Visualizer? _visualizer;
    private CancellationTokenSource? _saveCts;
    private UserSettings? _settings;
    private bool _disposed;

    #endregion

    #region Constructor & Initialization

    public SettingsChangeCoordinator(
        ISettingsService settingsService,
        IPlaybackService playbackService,
        IExternalMediaService externalMediaService,
        IMessenger messenger,
        IUiDispatcher dispatcher,
        IThemeService themeService,
        PlaybackSessionCoordinator? playbackSessionCoordinator = null,
        TaskbarIntegrationCoordinator? taskbarCoordinator = null,
        Visualizer? visualizer = null)
    {
        _settingsService = settingsService;
        _playbackService = playbackService;
        _externalMediaService = externalMediaService;
        _messenger = messenger;
        _dispatcher = dispatcher;
        _themeService = themeService;
        _playbackSessionCoordinator = playbackSessionCoordinator;
        _taskbarCoordinator = taskbarCoordinator;
        _visualizer = visualizer;
    }

    public void Start()
    {
        _settingsService.CurrentChanged -= OnCurrentSettingsChanged;
        _settingsService.CurrentChanged += OnCurrentSettingsChanged;

        Attach(_settingsService.Current);
    }

    #endregion

    #region Settings Subscription Lifecycle

    private void OnCurrentSettingsChanged(
        object? sender,
        EventArgs e)
    {
        Attach(_settingsService.Current);
    }

    private void Attach(UserSettings settings)
    {
        if (ReferenceEquals(_settings, settings))
        {
            return;
        }

        if (_settings is not null)
        {
            _settings.PropertyChanged -= OnSettingsPropertyChanged;
        }

        _settings = settings;
        _settings.PropertyChanged += OnSettingsPropertyChanged;
    }

    #endregion

    #region Property Change Routing & Side Effects

    private void OnSettingsPropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (_disposed || _settings is null || string.IsNullOrEmpty(e.PropertyName))
        {
            return;
        }

        string propertyName = e.PropertyName;

        if (IsRuntimeOnlyProperty(propertyName))
        {
            return;
        }

        if (TaskbarProperties.Contains(propertyName))
        {
            _messenger.Send(new UpdateTaskbarMessage());
        }

        if (BackdropProperties.Contains(propertyName))
        {
            _dispatcher.Invoke(() => WindowBlurHelper.RefreshAllWindowBackdrops(_settings));
        }

        if (AccentProperties.Contains(propertyName))
        {
            _messenger.Send(new UpdateAccentColorMessage());
        }

        switch (propertyName)
        {
            case nameof(UserSettings.PlaybackSourceMode):
                if (_settings.PlaybackSourceMode == PlaybackSourceMode.ExternalMediaControl)
                {
                    _playbackService.Stop();
                }
                AccentColorState.Clear();
                _playbackSessionCoordinator?.ResetSessionTrackingAndClearAccent();
                _dispatcher.Invoke(() =>
                {
                    _externalMediaService.UpdateStateFromSettings();
                    AccentResourceHelper.RefreshAccentResources(_settings);
                });
                _messenger.Send(new UpdateAccentColorMessage());
                _messenger.Send(new UpdateTaskbarMessage());
                _taskbarCoordinator?.UpdateTaskbar();
                _ = _playbackSessionCoordinator?.RefreshMediaStateAsync();
                break;

            case nameof(UserSettings.AppLanguage):
                _dispatcher.Invoke(() => LocalizationManager.ApplyLocalization(_settings));
                break;

            case nameof(UserSettings.AppTheme):
                _dispatcher.Invoke(() => _themeService.ApplyTheme(_settings.AppTheme));
                break;

            case nameof(UserSettings.NIconSymbol):
                _messenger.Send(new RecreateTrayIconMessage());
                break;

            case nameof(UserSettings.AcrylicBlurOpacity):
                _dispatcher.Invoke(() =>
                    WindowBlurHelper.AdjustBlurOpacityForAllWindows(
                        _settings,
                        _settings.AcrylicBlurOpacity));
                break;

            case nameof(UserSettings.TaskbarWidgetEnabled):
                _dispatcher.Invoke(_externalMediaService.UpdateStateFromSettings);
                break;

            case nameof(UserSettings.TaskbarVisualizerBarCount):
                _visualizer?.ResizeBarList(_settings.TaskbarVisualizerBarCount);
                break;

            case nameof(UserSettings.MediaFlyoutEnabled) when !_settings.MediaFlyoutEnabled:
                _messenger.Send(new ShowMediaFlyoutMessage(toggleMode: true));
                break;
        }

        ScheduleSave(propertyName);
    }

    #endregion

    #region Debounced Settings Persistence

    private void ScheduleSave(string propertyName)
    {
        if (_settings is null ||
            _settings.SuppressAutoSave ||
            IsRuntimeOnlyProperty(propertyName) ||
            propertyName is nameof(UserSettings.IsDurationEditable)
                or nameof(UserSettings.Volume)
                or nameof(UserSettings.LibrarySearchText)
                or nameof(UserSettings.LastPlaybackPosition))
        {
            return;
        }

        var replacement = new CancellationTokenSource();
        CancellationTokenSource? previous =
            Interlocked.Exchange(ref _saveCts, replacement);

        previous?.Cancel();
        previous?.Dispose();

        _ = SaveAfterDelayAsync(replacement);
    }

    private async Task SaveAfterDelayAsync(CancellationTokenSource owner)
    {
        CancellationToken token = owner.Token;

        try
        {
            // Do not pass the token to Task.Delay. Replacing the pending save is
            // normal debounce behavior and should not surface a first-chance
            // TaskCanceledException to the debugger.
            await Task.Delay(250);

            if (!token.IsCancellationRequested &&
                ReferenceEquals(Volatile.Read(ref _saveCts), owner))
            {
                _settingsService.Save();
            }
        }
        finally
        {
            if (ReferenceEquals(Interlocked.CompareExchange(ref _saveCts, null, owner), owner))
            {
                owner.Dispose();
            }
        }
    }

    #endregion

    #region Coordinator Disposal

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _settingsService.CurrentChanged -= OnCurrentSettingsChanged;

        if (_settings is not null)
        {
            _settings.PropertyChanged -= OnSettingsPropertyChanged;
            _settings = null;
        }

        CancellationTokenSource? pending =
            Interlocked.Exchange(ref _saveCts, null);

        pending?.Cancel();
        pending?.Dispose();

        _settingsService.Save();
    }

    #endregion
}

#endregion
