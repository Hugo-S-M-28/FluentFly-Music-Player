using System;
using System.ComponentModel;
using System.Linq;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.ViewModels;
using NLog;
using NLog.Config;

namespace FluentFlyoutWPF.Services;

public sealed class LoggingService : IDisposable
{
    #region Logging Levels, Dependencies & Internal State

    private static readonly LogLevel[] AllLevels =
    [
        LogLevel.Trace,
        LogLevel.Debug,
        LogLevel.Info,
        LogLevel.Warn,
        LogLevel.Error,
        LogLevel.Fatal
    ];

    private readonly ISettingsService _settingsService;
    private readonly Lazy<LogViewerController> _logViewerController;
    private readonly MemoryLogService _memoryLogService;
    private UserSettings _currentSettings;
    private bool _disposed;

    #endregion

    #region Logging Engine Initialization & Settings Synchronization

    public LoggingService(
        ISettingsService settingsService,
        Lazy<LogViewerController> logViewerController,
        MemoryLogService memoryLogService)
    {
        _settingsService = settingsService;
        _logViewerController = logViewerController;
        _memoryLogService = memoryLogService;
        _currentSettings = settingsService.Current;

        _settingsService.CurrentChanged += OnCurrentSettingsChanged;
        SubscribeToSettings(_currentSettings);
        ApplyLoggingLevel(_currentSettings.DeveloperModeEnabled, _currentSettings.VerboseLoggingEnabled);
    }

    private void OnCurrentSettingsChanged(object? sender, EventArgs e)
    {
        UserSettings newSettings = _settingsService.Current;
        if (_currentSettings != newSettings)
        {
            UnsubscribeFromSettings(_currentSettings);
            _currentSettings = newSettings;
            SubscribeToSettings(_currentSettings);
            ApplyLoggingLevel(_currentSettings.DeveloperModeEnabled, _currentSettings.VerboseLoggingEnabled);
        }
    }

    private void SubscribeToSettings(UserSettings settings)
    {
        settings.PropertyChanged += OnSettingsPropertyChanged;
    }

    private void UnsubscribeFromSettings(UserSettings settings)
    {
        settings.PropertyChanged -= OnSettingsPropertyChanged;
    }

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UserSettings.DeveloperModeEnabled) ||
            e.PropertyName == nameof(UserSettings.VerboseLoggingEnabled))
        {
            if (!_currentSettings.DeveloperModeEnabled)
            {
                if (_currentSettings.VerboseLoggingEnabled)
                {
                    _currentSettings.VerboseLoggingEnabled = false;
                }
                if (_logViewerController.IsValueCreated)
                {
                    _logViewerController.Value.CloseViewer();
                }
            }

            ApplyLoggingLevel(_currentSettings.DeveloperModeEnabled, _currentSettings.VerboseLoggingEnabled);
        }
    }

    #endregion

    #region Logging Level Application & NLog Configuration

    public void ApplyLoggingLevel(bool developerMode, bool verboseLogging)
    {
        var config = LogManager.Configuration;
        if (config == null) return;

        bool enableVerbose =
            DeveloperModePolicy.IsAvailable &&
            developerMode &&
            verboseLogging;
        var verboseRule = config.LoggingRules.FirstOrDefault(r => r.Targets.Any(t => t.Name == "verboseLogger"));
        if (verboseRule != null)
        {
            foreach (LogLevel level in AllLevels)
            {
                verboseRule.DisableLoggingForLevel(level);
            }

            if (enableVerbose)
            {
                foreach (LogLevel level in AllLevels)
                {
                    verboseRule.EnableLoggingForLevel(level);
                }
            }
        }

        _memoryLogService.SetDiagnosticMode(
            DeveloperModePolicy.IsAvailable && developerMode,
            enableVerbose);
        LogManager.ReconfigExistingLoggers();
    }

    #endregion

    #region Resource Cleanup & Disposal

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _settingsService.CurrentChanged -= OnCurrentSettingsChanged;
        UnsubscribeFromSettings(_currentSettings);
        GC.SuppressFinalize(this);
    }

    #endregion
}
