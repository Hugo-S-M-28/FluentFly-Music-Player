using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Text;
using FluentFlyoutWPF.ViewModels;
using NAudio.CoreAudioApi;
using NLog;

namespace FluentFlyoutWPF.Services;

public sealed class SystemInfoProvider
{
    #region System Information Provider State & Initialization Lifecycle

    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly ISettingsService _settingsService;
    private readonly IMonitorService _monitorService;

    public SystemInfoProvider(
        ISettingsService settingsService,
        IMonitorService monitorService)
    {
        _settingsService = settingsService;
        _monitorService = monitorService;
    }

    #endregion

    #region Diagnostic Snapshot & Report Generation

    public void LogStartupInfo()
    {
        try
        {
            Logger.Info(
                "Startup diagnostic snapshot:{NewLine}{Report}",
                Environment.NewLine,
                GenerateSystemInfoReport());
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to log startup diagnostic snapshot");
        }
    }

    public string GenerateSystemInfoReport()
    {
        var builder = new StringBuilder();
        builder.AppendLine("FLUENTFLYOUT DIAGNOSTIC SYSTEM REPORT");
        builder.AppendLine($"Generated: {DateTimeOffset.Now:O}");
        builder.AppendLine();

        AppendApplicationInfo(builder);
        AppendRuntimeInfo(builder);
        AppendSystemInfo(builder);
        AppendProcessMetrics(builder);
        AppendMonitorsInfo(builder);
        AppendAudioDevicesInfo(builder);

        return builder.ToString();
    }

    #endregion

    #region Section Builders (App, Runtime, System, Process, Monitors, Audio)

    private void AppendApplicationInfo(StringBuilder builder)
    {
        builder.AppendLine("[APPLICATION]");
        try
        {
            Assembly assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
            UserSettings settings = _settingsService.Current;
            builder.AppendLine("  Name: FluentFlyout");
            builder.AppendLine($"  Version: {assembly.GetName().Version?.ToString() ?? "Unknown"}");
            builder.AppendLine($"  Executable: {Environment.ProcessPath ?? "Unavailable"}");
            builder.AppendLine($"  Session ID: {DiagnosticSession.SessionId}");
            builder.AppendLine($"  Session started: {DiagnosticSession.StartedAt:O}");
            builder.AppendLine($"  Process ID: {Environment.ProcessId}");
            builder.AppendLine($"  Developer mode: {settings.DeveloperModeEnabled}");
            builder.AppendLine($"  Verbose logging: {settings.VerboseLoggingEnabled}");
        }
        catch (Exception ex)
        {
            AppendUnavailable(builder, "application information", ex);
        }

        builder.AppendLine();
    }

    private static void AppendRuntimeInfo(StringBuilder builder)
    {
        builder.AppendLine("[RUNTIME]");
        try
        {
            builder.AppendLine($"  Framework: {RuntimeInformation.FrameworkDescription}");
            builder.AppendLine($"  Runtime identifier: {RuntimeInformation.RuntimeIdentifier}");
            builder.AppendLine($"  Process architecture: {RuntimeInformation.ProcessArchitecture}");
            builder.AppendLine($"  Server GC: {GCSettings.IsServerGC}");
            builder.AppendLine($"  GC latency mode: {GCSettings.LatencyMode}");
        }
        catch (Exception ex)
        {
            AppendUnavailable(builder, "runtime information", ex);
        }

        builder.AppendLine();
    }

    private static void AppendSystemInfo(StringBuilder builder)
    {
        builder.AppendLine("[SYSTEM]");
        try
        {
            builder.AppendLine($"  OS: {RuntimeInformation.OSDescription}");
            builder.AppendLine($"  OS architecture: {RuntimeInformation.OSArchitecture}");
            builder.AppendLine($"  Processor count: {Environment.ProcessorCount}");
            builder.AppendLine($"  System page size: {Environment.SystemPageSize.ToString(CultureInfo.InvariantCulture)} bytes");
        }
        catch (Exception ex)
        {
            AppendUnavailable(builder, "system information", ex);
        }

        builder.AppendLine();
    }

    private static void AppendProcessMetrics(StringBuilder builder)
    {
        builder.AppendLine("[PROCESS]");
        try
        {
            using Process process = Process.GetCurrentProcess();
            AppendBytes(builder, "Working set", process.WorkingSet64);
            AppendBytes(builder, "Private memory", process.PrivateMemorySize64);
            AppendBytes(builder, "Managed memory", GC.GetTotalMemory(false));
            builder.AppendLine($"  Thread count: {process.Threads.Count}");
            builder.AppendLine($"  Handle count: {process.HandleCount}");
        }
        catch (Exception ex)
        {
            AppendUnavailable(builder, "process metrics", ex);
        }

        builder.AppendLine();
    }

    private void AppendMonitorsInfo(StringBuilder builder)
    {
        builder.AppendLine("[MONITORS]");
        try
        {
            var monitors = _monitorService.GetMonitors();
            builder.AppendLine($"  Count: {monitors.Count}");
            for (int index = 0; index < monitors.Count; index++)
            {
                var monitor = monitors[index];
                double scaleX = monitor.dpiX / 96d;
                double scaleY = monitor.dpiY / 96d;
                builder.AppendLine($"  Monitor {index + 1}: {monitor.deviceName}");
                builder.AppendLine($"    Device ID: {monitor.deviceId}");
                builder.AppendLine($"    Primary: {monitor.isPrimary}");
                builder.AppendLine(
                    $"    Resolution: {monitor.monitorArea.Width:F0}x{monitor.monitorArea.Height:F0} at " +
                    $"({monitor.monitorArea.Left:F0},{monitor.monitorArea.Top:F0})");
                builder.AppendLine(
                    $"    Work area: {monitor.workArea.Width:F0}x{monitor.workArea.Height:F0}");
                builder.AppendLine(
                    $"    DPI: {monitor.dpiX}x{monitor.dpiY} (scale {scaleX:P0} x {scaleY:P0})");
            }
        }
        catch (Exception ex)
        {
            AppendUnavailable(builder, "monitor information", ex);
        }

        builder.AppendLine();
    }

    private static void AppendAudioDevicesInfo(StringBuilder builder)
    {
        builder.AppendLine("[AUDIO OUTPUT]");
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using MMDevice defaultDevice =
                enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            builder.AppendLine(
                $"  Default multimedia device: {defaultDevice.FriendlyName} " +
                $"[ID: {defaultDevice.ID}] ({defaultDevice.State})");

            var devices = enumerator.EnumerateAudioEndPoints(
                DataFlow.Render,
                DeviceState.Active);
            builder.AppendLine($"  Active endpoints: {devices.Count}");
            foreach (MMDevice device in devices)
            {
                builder.AppendLine(
                    $"    - {device.FriendlyName} [ID: {device.ID}] ({device.State})");
            }
        }
        catch (Exception ex)
        {
            AppendUnavailable(builder, "audio output information", ex);
        }

        builder.AppendLine();
    }

    #endregion

    #region Formatting & Logging Helpers

    private static void AppendBytes(StringBuilder builder, string label, long bytes)
    {
        builder.AppendLine(
            $"  {label}: {(bytes / (1024d * 1024d)).ToString("F2", CultureInfo.InvariantCulture)} MB " +
            $"({bytes.ToString(CultureInfo.InvariantCulture)} bytes)");
    }

    private static void AppendUnavailable(
        StringBuilder builder,
        string section,
        Exception exception)
    {
        Logger.Warn(exception, "Failed to collect {DiagnosticSection}", section);
        builder.AppendLine($"  Status: Unavailable ({exception.GetType().Name}: {exception.Message})");
    }

    #endregion
}
