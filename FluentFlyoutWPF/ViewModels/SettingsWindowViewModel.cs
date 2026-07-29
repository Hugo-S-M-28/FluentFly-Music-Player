using System;
using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyout.Classes;
using FluentFlyoutWPF.Classes.Messages;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Pages;
using Microsoft.Win32;
using NLog;

namespace FluentFlyoutWPF.ViewModels;

public partial class SettingsWindowViewModel : ObservableObject, IDisposable
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly IFileDialogService _fileDialogService;
    private readonly IDialogService _dialogService;
    private readonly ISystemShellService _systemShellService;
    private readonly IAppShellService _appShellService;
    private readonly IWindowManager _windowManager;
    private readonly ISettingsService _settingsService;
    private readonly IMessenger _messenger;
    private bool _isNavigationActive;
    private bool _isDisposed;

    public event EventHandler<Type>? NavigationRequested;
    public event EventHandler? ThemeRefreshRequested;

    public Type? CurrentPageType { get; private set; }

    public UserSettings Settings => _settingsService.Current;
    public ObservableCollection<Models.MonitorOption> MonitorOptions { get; }

    public SettingsWindowViewModel(
        IFileDialogService fileDialogService,
        IDialogService dialogService,
        ISystemShellService systemShellService,
        IAppShellService appShellService,
        IWindowManager windowManager,
        IMonitorService monitorService,
        ISettingsService settingsService,
        IMessenger messenger)
    {
        _fileDialogService = fileDialogService;
        _dialogService = dialogService;
        _systemShellService = systemShellService;
        _appShellService = appShellService;
        _windowManager = windowManager;
        _settingsService = settingsService;
        _messenger = messenger;
        MonitorOptions = new ObservableCollection<Models.MonitorOption>(monitorService.GetMonitorOptions());

        Settings.PropertyChanged += OnSettingsPropertyChanged;

        WindowBlurHelper.AcrylicSupportChanged += OnAcrylicSupportChanged;
    }

    public void ActivateNavigation(Type? requestedPageType)
    {
        if (_isDisposed)
        {
            return;
        }

        if (!_isNavigationActive)
        {
            _messenger.Register<ThemeChangedMessage>(
                this,
                static (recipient, _) =>
                    ((SettingsWindowViewModel)recipient).ThemeRefreshRequested?.Invoke(
                        recipient,
                        EventArgs.Empty));
            _isNavigationActive = true;
        }

        NavigateToPage(requestedPageType ??
            SettingsHomePageResolver.ResolveHomePage(Settings.PlaybackSourceMode));
    }

    public void DeactivateNavigation()
    {
        if (!_isNavigationActive)
        {
            return;
        }

        _messenger.Unregister<ThemeChangedMessage>(this);
        _isNavigationActive = false;
    }

    public void NavigateToPage(Type pageType)
    {
        CurrentPageType = SettingsHomePageResolver.Normalize(
            pageType,
            Settings.PlaybackSourceMode);
        NavigationRequested?.Invoke(this, CurrentPageType);
    }

    public void AcceptNavigatedPage(Type pageType)
    {
        CurrentPageType = SettingsHomePageResolver.Normalize(
            pageType,
            Settings.PlaybackSourceMode);
    }

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UserSettings.TaskbarVisualizerPosition))
        {
            OnPropertyChanged(nameof(TaskbarVisualizerPosition));
        }
        else if (e.PropertyName == nameof(UserSettings.Startup))
        {
            SetStartup(Settings.Startup);
        }
        else if (e.PropertyName == nameof(UserSettings.NIconHide))
        {
            SetNIconHide(Settings.NIconHide);
        }

        if (!_isNavigationActive)
        {
            return;
        }

        if (e.PropertyName == nameof(UserSettings.PlaybackSourceMode) &&
            CurrentPageType is { } current &&
            (current == typeof(HomePage) || current == typeof(ExternalHomePage)))
        {
            NavigateToPage(SettingsHomePageResolver.ResolveHomePage(
                Settings.PlaybackSourceMode));
        }
        else if (e.PropertyName == nameof(UserSettings.AppTheme))
        {
            ThemeRefreshRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool IsAcrylicSupported => WindowBlurHelper.IsAcrylicSupported;
    public string AcrylicUnsupportedToolTip =>
        IsAcrylicSupported
            ? string.Empty
            : WindowBlurHelper.LastAcrylicFailureMessage is { Length: > 0 } message
            ? $"Acrylic no esta disponible; se usara Mica. Detalle: {message}"
            : "Acrylic no esta disponible en esta version/configuracion de Windows; se usara Mica.";

    public int TaskbarVisualizerPosition
    {
        get => Settings.TaskbarVisualizerPosition;
        set
        {
            if (Settings.TaskbarVisualizerPosition != value)
            {
                Settings.TaskbarVisualizerPosition = value;
                OnPropertyChanged();
            }
        }
    }

    [RelayCommand]
    public async Task ExportSettingsAsync()
    {
        var filePath = _fileDialogService.SaveFile(
            LocalizationManager.GetString("ExportSettings"),
            LocalizationManager.GetString("Settings_LoadConfigFilter"),
            $"FluentFlyout_Settings_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.xml"
        );

        if (!string.IsNullOrEmpty(filePath))
        {
            try
            {
                _settingsService.Save(filePath);

                var successTitle = LocalizationManager.GetString("ExportSuccessful");
                var successContent = LocalizationManager.GetString("SettingsExportedSuccessfully");
                await _dialogService.ShowMessageAsync(successTitle, successContent);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Error exporting settings");

                var failedTitle = LocalizationManager.GetString("ExportFailed");
                var failedContent = LocalizationManager.GetString("FailedToExportSettings");
                await _dialogService.ShowErrorAsync(failedTitle, failedContent);
            }
        }
    }

    [RelayCommand]
    public async Task ImportSettingsAsync()
    {
        var filePath = _fileDialogService.OpenFile(
            LocalizationManager.GetString("Settings_LoadConfigTitle"),
            LocalizationManager.GetString("Settings_LoadConfigFilter")
        );

        if (!string.IsNullOrEmpty(filePath))
        {
            var confirmTitle = LocalizationManager.GetString("ImportSettings");
            var confirmContent = LocalizationManager.GetString("ImportSettingsWarning");
            var confirmed = await _dialogService.ShowConfirmAsync(confirmTitle, confirmContent);

            if (confirmed)
            {
                try
                {
                    _settingsService.Load(filePath);
                    _settingsService.Save();

                    var successTitle = LocalizationManager.GetString("ImportSuccessful");
                    var successContent = LocalizationManager.GetString("SettingsImportedSuccessfully");
                    await _dialogService.ShowMessageAsync(successTitle, successContent);

                    Application.Current.Shutdown();
                    var exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
                    if (exePath != null) System.Diagnostics.Process.Start(exePath);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Error importing settings");

                    var failedTitle = LocalizationManager.GetString("ImportFailed");
                    var failedContent = LocalizationManager.GetString("FailedToImportSettings");
                    await _dialogService.ShowErrorAsync(failedTitle, failedContent);
                }
            }
        }
    }

    [RelayCommand]
    public void NavigateUrl(string url)
    {
        _systemShellService.OpenUrl(url);
    }

    [RelayCommand]
    public void SetStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);
            if (key == null) return;
            const string appName = "FluentFlyout";
            var executablePath = Environment.ProcessPath;

            if (enable)
            {
                if (File.Exists(executablePath))
                {
                    key.SetValue(appName, executablePath);
                }
                else
                {
                    throw new FileNotFoundException("Application executable not found");
                }
            }
            else
            {
                if (key.GetValue(appName) != null)
                {
                    key.DeleteValue(appName, false);
                }
            }
        }
        catch (Exception ex)
        {
            var title = LocalizationManager.GetString("Edit_ErrorTitle");
            var message = $"{LocalizationManager.GetString("Error_FailedSetStartup")}: {ex.Message}";
            _ = _dialogService.ShowErrorAsync(title, message);
        }
    }

    [RelayCommand]
    public void SetNIconHide(bool isChecked)
    {
        _messenger.Send(new TrayIconStateMessage(!isChecked));
    }

    [RelayCommand]
    public void ResetLibraryLayout()
    {
        Settings.LibraryGridItemSize = 160.0;
        Settings.LibraryTrackIconSize = 40.0;
        Settings.LibraryItemCornerRadius = 12.0;
    }

    public void SaveSettings()
    {
        _settingsService.Save();
    }

    [RelayCommand]
    public async Task ViewLogsAsync()
    {
        try
        {
            _appShellService.OpenLogsFolder();
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to open logs folder");
            var title = LocalizationManager.GetString("Edit_ErrorTitle") ?? "Error";
            var message = $"{LocalizationManager.GetString("ViewLogsDescription") ?? "No se pudo abrir la carpeta de registros"}: {ex.Message}";
            await _dialogService.ShowErrorAsync(title, message);
        }
    }

    [RelayCommand]
    public void NavigateToAdvanced()
    {
        _windowManager.NavigateSettings(typeof(AdvancedPage));
    }

    private void OnAcrylicSupportChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsAcrylicSupported));
        OnPropertyChanged(nameof(AcrylicUnsupportedToolTip));
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        DeactivateNavigation();
        _isDisposed = true;
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        WindowBlurHelper.AcrylicSupportChanged -= OnAcrylicSupportChanged;
        NavigationRequested = null;
        ThemeRefreshRequested = null;
        GC.SuppressFinalize(this);
    }
}

// Alias for backwards compatibility during migration
public class SettingsShellViewModel : SettingsWindowViewModel
{
    public SettingsShellViewModel(
        IFileDialogService fileDialogService,
        IDialogService dialogService,
        ISystemShellService systemShellService,
        IAppShellService appShellService,
        IWindowManager windowManager,
        IMonitorService monitorService,
        ISettingsService settingsService,
        IMessenger messenger)
        : base(fileDialogService, dialogService, systemShellService, appShellService, windowManager, monitorService, settingsService, messenger)
    {
    }
}
