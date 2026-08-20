using System.IO.Compression;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using NLog;
using Xunit;

namespace FluentFlyout.Tests;

[Collection("Diagnostic logging")]
public sealed class DiagnosticServicesTests
{
    [Fact]
    public void LoggingService_TracksReplacementSettingsAndControlsAllVerboseLevels()
    {
        var settings = new SettingsService(
            Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.xml"),
            new UserSettings());
        var memory = new MemoryLogService();
        using var logging = new LoggingService(
            settings,
            new Lazy<LogViewerController>(() => null!),
            memory);

        var verboseRule = Assert.Single(
            LogManager.Configuration!.LoggingRules,
            rule => rule.Targets.Any(target => target.Name == "verboseLogger"));
        Assert.All(
            DiagnosticLevels(),
            level => Assert.False(verboseRule.IsLoggingEnabledForLevel(level)));

        settings.Replace(new UserSettings
        {
            DeveloperModeEnabled = true,
            VerboseLoggingEnabled = true
        });

        Assert.All(
            DiagnosticLevels(),
            level => Assert.Equal(
                DeveloperModePolicy.IsAvailable,
                verboseRule.IsLoggingEnabledForLevel(level)));

        settings.Replace(new UserSettings());

        Assert.All(
            DiagnosticLevels(),
            level => Assert.False(verboseRule.IsLoggingEnabledForLevel(level)));
    }

    [Fact]
    public void DiagnosticTestException_IsDetectedThroughNestedAndAggregateExceptions()
    {
        var nested = new InvalidOperationException(
            "wrapper",
            new DiagnosticTestException());
        var aggregate = new AggregateException(
            new ArgumentException("other"),
            nested);

        Assert.True(DiagnosticTestException.IsContainedIn(nested));
        Assert.True(DiagnosticTestException.IsContainedIn(aggregate));
        Assert.False(DiagnosticTestException.IsContainedIn(
            new InvalidOperationException("real failure")));
    }

    [Fact]
    public async Task LogViewer_PauseStopsScrollingButDoesNotDropEntries()
    {
        var memory = new MemoryLogService();
        var dialog = new FakeDialogService { ConfirmResult = true };
        using var viewModel = new LogViewerWindowViewModel(
            memory,
            dialog,
            new TestUiDispatcher(),
            new LogViewerWindowModel())
        {
            IsPaused = true
        };
        int scrollRequests = 0;
        viewModel.RequestScrollToBottom += () => scrollRequests++;

        memory.CaptureForTesting(new LogEventInfo(
            LogLevel.Info,
            "Diagnostic.Viewer",
            "entry kept while paused"));

        Assert.Contains(
            viewModel.Entries,
            entry => entry.Message == "entry kept while paused");
        Assert.Equal(0, scrollRequests);

        await viewModel.ClearLogsCommand.ExecuteAsync(null);
        Assert.Empty(viewModel.Entries);
        Assert.Equal(1, dialog.ConfirmCalls);
    }

    [Fact]
    public async Task Export_CreatesValidatedPrivacyScopedZipAndRevealsIt()
    {
        string tempDirectory = Path.Combine(
            Path.GetTempPath(),
            "FluentFlyoutDiagnosticTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);
        string zipPath = Path.Combine(tempDirectory, "diagnostics.zip");

        try
        {
            var fileDialog = new FakeFileDialogService(zipPath);
            var dialog = new FakeDialogService();
            var shell = new FakeSystemShellService();
            var settings = new SettingsService(
                Path.Combine(tempDirectory, "settings.xml"),
                new UserSettings
                {
                    DeveloperModeEnabled = true,
                    VerboseLoggingEnabled = true
                });
            var provider = new SystemInfoProvider(settings, new MonitorService());
            var exporter = new DiagnosticExportService(
                fileDialog,
                dialog,
                shell,
                provider);

            bool exported = await exporter.ExportDiagnosticsAsync(TestContext.Current.CancellationToken);

            Assert.True(exported);
            Assert.True(File.Exists(zipPath));
            Assert.Equal(zipPath, shell.RevealedPath);
            Assert.Contains("*.zip", fileDialog.Filter, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith(
                "FluentFlyout_Diagnostics_",
                fileDialog.DefaultFileName,
                StringComparison.Ordinal);

            using ZipArchive archive = ZipFile.OpenRead(zipPath);
            Assert.NotNull(archive.GetEntry("system-info.txt"));
            Assert.NotNull(archive.GetEntry("manifest.txt"));
            Assert.DoesNotContain(
                archive.Entries,
                entry => entry.FullName.EndsWith(
                    "settings.xml",
                    StringComparison.OrdinalIgnoreCase));

            using var reader = new StreamReader(
                archive.GetEntry("system-info.txt")!.Open());
            string report = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
            Assert.Contains("[APPLICATION]", report);
            Assert.Contains("[MONITORS]", report);
            Assert.Contains("[AUDIO OUTPUT]", report);
            Assert.DoesNotContain("User Domain / Name:", report);
            Assert.DoesNotContain("Machine Name:", report);
        }
        finally
        {
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, recursive: true);
            }
        }
    }

    private static LogLevel[] DiagnosticLevels() =>
    [
        LogLevel.Trace,
        LogLevel.Debug,
        LogLevel.Info,
        LogLevel.Warn,
        LogLevel.Error,
        LogLevel.Fatal
    ];

    private sealed class FakeFileDialogService(string path) : IFileDialogService
    {
        public string Filter { get; private set; } = string.Empty;
        public string DefaultFileName { get; private set; } = string.Empty;

        public string? OpenFile(string title, string filter) => null;

        public string? SaveFile(
            string title,
            string filter,
            string defaultFileName = "")
        {
            Filter = filter;
            DefaultFileName = defaultFileName;
            return path;
        }
    }

    private sealed class FakeDialogService : IDialogService
    {
        public bool ConfirmResult { get; init; }
        public int ConfirmCalls { get; private set; }

        public Task ShowErrorAsync(string title, string message) =>
            Task.CompletedTask;

        public Task ShowMessageAsync(string title, string message) =>
            Task.CompletedTask;

        public Task<bool> ShowConfirmAsync(string title, string message)
        {
            ConfirmCalls++;
            return Task.FromResult(ConfirmResult);
        }
    }

    private sealed class FakeSystemShellService : ISystemShellService
    {
        public string? RevealedPath { get; private set; }

        public void RevealInFileExplorer(string filePath)
        {
            RevealedPath = filePath;
        }

        public void OpenUrl(string url)
        {
        }
    }
}
