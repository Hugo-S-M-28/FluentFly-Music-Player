using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Services;
using NLog;

namespace FluentFlyoutWPF.ViewModels;

public partial class SettingsWindowViewModel : ObservableObject, IDisposable, IViewLifecycleAware
{
    #region Service Dependencies, Navigation State & Initialization Lifecycle

    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly IFileDialogService _fileDialogService;
    private readonly IDialogService _dialogService;
    private readonly ISystemShellService _systemShellService;
    private readonly IAppShellService _appShellService;
    private readonly IAppNavigationService _navigationService;
    private readonly ISettingsService _settingsService;
    private readonly IAcrylicSupportService _acrylicSupportService;
    private readonly IMessenger _messenger;
    private bool _isNavigationActive;

    public event EventHandler<SettingsNavigationRequest>? NavigationRequested;
    public event EventHandler? ThemeRefreshRequested;

    public SettingsSection CurrentSection { get; private set; } = SettingsSection.Home;
    public SettingsNavigationRequest CurrentNavigationRequest =>
        new(CurrentSection, Settings.PlaybackSourceMode);

    public UserSettings Settings => _settingsService.Current;
    public ObservableCollection<Models.MonitorOption> MonitorOptions { get; }

    public SettingsWindowModel WindowModel { get; }

    public SettingsWindowViewModel(
        IFileDialogService fileDialogService,
        IDialogService dialogService,
        ISystemShellService systemShellService,
        IAppShellService appShellService,
        IAppNavigationService navigationService,
        IMonitorService monitorService,
        ISettingsService settingsService,
        IAcrylicSupportService acrylicSupportService,
        IMessenger messenger,
        SettingsWindowModel windowModel)
    {
        _fileDialogService = fileDialogService;
        _dialogService = dialogService;
        _systemShellService = systemShellService;
        _appShellService = appShellService;
        _navigationService = navigationService;
        _settingsService = settingsService;
        _acrylicSupportService = acrylicSupportService;
        _messenger = messenger;
        WindowModel = windowModel;
        MonitorOptions = new ObservableCollection<Models.MonitorOption>(monitorService.GetMonitorOptions());

        Settings.PropertyChanged += OnSettingsPropertyChanged;

        _acrylicSupportService.SupportChanged += OnAcrylicSupportChanged;
    }



    #endregion

    #region Section Navigation Routing & Activation Handlers

    public void ActivateNavigation(SettingsSection requestedSection)
    {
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

        NavigateToSection(requestedSection);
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

    public void OnActivated() => ActivateNavigation(CurrentSection);

    public void OnDeactivated()
    {
        DeactivateNavigation();
        SaveSettings();
    }

    public void OnClosed() => Dispose();

    public void NavigateToSection(SettingsSection section)
    {
        CurrentSection = section;
        NavigationRequested?.Invoke(this, CurrentNavigationRequest);
    }

    public void AcceptNavigatedSection(SettingsSection section)
    {
        CurrentSection = section;
    }



    #endregion

    #region Settings Property Subscriptions & Acrylic Guard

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
            CurrentSection == SettingsSection.Home)
        {
            NavigateToSection(SettingsSection.Home);
        }
        else if (e.PropertyName == nameof(UserSettings.AppTheme))
        {
            ThemeRefreshRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool IsAcrylicSupported => _acrylicSupportService.IsSupported;
    public string AcrylicUnsupportedToolTip =>
        WindowModel.FormatAcrylicToolTip(IsAcrylicSupported, _acrylicSupportService.FailureMessage);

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


    #endregion

    #region Settings Import, Export & Reset Commands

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

                    _appShellService.RestartApplication();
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
            _appShellService.SetStartupBehavior(enable);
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
        Settings.ResetLibraryAppearance();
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
        _navigationService.OpenSettings(SettingsSection.Advanced);
    }

    private void OnAcrylicSupportChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsAcrylicSupported));
        OnPropertyChanged(nameof(AcrylicUnsupportedToolTip));
    }



    #endregion

    #region Resource Cleanup & Navigation Disposal

    public void Dispose()
    {
        DeactivateNavigation();
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        _acrylicSupportService.SupportChanged -= OnAcrylicSupportChanged;
        GC.SuppressFinalize(this);
    }
    #endregion
}
