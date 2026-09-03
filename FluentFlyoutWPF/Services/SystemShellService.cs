using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;
using NLog;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;

namespace FluentFlyoutWPF.Services;

#region SystemShellService (Explorer & URL)

public class SystemShellService : ISystemShellService
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string pFrom;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? lpszProgressTitle;
    }

    private const uint FO_DELETE = 0x0003;
    private const ushort FOF_ALLOWUNDO = 0x0040;
    private const ushort FOF_NOCONFIRMATION = 0x0010;
    private const ushort FOF_SILENT = 0x0004;
    private const ushort FOF_NOERRORUI = 0x0400;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

    public void RevealInFileExplorer(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        var directory = Path.GetDirectoryName(filePath);
        if (directory == null || !Directory.Exists(directory))
        {
            return;
        }

        Process.Start("explorer.exe", $"/select,\"{filePath}\"");
    }

    public void OpenUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            LogManager.GetCurrentClassLogger().Error(ex, "Failed to open URL: {Url}", url);
        }
    }

    public bool SendToRecycleBin(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return false;
        }

        try
        {
            var shf = new SHFILEOPSTRUCT
            {
                wFunc = FO_DELETE,
                pFrom = filePath + "\0\0",
                fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI
            };

            int result = SHFileOperation(ref shf);
            if (result == 0 && !shf.fAnyOperationsAborted)
            {
                return true;
            }

            LogManager.GetCurrentClassLogger().Warn(
                "SHFileOperation to recycle bin returned {Result} for {FilePath}",
                result,
                filePath);
            return false;
        }
        catch (Exception ex)
        {
            LogManager.GetCurrentClassLogger().Error(
                ex,
                "Failed to send file to recycle bin: {FilePath}",
                filePath);
            return false;
        }
    }
}

#endregion

#region AppShellService (Settings, Logs, Startup, Restart)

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

#endregion
