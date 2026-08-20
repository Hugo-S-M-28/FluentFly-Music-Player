namespace FluentFlyoutWPF.Models.PagesModels;

public sealed record AdvancedPageModel(
    bool HardwareAccelerationEnabled = true,
    bool DetailedLoggingEnabled = false,
    int AudioBufferLatencyMs = 100,
    int MaxLogRetainDays = 7)
{
    public bool CanExportDiagnostics(bool isDevBuild, bool devModeEnabled, bool isExporting) =>
        isDevBuild && devModeEnabled && !isExporting;
}
