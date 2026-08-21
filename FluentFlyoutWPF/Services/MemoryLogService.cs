using System;
using System.Collections.Generic;
using System.Linq;
using FluentFlyoutWPF.Models;
using NLog;
using NLog.Config;
using NLog.Targets;

namespace FluentFlyoutWPF.Services;

public class MemoryLogService
{
    #region Ring Buffer Capacity, State Fields & Events

    public const int NormalMaximumEntries = 400;
    public const int MaximumEntries = 2000;
    private static readonly LogLevel[] AllLevels =
    [
        LogLevel.Trace,
        LogLevel.Debug,
        LogLevel.Info,
        LogLevel.Warn,
        LogLevel.Error,
        LogLevel.Fatal
    ];

    private readonly object _lock = new();
    private readonly Queue<DiagnosticLogEntry> _entries = new(NormalMaximumEntries);
    private readonly LoggingRule _memoryRule;
    private int _capacity = NormalMaximumEntries;

    public event Action<DiagnosticLogEntry>? LogEntryAdded;
    public event Action? LogsCleared;

    public int Capacity
    {
        get
        {
            lock (_lock)
            {
                return _capacity;
            }
        }
    }

    #endregion

    #region In-Memory Log Service Initialization & NLog Target Configuration

    public MemoryLogService()
    {
        var target = new ObservableMemoryTarget(OnLogWritten)
        {
            Name = "memoryLogger"
        };

        var config = LogManager.Configuration ?? new LoggingConfiguration();
        config.AddTarget("memoryLogger", target);

        // Default minimum level is Info unless Verbose is enabled
        _memoryRule = new LoggingRule("*", LogLevel.Info, target);
        config.LoggingRules.Add(_memoryRule);

        LogManager.Configuration = config;
        LogManager.ReconfigExistingLoggers();
    }

    #endregion

    #region Log Ingestion & Entry Dispatching

    private void OnLogWritten(LogEventInfo logEvent)
    {
        string? formattedException = null;
        if (logEvent.Exception != null)
        {
            formattedException = FormatException(logEvent.Exception);
        }

        var entry = new DiagnosticLogEntry(
            Timestamp: new DateTimeOffset(logEvent.TimeStamp),
            Level: logEvent.Level.Name,
            Logger: logEvent.LoggerName ?? string.Empty,
            Message: logEvent.FormattedMessage ?? string.Empty,
            FormattedException: formattedException,
            ProcessId: Environment.ProcessId,
            ThreadId: Environment.CurrentManagedThreadId,
            SessionId: DiagnosticSession.SessionId
        );

        lock (_lock)
        {
            if (_entries.Count >= _capacity)
            {
                _entries.Dequeue();
            }
            _entries.Enqueue(entry);
        }

        RaiseEntryAdded(entry);
    }

    private void RaiseEntryAdded(DiagnosticLogEntry entry)
    {
        foreach (Action<DiagnosticLogEntry> handler in
                 LogEntryAdded?.GetInvocationList().Cast<Action<DiagnosticLogEntry>>() ?? [])
        {
            try
            {
                handler(entry);
            }
            catch
            {
                // A viewer subscriber must never break the NLog target.
            }
        }
    }

    private static string FormatException(Exception ex)
    {
        return ex.ToString();
    }

    internal void CaptureForTesting(LogEventInfo logEvent) =>
        OnLogWritten(logEvent);

    #endregion

    #region Public Snapshot & State Mutation

    public IReadOnlyList<DiagnosticLogEntry> GetSnapshot()
    {
        lock (_lock)
        {
            return _entries.ToList();
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _entries.Clear();
        }
        foreach (Action handler in LogsCleared?.GetInvocationList() ?? [])
        {
            try
            {
                handler();
            }
            catch
            {
                // A viewer subscriber must never break the NLog target.
            }
        }
    }

    #endregion

    #region Diagnostic Mode & Capacity Configuration

    public void SetDiagnosticMode(bool developerMode, bool verboseEnabled)
    {
        lock (_lock)
        {
            _capacity = developerMode
                ? MaximumEntries
                : NormalMaximumEntries;
            while (_entries.Count > _capacity)
            {
                _entries.Dequeue();
            }
        }

        foreach (LogLevel level in AllLevels)
        {
            _memoryRule.DisableLoggingForLevel(level);
        }

        foreach (LogLevel level in verboseEnabled
                     ? AllLevels
                     : [LogLevel.Info, LogLevel.Warn, LogLevel.Error, LogLevel.Fatal])
        {
            _memoryRule.EnableLoggingForLevel(level);
        }

        LogManager.ReconfigExistingLoggers();
    }

    #endregion

    #region Nested ObservableMemoryTarget Class

    private sealed class ObservableMemoryTarget : Target
    {
        private readonly Action<LogEventInfo> _onWrite;

        public ObservableMemoryTarget(Action<LogEventInfo> onWrite)
        {
            _onWrite = onWrite;
        }

        protected override void Write(LogEventInfo logEvent)
        {
            _onWrite(logEvent);
        }
    }

    #endregion
}
