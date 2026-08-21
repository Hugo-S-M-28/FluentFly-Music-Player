using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

using FluentFlyoutWPF.Models.PagesModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed partial class AdvancedPageViewModel : SettingsPageViewModel
{
    #region Advanced Page Dependencies & Initialization Lifecycle

    private readonly LogViewerController _logViewerController;
    private readonly DiagnosticExportService _diagnosticExportService;
    private readonly IAppShellService _appShellService;
    private readonly IUiDispatcher _uiDispatcher;

    public AdvancedPageModel PageModel { get; }

    public AdvancedPageViewModel(
        SettingsWindowViewModel shell,
        LogViewerController logViewerController,
        DiagnosticExportService diagnosticExportService,
        IAppShellService appShellService,
        IUiDispatcher uiDispatcher,
        AdvancedPageModel pageModel)
        : base(shell)
    {
        _logViewerController = logViewerController;
        _diagnosticExportService = diagnosticExportService;
        _appShellService = appShellService;
        _uiDispatcher = uiDispatcher;
        PageModel = pageModel;
        Settings.PropertyChanged += OnSettingsPropertyChanged;
    }

    #endregion

    #region Diagnostic & Logging State

    public bool IsDevelopmentBuild => DeveloperModePolicy.IsAvailable;

    [ObservableProperty]
    private bool _isExporting;

    partial void OnIsExportingChanged(bool value) =>
        ExportDiagnosticsCommand.NotifyCanExecuteChanged();

    private bool CanExportDiagnostics() =>
        PageModel.CanExportDiagnostics(IsDevelopmentBuild, Settings.DeveloperModeEnabled, IsExporting);

    #endregion

    #region Diagnostics Commands & Actions

    [RelayCommand]
    private void OpenLogsFolder()
    {
        if (!IsDevelopmentBuild || !Settings.DeveloperModeEnabled)
        {
            return;
        }

        try
        {
            _appShellService.OpenLogsFolder();
        }
        catch (Exception ex)
        {
            NLog.LogManager.GetCurrentClassLogger().Error(ex, "Failed to open logs folder from AdvancedPage");
        }
    }

    [RelayCommand]
    private void OpenLogViewer()
    {
        if (IsDevelopmentBuild && Settings.DeveloperModeEnabled)
        {
            _logViewerController.OpenViewer();
        }
    }

    [RelayCommand(CanExecute = nameof(CanExportDiagnostics))]
    private async Task ExportDiagnosticsAsync()
    {
        if (!IsDevelopmentBuild || !Settings.DeveloperModeEnabled || IsExporting)
        {
            return;
        }

        try
        {
            IsExporting = true;
            await _diagnosticExportService.ExportDiagnosticsAsync();
        }
        catch (Exception ex)
        {
            NLog.LogManager.GetCurrentClassLogger().Error(ex, "Failed to export diagnostic package from AdvancedPage");
        }
        finally
        {
            IsExporting = false;
        }
    }

    [RelayCommand]
    private void TestUiException()
    {
        if (!IsDevelopmentBuild || !Settings.DeveloperModeEnabled)
        {
            return;
        }

        _ = _uiDispatcher.InvokeAsync(() =>
        {
            throw new DiagnosticTestException("Simulated UI thread exception for developer diagnostics verification (diagnostic-test)");
        });
    }

    #endregion

    #region Settings Handlers & Disposal

    private void OnSettingsPropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UserSettings.DeveloperModeEnabled))
        {
            ExportDiagnosticsCommand.NotifyCanExecuteChanged();
        }
    }

    public override void Dispose()
    {
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        base.Dispose();
    }

    #endregion
}
