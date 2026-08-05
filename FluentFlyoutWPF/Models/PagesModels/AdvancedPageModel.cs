using System;

namespace FluentFlyoutWPF.Models.PagesModels;

public sealed record AdvancedPageModel(
    bool HardwareAccelerationEnabled = true,
    bool DetailedLoggingEnabled = false,
    int AudioBufferLatencyMs = 100,
    int MaxLogRetainDays = 7)
{
    public int ClampLatency(int latencyMs) => Math.Clamp(latencyMs, 10, 1000);
    public int ClampRetentionDays(int days) => Math.Clamp(days, 1, 30);

    public bool CanExportDiagnostics(bool isDevBuild, bool devModeEnabled, bool isExporting) =>
        isDevBuild && devModeEnabled && !isExporting;

    public string FormatDiagnosticFileName(DateTime timestamp) =>
        $"FluentFlyout_Diagnostics_{timestamp:yyyyMMdd_HHmmss}.zip";
}
