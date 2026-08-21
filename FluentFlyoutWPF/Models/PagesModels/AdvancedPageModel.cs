namespace FluentFlyoutWPF.Models.PagesModels;

#region Advanced Page Model

public sealed record AdvancedPageModel(
    bool HardwareAccelerationEnabled = true,
    bool DetailedLoggingEnabled = false,
    int AudioBufferLatencyMs = 100,
    int MaxLogRetainDays = 7)
{
    #region Diagnostics Validation

    public bool CanExportDiagnostics(
        bool isDevBuild,
        bool devModeEnabled,
        bool isExporting)
    {
        return isDevBuild &&
               devModeEnabled &&
               !isExporting;
    }

    #endregion
}

#endregion
