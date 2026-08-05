using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using NLog;
using Xunit;

namespace FluentFlyout.Tests;

[Collection("Diagnostic logging")]
public class MemoryLogServiceTests
{
    [Fact]
    public void Capture_StoresCompleteExceptionAndSessionMetadata()
    {
        var service = new MemoryLogService();
        var exception = new InvalidOperationException(
            "outer",
            new ArgumentException("inner"));
        var logEvent = new LogEventInfo(
            LogLevel.Error,
            "Diagnostic.Test",
            "Captured failure")
        {
            Exception = exception,
            TimeStamp = DateTime.Now
        };

        service.CaptureForTesting(logEvent);

        DiagnosticLogEntry entry = Assert.Single(service.GetSnapshot());
        Assert.Equal("Error", entry.Level);
        Assert.Equal("Diagnostic.Test", entry.Logger);
        Assert.Equal("Captured failure", entry.Message);
        Assert.Contains(nameof(InvalidOperationException), entry.FormattedException);
        Assert.Contains(nameof(ArgumentException), entry.FormattedException);
        Assert.Equal(Environment.ProcessId, entry.ProcessId);
        Assert.Equal(DiagnosticSession.SessionId, entry.SessionId);
        Assert.NotEqual(default(DateTimeOffset), entry.Timestamp);
    }

    [Fact]
    public void Capture_UsesBoundedFifoBuffer()
    {
        var service = new MemoryLogService();

        for (int index = 0;
             index < MemoryLogService.NormalMaximumEntries + 5;
             index++)
        {
            service.CaptureForTesting(new LogEventInfo(
                LogLevel.Info,
                "Diagnostic.Buffer",
                $"entry-{index}"));
        }

        var snapshot = service.GetSnapshot();
        Assert.Equal(MemoryLogService.NormalMaximumEntries, snapshot.Count);
        Assert.Equal("entry-5", snapshot[0].Message);
        Assert.Equal(
            $"entry-{MemoryLogService.NormalMaximumEntries + 4}",
            snapshot[^1].Message);
    }

    [Fact]
    public void DiagnosticMode_ExpandsAndThenTrimsTheBuffer()
    {
        var service = new MemoryLogService();
        service.SetDiagnosticMode(developerMode: true, verboseEnabled: false);

        for (int index = 0; index < MemoryLogService.NormalMaximumEntries + 10; index++)
        {
            service.CaptureForTesting(new LogEventInfo(
                LogLevel.Info,
                "Diagnostic.Buffer",
                $"entry-{index}"));
        }

        Assert.Equal(MemoryLogService.MaximumEntries, service.Capacity);
        Assert.Equal(MemoryLogService.NormalMaximumEntries + 10, service.GetSnapshot().Count);

        service.SetDiagnosticMode(developerMode: false, verboseEnabled: false);

        Assert.Equal(MemoryLogService.NormalMaximumEntries, service.Capacity);
        Assert.Equal(MemoryLogService.NormalMaximumEntries, service.GetSnapshot().Count);
    }

    [Fact]
    public void Clear_EmptiesBufferAndRaisesNotification()
    {
        var service = new MemoryLogService();
        int cleared = 0;
        service.LogsCleared += () => cleared++;
        service.CaptureForTesting(new LogEventInfo(
            LogLevel.Info,
            "Diagnostic.Clear",
            "entry"));

        service.Clear();

        Assert.Empty(service.GetSnapshot());
        Assert.Equal(1, cleared);
    }
}

[CollectionDefinition("Diagnostic logging", DisableParallelization = true)]
public sealed class DiagnosticLoggingCollection;
