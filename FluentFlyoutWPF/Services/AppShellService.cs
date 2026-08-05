using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Classes.Utils;
using Microsoft.Win32;
using NLog;
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace FluentFlyoutWPF.Services;

public class AppShellService : IAppShellService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly IAppNavigationService _navigationService;
    private readonly ISystemShellService _systemShellService;

    public AppShellService(IAppNavigationService navigationService, ISystemShellService systemShellService)
    {
        _navigationService = navigationService;
        _systemShellService = systemShellService;
    }

    public void OpenSettings()
    {
        _navigationService.OpenSettings(SettingsSection.System);
    }

    public void OpenLogsFolder()
    {
        try
        {
            string logsPath = FileSystemHelper.GetLogsPath();
            _systemShellService.RevealInFileExplorer(logsPath);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to open logs folder");
            throw;
        }
    }

    public void SetStartupBehavior(bool enable)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
            writable: true);
        if (key is null)
        {
            throw new InvalidOperationException("Windows startup registry key is unavailable.");
        }

        const string appName = "FluentFlyout";
        if (!enable)
        {
            key.DeleteValue(appName, throwOnMissingValue: false);
            return;
        }

        string? executablePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            throw new FileNotFoundException("Application executable not found.", executablePath);
        }

        key.SetValue(appName, executablePath);
    }

    public void RestartApplication()
    {
        string? executablePath = Environment.ProcessPath
            ?? Process.GetCurrentProcess().MainModule?.FileName;
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            throw new FileNotFoundException("Application executable not found.", executablePath);
        }

        Application.Current.Shutdown();
        Process.Start(new ProcessStartInfo(executablePath)
        {
            UseShellExecute = true
        });
    }
}
