using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using NLog;

namespace FluentFlyoutWPF.Services;

public sealed class DiagnosticExportService
{
    #region Diagnostic Export Dependencies & Initialization Lifecycle

    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly IFileDialogService _fileDialogService;
    private readonly IDialogService _dialogService;
    private readonly ISystemShellService _systemShellService;
    private readonly SystemInfoProvider _systemInfoProvider;
    private int _isExporting;

    public DiagnosticExportService(
        IFileDialogService fileDialogService,
        IDialogService dialogService,
        ISystemShellService systemShellService,
        SystemInfoProvider systemInfoProvider)
    {
        _fileDialogService = fileDialogService;
        _dialogService = dialogService;
        _systemShellService = systemShellService;
        _systemInfoProvider = systemInfoProvider;
    }

    #endregion

    #region Public Export Pipeline

    public bool IsExporting => Volatile.Read(ref _isExporting) != 0;

    public async Task<bool> ExportDiagnosticsAsync(
        CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _isExporting, 1) != 0)
        {
            await _dialogService.ShowMessageAsync(
                GetText("Diagnostics_ExportBusyTitle", "Export in progress"),
                GetText("Diagnostics_ExportBusyMessage", "A diagnostic package is already being exported."));
            return false;
        }

        string? temporaryPath = null;
        try
        {
            string defaultFileName =
                $"FluentFlyout_Diagnostics_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.zip";
            string? targetPath = _fileDialogService.SaveFile(
                GetText("DevMode_ExportDiagnostics", "Export diagnostic report"),
                GetText("Diagnostics_ZipFilter", "ZIP files (*.zip)|*.zip"),
                defaultFileName);

            if (string.IsNullOrWhiteSpace(targetPath))
            {
                return false;
            }

            string? destinationDirectory = Path.GetDirectoryName(targetPath);
            if (string.IsNullOrWhiteSpace(destinationDirectory))
            {
                throw new InvalidOperationException("The selected diagnostic export path has no directory.");
            }

            Directory.CreateDirectory(destinationDirectory);
            temporaryPath = Path.Combine(
                destinationDirectory,
                $".{Path.GetFileName(targetPath)}.{Guid.NewGuid():N}.tmp");

            LogManager.Flush(TimeSpan.FromSeconds(3));
            await Task.Run(
                () => CreateAndValidatePackage(temporaryPath, cancellationToken),
                cancellationToken);

            File.Move(temporaryPath, targetPath, true);
            temporaryPath = null;

            Logger.Info(
                "Diagnostic package exported. Path={DiagnosticPackagePath}",
                targetPath);
            await _dialogService.ShowMessageAsync(
                GetText("Diagnostics_ExportSuccessTitle", "Diagnostic package exported"),
                GetText("Diagnostics_ExportSuccessMessage", "The diagnostic package was created successfully."));
            _systemShellService.RevealInFileExplorer(targetPath);
            return true;
        }
        catch (OperationCanceledException)
        {
            Logger.Info("Diagnostic package export was canceled");
            return false;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to export diagnostic package");
            await _dialogService.ShowErrorAsync(
                GetText("Diagnostics_ExportErrorTitle", "Diagnostic export failed"),
                $"{GetText("Diagnostics_ExportErrorMessage", "The diagnostic package could not be created.")}{Environment.NewLine}{ex.Message}");
            return false;
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(temporaryPath))
            {
                TryDeleteTemporaryFile(temporaryPath);
            }

            Interlocked.Exchange(ref _isExporting, 0);
        }
    }

    #endregion

    #region Archive Packaging & Validation

    private void CreateAndValidatePackage(
        string temporaryPath,
        CancellationToken cancellationToken)
    {
        string report = _systemInfoProvider.GenerateSystemInfoReport();
        string logsFolder = FileSystemHelper.GetLogsPath();
        string[] logFiles = Directory.Exists(logsFolder)
            ? Directory.GetFiles(logsFolder, "*.txt", SearchOption.TopDirectoryOnly)
            : [];

        var manifest = new StringBuilder();
        manifest.AppendLine("FLUENTFLYOUT DIAGNOSTIC PACKAGE");
        manifest.AppendLine($"Generated: {DateTimeOffset.Now:O}");
        manifest.AppendLine($"Session ID: {DiagnosticSession.SessionId}");
        manifest.AppendLine($"Process ID: {Environment.ProcessId}");
        manifest.AppendLine();
        manifest.AppendLine("CONTENTS");

        using (var output = new FileStream(
                   temporaryPath,
                   FileMode.CreateNew,
                   FileAccess.Write,
                   FileShare.None))
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create))
        {
            cancellationToken.ThrowIfCancellationRequested();
            WriteTextEntry(archive, "system-info.txt", report);
            manifest.AppendLine(
                $"system-info.txt | {Encoding.UTF8.GetByteCount(report)} bytes");

            foreach (string logFile in logFiles.OrderBy(Path.GetFileName))
            {
                cancellationToken.ThrowIfCancellationRequested();
                string entryName = $"logs/{Path.GetFileName(logFile)}";
                ZipArchiveEntry entry = archive.CreateEntry(
                    entryName,
                    CompressionLevel.Optimal);
                using var source = new FileStream(
                    logFile,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                long sourceLength = source.Length;
                using Stream destination = entry.Open();
                source.CopyTo(destination);
                manifest.AppendLine($"{entryName} | {sourceLength} bytes");
            }

            WriteTextEntry(archive, "manifest.txt", manifest.ToString());
        }

        using var validationArchive = ZipFile.OpenRead(temporaryPath);
        if (validationArchive.GetEntry("system-info.txt") is null ||
            validationArchive.GetEntry("manifest.txt") is null)
        {
            throw new InvalidDataException(
                "The diagnostic package is missing required entries.");
        }
    }

    private static void WriteTextEntry(
        ZipArchive archive,
        string entryName,
        string content)
    {
        ZipArchiveEntry entry = archive.CreateEntry(
            entryName,
            CompressionLevel.Optimal);
        using var writer = new StreamWriter(
            entry.Open(),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(content);
    }

    #endregion

    #region File System & Localization Helpers

    private static void TryDeleteTemporaryFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to delete temporary diagnostic package");
        }
    }

    private static string GetText(string key, string fallback)
    {
        string? value = LocalizationManager.GetString(key);
        return string.IsNullOrWhiteSpace(value) || value == $"[{key}]"
            ? fallback
            : value;
    }

    #endregion
}
